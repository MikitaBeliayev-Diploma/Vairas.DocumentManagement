namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>The newest revision of the training evidence of an enrollment the service has seen. It never goes back.</summary>
public sealed class EvidenceCheckpoint
{
    public required Guid SchoolId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public long DependencyRevision { get; set; }
    public Guid LastChangeId { get; set; }
    public DateTimeOffset ObservedAt { get; set; }

    public void Advance(long revision, Guid changeId, DateTimeOffset now)
    {
        DependencyRevision = revision;
        LastChangeId = changeId;
        ObservedAt = now;
    }
}
