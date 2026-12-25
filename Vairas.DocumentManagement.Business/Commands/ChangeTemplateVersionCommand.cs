namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>Activates or archives one version of a template. Both commands carry the same data.</summary>
public sealed record ChangeTemplateVersionCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid TemplateId { get; init; }
    public required Guid VersionId { get; init; }
    public required Guid OperationId { get; init; }
    public required long ExpectedRevision { get; init; }
    public required string Reason { get; init; }
}
