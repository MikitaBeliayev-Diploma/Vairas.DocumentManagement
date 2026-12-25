namespace Vairas.DocumentManagement.Mappings;

public static class DocumentTemplateMappings
{
    public static CreateTemplateCommand ToCommand(this CreateTemplateRequest request, Guid schoolId, Guid operationId)
    {
        return new()
        {
            SchoolId = schoolId,
            OperationId = operationId,
            Kind = request.Kind,
            Name = request.Name,
        };
    }

    public static RenameTemplateCommand ToCommand(
        this RenameTemplateRequest request,
        Guid schoolId,
        Guid templateId,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            TemplateId = templateId,
            OperationId = operationId,
            Name = request.Name,
            ExpectedRevision = request.ExpectedRevision,
        };
    }

    public static AddTemplateVersionCommand ToCommand(
        this AddTemplateVersionRequest request,
        Guid schoolId,
        Guid templateId,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            TemplateId = templateId,
            OperationId = operationId,
            FileId = request.FileId,
            ExpectedRevision = request.ExpectedRevision,
        };
    }

    public static ChangeTemplateVersionCommand ToTemplateVersionCommand(
        this RevisionRequest request,
        Guid schoolId,
        Guid templateId,
        Guid versionId,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            TemplateId = templateId,
            VersionId = versionId,
            OperationId = operationId,
            ExpectedRevision = request.ExpectedRevision,
            Reason = request.Reason,
        };
    }

    public static TemplateResponse ToResponse(this TemplateDto template)
    {
        return new(
            template.TemplateId,
            template.SchoolId,
            template.Kind,
            template.Name,
            template.ActiveVersionId,
            template.Revision,
            template.Versions.Select(x => x.ToResponse()).ToArray()
        );
    }

    public static TemplateVersionResponse ToResponse(this TemplateVersionDto version)
    {
        return new(version.TemplateVersionId, version.VersionNo, version.Status, version.FileId);
    }
}
