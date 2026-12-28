namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// Carries out a generation job: gathers the current data from the other services, renders the document, stores
/// the files, checks that nothing changed meanwhile and records the result. No transaction is open while other
/// services are asked or files are written; the job is held by a lease instead.
/// </summary>
public sealed class GenerationJobProcessor(
    IUnitOfWork unitOfWork,
    IDocumentJobRepository jobs,
    IDocumentTemplateRepository templates,
    IFileObjectRepository files,
    IOperationReceiptRepository receipts,
    IDocumentAuthorizationService authorization,
    IUserProfileClient profiles,
    ILearningEvidenceClient learning,
    IFileContentService content,
    IDocumentRenderer renderer,
    IGeneratedDocumentRecorder recorder,
    TimeProvider clock
) : IGenerationJobProcessor
{
    public async Task ProcessAsync(Guid schoolId, Guid jobId, CancellationToken ct)
    {
        var leaseId = Guid.NewGuid();
        var job = await ClaimAsync(schoolId, jobId, leaseId, ct);
        if (job is null)
        {
            return;
        }

        try
        {
            await GenerateAsync(job, leaseId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            await RecordFailureAsync(job, leaseId, exception, ct);
        }
    }

    private async Task<DocumentJob?> ClaimAsync(Guid schoolId, Guid jobId, Guid leaseId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: true, ct);
        var job = await FindJobAsync(schoolId, jobId, ct);
        var now = clock.GetUtcNow();
        if (!job.CanBeClaimed(now))
        {
            return null;
        }

        job.Claim(leaseId, now);
        await transaction.CommitAsync(ct);
        return job;
    }

    private async Task GenerateAsync(DocumentJob job, Guid leaseId, CancellationToken ct)
    {
        var schoolId = job.SchoolId;
        // The job runs on behalf of the administrator who asked for it, if that session is still active.
        var actor = await authorization.ReadmitAsync(
            job.IdentityId,
            job.SessionId,
            job.ActorId,
            job.Id.ToString("D"),
            ct
        );
        var authority = await authorization.AuthorizeAsync(
            schoolId,
            job.EnrollmentId,
            actor,
            administratorRequired: true,
            ct
        );
        if (authority.StudentId is not Guid studentId)
        {
            throw new UnprocessableEntityException(ErrorMessages.StudentBindingRequired);
        }

        var profile = await profiles.GetStudentProfileAsync(studentId, ct);
        var evidence = await LoadEvidenceAsync(job, actor, ct);
        var templateFile = await LoadTemplateFileAsync(job, ct);
        var basis = new RenderBasis(
            RenderBasisSchema.Version,
            job.Kind,
            schoolId,
            job.EnrollmentId,
            studentId,
            authority.SchoolName,
            authority.Category,
            $"{profile.FirstName} {profile.LastName}",
            authority.SchoolRevision,
            authority.EnrollmentRevision,
            profile.Revision,
            job.TemplateVersionId,
            job.CreatedAt,
            evidence,
            job.Id,
            await FindPreparerNameAsync(evidence, ct)
        );
        var rendered = await renderer.RenderAsync(await content.ReadAsync(templateFile, ct), basis, ct);
        var generated = await SaveFilesAsync(schoolId, actor.UserId, rendered, basis, ct);

        // Rendering took time. Everything the document was rendered from is asked again, and the document is
        // recorded only when nothing has changed.
        actor = await authorization.ReadmitAsync(actor, ct);
        authority = await authorization.AuthorizeAsync(
            schoolId,
            job.EnrollmentId,
            actor,
            administratorRequired: true,
            ct
        );
        if (
            authority.SchoolRevision != basis.SchoolRevision
            || authority.EnrollmentRevision != basis.EnrollmentRevision
            || authority.StudentId != studentId
            || (await profiles.GetStudentProfileAsync(studentId, ct)).Revision != profile.Revision
        )
        {
            throw new ConflictException(ErrorMessages.RenderBasisChanged);
        }

        var currentRevision = evidence is null ? 0 : await learning.GetRevisionAsync(schoolId, job.EnrollmentId, ct);
        if (evidence is not null && currentRevision != evidence.DependencyRevision)
        {
            throw new ConflictException(ErrorMessages.EvidenceStale);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: true, ct);
        authorization.RequireAdmission(actor);
        authorization.RequireUnexpired(authority);
        var current = await FindJobAsync(schoolId, job.Id, ct);
        if (!current.IsHeldBy(leaseId) || current.LeaseHasExpired(clock.GetUtcNow()))
        {
            // Another worker has taken the job over; the outcome is its to write.
            return;
        }

        if (!(await FindTemplateVersionAsync(schoolId, job.TemplateVersionId, ct)).IsActive)
        {
            throw new ConflictException(ErrorMessages.TemplateNoLongerActive);
        }

        var receipt = await FindReceiptAsync(schoolId, job.Id, ct);
        if (evidence is null)
        {
            var contract = await recorder.RecordContractAsync(
                job,
                studentId,
                basis,
                generated,
                actor.UserId,
                receipt,
                ct
            );
            current.Complete(contract.ContractId, versionId: null);
        }
        else
        {
            var version = await recorder.RecordDocumentVersionAsync(
                job,
                evidence,
                basis,
                rendered.RendererVersion,
                generated,
                currentRevision,
                actor.UserId,
                receipt,
                ct
            );
            current.Complete(version.DocumentId, version.DocumentVersionId);
        }

        receipt.Succeed(OutcomeCodes.Generated, clock.GetUtcNow());
        await transaction.CommitAsync(ct);
    }

    /// <summary>A contract is generated without training evidence; a journal or report from one exact snapshot.</summary>
    private async Task<EvidencePayload?> LoadEvidenceAsync(DocumentJob job, DocumentActor actor, CancellationToken ct)
    {
        if (job.Kind == DocumentKind.TrainingContract)
        {
            return null;
        }

        var evidence = await learning.GetEvidenceAsync(
            job.SchoolId,
            job.EnrollmentId,
            job.SourceSnapshotVersion,
            actor,
            ct
        );
        TrainingEvidenceValidator.Require(
            evidence,
            job.SchoolId,
            job.EnrollmentId,
            job.Kind,
            job.SourceSnapshotVersion
        );
        return evidence;
    }

    private async Task<FileObject> LoadTemplateFileAsync(DocumentJob job, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(job.SchoolId, write: false, ct);
        var template = await FindTemplateVersionAsync(job.SchoolId, job.TemplateVersionId, ct);
        if (!template.IsActive)
        {
            throw new UnprocessableEntityException(ErrorMessages.TemplateNoLongerActive);
        }

        var file = await files.FindAsync(job.SchoolId, template.FileId, ct) ?? throw new NotFoundException();
        DocumentCommandValidator.RequireUsable(file, FilePurpose.Template);
        return file;
    }

    /// <summary>
    /// AC-040: the report names its preparer. A name that cannot be read does not stop the document; the reference
    /// to the user stays in the evidence.
    /// </summary>
    private async Task<string?> FindPreparerNameAsync(EvidencePayload? evidence, CancellationToken ct)
    {
        if (evidence?.PreparedBy is not Guid preparedBy)
        {
            return null;
        }

        try
        {
            return await profiles.FindUserNameAsync(preparedBy, ct);
        }
        catch (VairasBaseException)
        {
            return null;
        }
    }

    private async Task<GeneratedFiles> SaveFilesAsync(
        Guid schoolId,
        Guid userId,
        RenderOutput rendered,
        RenderBasis basis,
        CancellationToken ct
    )
    {
        var docx = await content.SaveAsync(schoolId, userId, FilePurpose.Rendered, rendered.Docx, MediaTypes.Docx, ct);
        var pdf = await content.SaveAsync(schoolId, userId, FilePurpose.Rendered, rendered.Pdf, MediaTypes.Pdf, ct);
        var frozen = await content.SaveAsync(
            schoolId,
            userId,
            FilePurpose.SourceBasis,
            Encoding.UTF8.GetBytes(StoredJson.Serialize(basis)),
            MediaTypes.Json,
            ct
        );
        RequireScanned(docx, FilePurpose.Rendered);
        RequireScanned(pdf, FilePurpose.Rendered);
        RequireScanned(frozen, FilePurpose.SourceBasis);
        return new(docx, pdf, frozen);
    }

    /// <summary>
    /// A file the scanner has not judged yet means that the scanner did not answer: the job is repeated. A file the
    /// scanner refused is a refusal that will not pass.
    /// </summary>
    private static void RequireScanned(FileObject file, FilePurpose purpose)
    {
        if (file.IsAwaitingScan)
        {
            throw new ServiceUnavailableException();
        }

        DocumentCommandValidator.RequireUsable(file, purpose);
    }

    private async Task RecordFailureAsync(DocumentJob job, Guid leaseId, Exception exception, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(job.SchoolId, write: true, ct);
        var current = await FindJobAsync(job.SchoolId, job.Id, ct);
        if (!current.IsHeldBy(leaseId))
        {
            return;
        }

        var now = clock.GetUtcNow();
        var errorCode = GenerationFailureCodes.From(exception);
        current.RecordFailure(errorCode, GenerationFailureCodes.MayPass(exception), now);
        if (current.Status == JobStatus.Failed)
        {
            // The job is given up, so the command that asked for it ends as refused, with the same reason.
            (await FindReceiptAsync(job.SchoolId, job.Id, ct)).Reject(errorCode, now);
        }

        await transaction.CommitAsync(ct);
    }

    private async Task<DocumentJob> FindJobAsync(Guid schoolId, Guid jobId, CancellationToken ct)
    {
        return await jobs.FindAsync(schoolId, jobId, ct) ?? throw new NotFoundException();
    }

    private async Task<TemplateVersion> FindTemplateVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct)
    {
        return await templates.FindVersionAsync(schoolId, versionId, ct) ?? throw new NotFoundException();
    }

    private async Task<OperationReceipt> FindReceiptAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        return await receipts.FindAsync(schoolId, operationId, ct) ?? throw new NotFoundException();
    }
}
