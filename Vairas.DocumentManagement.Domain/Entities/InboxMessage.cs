namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>A message of another service that was already handled, so a second delivery changes nothing.</summary>
public sealed class InboxMessage
{
    public required Guid Id { get; init; }
    public required Guid SchoolId { get; init; }
    public string Fingerprint { get; init; } = "";
    public DateTimeOffset ProcessedAt { get; init; }
}
