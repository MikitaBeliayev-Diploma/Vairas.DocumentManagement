namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>
/// One line of the history of a template, a contract, a document or a document version: exactly one of the four is
/// named. Lines are only ever added.
/// </summary>
public sealed class StateEvent
{
    public required Guid EventId { get; init; }
    public required Guid SchoolId { get; init; }
    public Guid? TemplateId { get; init; }
    public Guid? TemplateVersionId { get; init; }
    public Guid? SignedCopyId { get; init; }
    public string Action { get; init; } = "";
    public Guid? ContractId { get; init; }
    public Guid? DocumentId { get; init; }
    public Guid? DocumentVersionId { get; init; }
    public long SequenceNo { get; init; }
    public string? FromState { get; init; }
    public string ToState { get; init; } = "";
    public required Guid ActorId { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public string Reason { get; init; } = "";
    public required Guid CommandId { get; init; }
}
