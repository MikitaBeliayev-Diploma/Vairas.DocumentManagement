namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>One rendered file, PDF or DOCX, of a contract or of a document version.</summary>
public sealed class RenderedArtifact
{
    public required Guid Id { get; init; }
    public required Guid SchoolId { get; init; }
    public Guid? ContractId { get; init; }
    public Guid? DocumentVersionId { get; init; }
    public required Guid FileId { get; init; }
    public string Format { get; init; } = "";
}
