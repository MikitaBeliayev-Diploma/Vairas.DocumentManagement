namespace Vairas.DocumentManagement.Business.Services;

/// <summary>Checks that an answer of Learning Tracking is the evidence that was asked for and is still current.</summary>
public static class TrainingEvidenceValidator
{
    public static void Require(
        EvidencePayload evidence,
        Guid schoolId,
        Guid enrollmentId,
        DocumentKind kind,
        string sourceSnapshotVersion
    )
    {
        if (
            evidence.SchoolId != schoolId
            || evidence.EnrollmentId != enrollmentId
            || evidence.Kind != kind.ToString()
            || evidence.SnapshotId == Guid.Empty
            || evidence.DependencyRevision < 0
            || evidence.SourceSnapshotVersion != sourceSnapshotVersion
            || sourceSnapshotVersion != DocumentRules.SourceVersion(evidence.SnapshotId, evidence.DependencyRevision)
        )
        {
            throw new ConflictException(ErrorMessages.EvidenceMismatch);
        }

        if (!evidence.SourcesVerified || evidence.CurrentDependencyRevision != evidence.DependencyRevision)
        {
            throw new ConflictException(ErrorMessages.EvidenceStale);
        }
    }

    /// <summary>Whether the evidence had everything that is required, as Learning Tracking names it.</summary>
    public static EvidenceStatus ParseStatus(EvidencePayload evidence)
    {
        return DocumentCommandValidator.TryParseExact<EvidenceStatus>(evidence.Status, out var status)
            ? status
            : throw new ServiceUnavailableException();
    }
}
