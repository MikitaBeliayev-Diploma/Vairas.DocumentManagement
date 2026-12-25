namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>
/// A request to publish a version as Ready, waiting for the decision of Learning Tracking. Its ID is the ID of the
/// publish command. It remembers the revisions the command expected, so a later change wins over a late decision.
/// </summary>
public sealed class PublicationDecision
{
    public required Guid Id { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid DocumentVersionId { get; init; }
    public required Guid ActorId { get; init; }
    public required Guid IdentityId { get; init; }
    public required Guid SessionId { get; init; }
    public long ExpectedRevision { get; init; }
    public long ExpectedVersionRevision { get; init; }
    public string ArtifactDigest { get; init; } = "";
    public PublicationStatus Status { get; set; } = PublicationStatus.Pending;
    public string Reason { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DecidedAt { get; set; }

    public bool IsPending => Status == PublicationStatus.Pending;

    public void Close(PublicationStatus status, DateTimeOffset decidedAt)
    {
        Status = status;
        DecidedAt = decidedAt;
    }

    /// <summary>The version was withdrawn or became stale before anything was decided.</summary>
    public void Abandon()
    {
        Status = PublicationStatus.Stale;
    }
}
