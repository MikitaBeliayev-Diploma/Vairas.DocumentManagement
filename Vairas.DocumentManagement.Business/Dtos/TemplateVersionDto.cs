namespace Vairas.DocumentManagement.Business.Dtos;

public sealed record TemplateVersionDto(
    Guid TemplateVersionId,
    int VersionNo,
    TemplateVersionStatus Status,
    Guid FileId
);
