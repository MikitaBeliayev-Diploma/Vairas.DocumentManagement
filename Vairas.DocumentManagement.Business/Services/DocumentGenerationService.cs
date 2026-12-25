namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// Accepts requests to generate documents. A request only stores a job with everything that was checked; the
/// document is rendered later by <see cref="GenerationJobProcessor"/>, which checks it all again.
/// </summary>
public sealed class DocumentGenerationService(
    IUnitOfWork unitOfWork,
    IDocumentTemplateRepository templates,
    ITrainingContractRepository contracts,
    ITrainingDocumentRepository documents,
    IDocumentJobRepository jobs,
    IDocumentAuthorizationService authorization,
    IDocumentCommandJournal journal,
    ILearningEvidenceClient learning,
    TimeProvider clock
) : IDocumentGenerationService
{
    public async Task<CommandAnswer<DocumentJobDto>> RequestContractAsync(
        GenerateContractCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            command.EnrollmentId,
            actor,
            administratorRequired: true,
            ct
        );
        DocumentCommandValidator.RequireId(command.TemplateId);
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.GenerateContract,
            CommandFingerprint.Compute(command, actor.UserId),
            actor,
            authority
        );
        var earlier = await FindEarlierAnswerAsync(context, ct);
        if (earlier is not null)
        {
            return earlier;
        }

        if (
            authority.StudentId is null
            || authority.EnrollmentStatus is EnrollmentStatuses.Cancelled or EnrollmentStatuses.Withdrawn
        )
        {
            throw new UnprocessableEntityException(ErrorMessages.EnrollmentNotEligible);
        }

        var templateVersion = await FindActiveVersionAsync(
            command.SchoolId,
            command.TemplateId,
            DocumentKind.TrainingContract,
            ct
        );

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<DocumentJobDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        if (command.ReplacesContractId is Guid replacedId)
        {
            var replaced = await contracts.FindAsync(command.SchoolId, replacedId, ct) ?? throw new NotFoundException();
            if (replaced.EnrollmentId != command.EnrollmentId)
            {
                throw new NotFoundException();
            }
        }

        var job = NewJob(
            command.SchoolId,
            command.EnrollmentId,
            DocumentKind.TrainingContract,
            templateVersion.TemplateVersionId,
            command.OperationId,
            actor,
            command.ReplacesContractId,
            evidence: null
        );
        jobs.Add(job);
        return await journal.AcceptAsync(transaction, receipt, job.ToDto(version: null), ct);
    }

    public async Task<CommandAnswer<DocumentJobDto>> RequestTrainingDocumentAsync(
        GenerateTrainingDocumentCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            command.EnrollmentId,
            actor,
            administratorRequired: true,
            ct
        );
        DocumentCommandValidator.RequireText(
            command.SourceSnapshotVersion,
            DocumentJobMetadata.SourceSnapshotVersionMaxLength
        );
        if (command.Kind is not (DocumentKind.PracticalJournal or DocumentKind.CompletionReport))
        {
            throw new BadRequestException();
        }

        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.GenerateDocument(command.Kind),
            CommandFingerprint.Compute(command, actor.UserId),
            actor,
            authority
        );
        var earlier = await FindEarlierAnswerAsync(context, ct);
        if (earlier is not null)
        {
            return earlier;
        }

        var evidence = await learning.GetEvidenceAsync(
            command.SchoolId,
            command.EnrollmentId,
            command.SourceSnapshotVersion,
            actor,
            ct
        );
        TrainingEvidenceValidator.Require(
            evidence,
            command.SchoolId,
            command.EnrollmentId,
            command.Kind,
            command.SourceSnapshotVersion
        );
        var templateVersion = await FindActiveVersionAsync(command.SchoolId, command.TemplateId, command.Kind, ct);

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<DocumentJobDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        var job = NewJob(
            command.SchoolId,
            command.EnrollmentId,
            command.Kind,
            templateVersion.TemplateVersionId,
            command.OperationId,
            actor,
            replacesContractId: null,
            evidence
        );
        jobs.Add(job);
        return await journal.AcceptAsync(transaction, receipt, job.ToDto(version: null), ct);
    }

    public async Task<DocumentJobDto> GetJobAsync(Guid schoolId, Guid jobId, DocumentActor actor, CancellationToken ct)
    {
        await authorization.AuthorizeAsync(schoolId, null, actor, administratorRequired: false, ct);
        DocumentJob found;
        await using (var read = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            found = await FindJobAsync(schoolId, jobId, ct);
        }

        var authority = await authorization.AuthorizeAsync(
            schoolId,
            found.EnrollmentId,
            actor,
            administratorRequired: false,
            ct
        );
        if (!authority.Administrator)
        {
            throw new NotFoundException();
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var job = await FindJobAsync(schoolId, jobId, ct);
        var version = job.ResultVersionId is Guid versionId
            ? await documents.FindVersionAsync(schoolId, versionId, ct) ?? throw new NotFoundException()
            : null;
        return job.ToDto(version);
    }

    /// <summary>
    /// A repeated request is answered before anything is asked from other services, so it gets its saved answer
    /// even when the evidence or the template has changed since.
    /// </summary>
    private async Task<CommandAnswer<DocumentJobDto>?> FindEarlierAnswerAsync(
        DocumentCommandContext context,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(context.SchoolId, write: false, ct);
        return await journal.FindSavedAnswerAsync<DocumentJobDto>(context, ct);
    }

    /// <summary>
    /// The active version of the one template that fits: the named one, or the only active template of the kind.
    /// </summary>
    private async Task<TemplateVersion> FindActiveVersionAsync(
        Guid schoolId,
        Guid? templateId,
        DocumentKind kind,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var active = await templates.ListActiveAsync(schoolId, kind, templateId, ct);
        if (active.Count == 0)
        {
            throw new UnprocessableEntityException(ErrorMessages.ActiveTemplateRequired);
        }

        if (active.Count > 1 || active[0].ActiveVersionId is not Guid versionId)
        {
            throw new UnprocessableEntityException(ErrorMessages.TemplateSelectionRequired);
        }

        return await templates.FindVersionAsync(schoolId, versionId, ct) ?? throw new NotFoundException();
    }

    private DocumentJob NewJob(
        Guid schoolId,
        Guid enrollmentId,
        DocumentKind kind,
        Guid templateVersionId,
        Guid operationId,
        DocumentActor actor,
        Guid? replacesContractId,
        EvidencePayload? evidence
    )
    {
        var now = clock.GetUtcNow();
        // What the evidence lacks is kept with the job, so the administrator sees it without asking again.
        var missingItems = evidence
            ?.Checks.Where(check => check.Outcome != EvidenceCheckOutcomes.Satisfied)
            .Select(check => $"{check.Code}/{check.Field}: {check.Explanation}")
            .ToArray()
            ?? [];
        return new()
        {
            Id = operationId,
            SchoolId = schoolId,
            EnrollmentId = enrollmentId,
            Kind = kind,
            TemplateVersionId = templateVersionId,
            ActorId = actor.UserId,
            IdentityId = actor.IdentityId,
            SessionId = actor.SessionId,
            ReplacesContractId = replacesContractId,
            SnapshotId = evidence?.SnapshotId,
            SourceSnapshotVersion = evidence?.SourceSnapshotVersion ?? "",
            MissingItemsJson = StoredJson.Serialize(missingItems),
            CreatedAt = now,
            NextAttemptAt = now,
        };
    }

    private async Task<DocumentJob> FindJobAsync(Guid schoolId, Guid jobId, CancellationToken ct)
    {
        return await jobs.FindAsync(schoolId, jobId, ct) ?? throw new NotFoundException();
    }
}
