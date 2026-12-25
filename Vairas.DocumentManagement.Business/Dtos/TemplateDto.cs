namespace Vairas.DocumentManagement.Business.Dtos;

/// <summary>
/// A template with its versions. Like every answer of a command it is also saved as JSON for repetitions, so its
/// fields may be added, never renamed or reordered.
/// </summary>
public sealed record TemplateDto(
    Guid TemplateId,
    Guid SchoolId,
    DocumentKind Kind,
    string Name,
    Guid? ActiveVersionId,
    long Revision,
    TemplateVersionDto[] Versions
);
