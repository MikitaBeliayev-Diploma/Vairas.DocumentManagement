namespace Vairas.DocumentManagement.Business.Mappings;

public static class DocumentTemplateMappings
{
    public static TemplateDto ToDto(this DocumentTemplate template, IEnumerable<TemplateVersion> versions)
    {
        return new(
            template.TemplateId,
            template.SchoolId,
            template.Kind,
            template.Name,
            template.ActiveVersionId,
            template.Revision,
            versions
                .OrderBy(version => version.VersionNo)
                .Select(version => new TemplateVersionDto(
                    version.TemplateVersionId,
                    version.VersionNo,
                    version.Status,
                    version.FileId
                ))
                .ToArray()
        );
    }
}
