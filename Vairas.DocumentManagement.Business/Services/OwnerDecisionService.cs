namespace Vairas.DocumentManagement.Business.Services;

public sealed class OwnerDecisionService(
    IUnitOfWork unitOfWork,
    ITrainingDocumentRepository documents,
    IRenderedArtifactRepository artifacts,
    IFileObjectRepository files,
    ILearningEvidenceClient learning
) : IOwnerDecisionService
{
    private const int ArtifactsPerVersion = 2;

    public async Task<string> ComputeArtifactDigestAsync(DocumentVersion version, CancellationToken ct)
    {
        var rendered = await artifacts.ListByVersionAsync(version.SchoolId, version.DocumentVersionId, ct);
        var checksums = new List<string>();
        foreach (var artifact in rendered.OrderBy(artifact => artifact.Format))
        {
            var file = await files.FindAsync(version.SchoolId, artifact.FileId, ct) ?? throw new NotFoundException();
            checksums.Add(artifact.Format + ":" + file.Sha256);
        }

        if (checksums.Count != ArtifactsPerVersion)
        {
            throw new ServiceUnavailableException(ErrorMessages.ArtifactsIncomplete);
        }

        return DocumentRules.Digest(string.Join(";", checksums));
    }

    public async Task<OwnerDecisionRequest> BuildRequestAsync(
        Guid schoolId,
        DocumentVersion version,
        DocumentActor actor,
        string purpose,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var document = await documents.FindAsync(schoolId, version.DocumentId, ct) ?? throw new NotFoundException();
        return new(
            schoolId,
            version.EnrollmentId,
            version.EvidenceSnapshotId,
            version.DependencyRevision,
            version.DocumentVersionId,
            actor.UserId,
            document.Kind,
            await ComputeArtifactDigestAsync(version, ct),
            purpose,
            actor.TeacherId
        );
    }

    public async Task RequireCurrentAsync(
        Guid schoolId,
        DocumentVersion version,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var request = await BuildRequestAsync(schoolId, version, actor, LearningDecisions.CurrentUsePurpose, ct);
        // Every use is a question of its own, so it gets an operation ID of its own.
        var decision = await learning.DecideAsync(Guid.NewGuid(), request, ct);
        if (!decision.Accepts(version))
        {
            throw new ConflictException(ErrorMessages.EvidenceNotCurrent);
        }
    }

    public async Task TellWithdrawalAsync(
        Guid schoolId,
        Guid operationId,
        DocumentVersion version,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var request = await BuildRequestAsync(schoolId, version, actor, LearningDecisions.WithdrawalPurpose, ct);
        await learning.DecideAsync(operationId, request, ct);
    }
}
