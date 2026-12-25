namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>The record that an administrator looked through a prepared version. Without it nothing is published.</summary>
public sealed class DocumentReview
{
    public required Guid Id { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid DocumentVersionId { get; init; }
    public required Guid ActorId { get; init; }
    public DateTimeOffset ReviewedAt { get; init; }
    public string Reason { get; init; } = "";
}
