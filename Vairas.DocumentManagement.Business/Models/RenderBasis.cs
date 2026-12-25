namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// Everything a document is rendered from. It is frozen as a private file next to the document, so the form of this
/// record is a stored format: fields may be added, never renamed or reordered.
/// </summary>
public sealed record RenderBasis(
    string SchemaVersion,
    DocumentKind Kind,
    Guid SchoolId,
    Guid EnrollmentId,
    Guid StudentId,
    string SchoolName,
    string Category,
    string StudentName,
    long SchoolRevision,
    long EnrollmentRevision,
    long ProfileRevision,
    Guid TemplateVersionId,
    DateTimeOffset GeneratedAt,
    EvidencePayload? Evidence,
    Guid? GenerationId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PreparedByName = null
);
