namespace Vairas.DocumentManagement.Business.Services;

public sealed class GeneratedDocumentRecorder(
    IUnitOfWork unitOfWork,
    ITrainingContractRepository contracts,
    ITrainingDocumentRepository documents,
    IRenderedArtifactRepository artifacts,
    IEvidenceCheckpointRepository checkpoints,
    IEvidenceInvalidationService invalidation,
    IDocumentAuditService audit,
    TimeProvider clock
) : IGeneratedDocumentRecorder
{
    public async Task<TrainingContract> RecordContractAsync(
        DocumentJob job,
        Guid studentId,
        RenderBasis basis,
        GeneratedFiles generated,
        Guid userId,
        OperationReceipt receipt,
        CancellationToken ct
    )
    {
        var contract = new TrainingContract
        {
            ContractId = Guid.NewGuid(),
            SchoolId = job.SchoolId,
            EnrollmentId = job.EnrollmentId,
            StudentId = studentId,
            TemplateVersionId = job.TemplateVersionId,
            GeneratedFileId = generated.Pdf.FileId,
            BasisFileId = generated.Basis.FileId,
            BasisSchemaVersion = basis.SchemaVersion,
            ReplacesContractId = job.ReplacesContractId,
            GeneratedBy = userId,
            GeneratedAt = clock.GetUtcNow(),
        };
        contracts.Add(contract);
        await audit.RecordContractAsync(
            contract,
            AuditActions.Generated,
            previousStatus: null,
            signedCopyId: null,
            receipt,
            AuditReasons.ContractGenerated,
            ct
        );
        receipt.ContractId = contract.ContractId;
        AddArtifacts(job.SchoolId, contract.ContractId, versionId: null, generated);
        return contract;
    }

    public async Task<DocumentVersion> RecordDocumentVersionAsync(
        DocumentJob job,
        EvidencePayload evidence,
        RenderBasis basis,
        string rendererVersion,
        GeneratedFiles generated,
        long currentRevision,
        Guid userId,
        OperationReceipt receipt,
        CancellationToken ct
    )
    {
        var evidenceStatus = TrainingEvidenceValidator.ParseStatus(evidence);
        await CatchUpWithEvidenceAsync(job, currentRevision, receipt, ct);

        var document = await documents.FindByKindAsync(job.SchoolId, job.EnrollmentId, job.Kind, ct);
        var created = document is null;
        document ??= new TrainingDocument
        {
            DocumentId = Guid.NewGuid(),
            SchoolId = job.SchoolId,
            EnrollmentId = job.EnrollmentId,
            Kind = job.Kind,
        };
        var previousVersionId = document.CurrentVersionId;
        if (created)
        {
            documents.Add(document);
        }
        else
        {
            document.RecordChange();
        }

        await audit.RecordDocumentAsync(
            document,
            previousVersionId,
            created,
            receipt,
            AuditReasons.VersionPrepared,
            ct
        );
        var existing = await documents.ListVersionsAsync(job.SchoolId, document.DocumentId, ct);
        var version = new DocumentVersion
        {
            DocumentVersionId = Guid.NewGuid(),
            SchoolId = job.SchoolId,
            DocumentId = document.DocumentId,
            EnrollmentId = job.EnrollmentId,
            VersionNo = existing.Count == 0 ? 1 : existing.Max(earlier => earlier.VersionNo) + 1,
            TemplateVersionId = job.TemplateVersionId,
            EvidenceSnapshotId = evidence.SnapshotId,
            DependencyRevision = evidence.DependencyRevision,
            EvidenceStatus = evidenceStatus,
            RenderedFileId = generated.Pdf.FileId,
            BasisFileId = generated.Basis.FileId,
            BasisSchemaVersion = basis.SchemaVersion,
            RendererVersion = rendererVersion,
            GeneratedBy = userId,
            GeneratedAt = clock.GetUtcNow(),
        };
        documents.AddVersion(version);
        await audit.RecordVersionAsync(
            version,
            AuditActions.Prepared,
            previousState: null,
            receipt,
            AuditReasons.VersionRendered,
            ct
        );
        AddArtifacts(job.SchoolId, contractId: null, version.DocumentVersionId, generated);
        receipt.DocumentId = document.DocumentId;
        return version;
    }

    /// <summary>
    /// The new version is rendered from the current evidence. When that is newer than what the service has seen,
    /// the older versions become stale first; when the service has already seen newer evidence, the rendered
    /// version is out of date and is refused.
    /// </summary>
    private async Task CatchUpWithEvidenceAsync(
        DocumentJob job,
        long currentRevision,
        OperationReceipt receipt,
        CancellationToken ct
    )
    {
        var checkpoint = await checkpoints.FindAsync(job.SchoolId, job.EnrollmentId, ct);
        if (checkpoint is null)
        {
            checkpoint = new()
            {
                EnrollmentId = job.EnrollmentId,
                SchoolId = job.SchoolId,
                DependencyRevision = currentRevision,
                LastChangeId = job.Id,
                ObservedAt = clock.GetUtcNow(),
            };
            checkpoints.Add(checkpoint);
            await unitOfWork.SaveChangesAsync(ct);
        }

        if (checkpoint.DependencyRevision > currentRevision)
        {
            throw new ConflictException(ErrorMessages.EvidenceStale);
        }

        if (checkpoint.DependencyRevision < currentRevision)
        {
            await invalidation.InvalidateAsync(job.SchoolId, job.EnrollmentId, currentRevision, job.Id, receipt, ct);
        }
    }

    private void AddArtifacts(Guid schoolId, Guid? contractId, Guid? versionId, GeneratedFiles generated)
    {
        AddArtifact(schoolId, contractId, versionId, ArtifactFormats.Pdf, generated.Pdf.FileId);
        AddArtifact(schoolId, contractId, versionId, ArtifactFormats.Docx, generated.Docx.FileId);
    }

    private void AddArtifact(Guid schoolId, Guid? contractId, Guid? versionId, string format, Guid fileId)
    {
        artifacts.Add(
            new RenderedArtifact
            {
                Id = Guid.NewGuid(),
                SchoolId = schoolId,
                ContractId = contractId,
                DocumentVersionId = versionId,
                Format = format,
                FileId = fileId,
            }
        );
    }
}
