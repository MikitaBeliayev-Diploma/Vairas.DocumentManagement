namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>A short-lived permission of one user to fetch one file. The download link carries only its ID.</summary>
public sealed class DownloadGrant
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    public required Guid Id { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid ActorId { get; init; }
    public required Guid DocumentId { get; init; }
    public required Guid FileId { get; init; }
    public Guid? VersionId { get; init; }
    public Guid? SignedCopyId { get; init; }
    public bool Historical { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }

    public bool HasExpired(DateTimeOffset now)
    {
        return ExpiresAt <= now;
    }

    public bool IsUsableBy(Guid userId, DateTimeOffset now)
    {
        return ActorId == userId && !HasExpired(now);
    }
}
