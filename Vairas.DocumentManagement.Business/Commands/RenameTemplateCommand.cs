namespace Vairas.DocumentManagement.Business.Commands;

public sealed record RenameTemplateCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid TemplateId { get; init; }
    public required Guid OperationId { get; init; }
    public required string Name { get; init; }
    public required long ExpectedRevision { get; init; }
}
