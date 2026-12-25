namespace Vairas.DocumentManagement.Controllers.DocumentTemplates.Responses;

/// <summary>One immutable template file and its lifecycle.</summary>
public sealed record TemplateVersionResponse(
    Guid TemplateVersionId,
    int VersionNo,
    TemplateVersionStatus Status,
    Guid FileId
);
