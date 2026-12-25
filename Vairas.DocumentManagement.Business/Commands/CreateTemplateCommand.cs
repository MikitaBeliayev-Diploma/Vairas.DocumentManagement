namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>Creates a template of a school for one kind of document. It has no version yet.</summary>
public sealed record CreateTemplateCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid OperationId { get; init; }

    /// <summary>The kind as the client named it; it is checked only after the actor is authorized.</summary>
    public required string Kind { get; init; }
    public required string Name { get; init; }
}
