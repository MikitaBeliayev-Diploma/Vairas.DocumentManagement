namespace Vairas.DocumentManagement.Controllers.DocumentTemplates.Responses;

/// <summary>Template catalogue item with immutable child metadata.</summary>
public sealed record TemplateResponse(
    Guid TemplateId,
    Guid SchoolId,
    DocumentKind Kind,
    string Name,
    Guid? ActiveVersionId,
    long Revision,
    TemplateVersionResponse[] Versions
);
