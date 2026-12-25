namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>Makes an uploaded and scanned DOCX file the next version of a template, as a draft.</summary>
public sealed record AddTemplateVersionCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid TemplateId { get; init; }
    public required Guid OperationId { get; init; }
    public required Guid FileId { get; init; }
    public required long ExpectedRevision { get; init; }
}
