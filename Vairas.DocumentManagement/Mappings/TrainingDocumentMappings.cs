namespace Vairas.DocumentManagement.Mappings;

public static class TrainingDocumentMappings
{
    public static ChangeDocumentVersionCommand ToCommand(
        this VersionCommandRequest request,
        Guid schoolId,
        Guid documentId,
        Guid versionId,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            DocumentId = documentId,
            VersionId = versionId,
            OperationId = operationId,
            ExpectedRevision = request.ExpectedRevision,
            ExpectedVersionRevision = request.ExpectedVersionRevision,
            Reason = request.Reason,
        };
    }

    public static PublishVersionCommand ToCommand(
        this PublishRequest request,
        Guid schoolId,
        Guid documentId,
        Guid versionId,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            DocumentId = documentId,
            VersionId = versionId,
            OperationId = operationId,
            ExpectedRevision = request.ExpectedRevision,
            ExpectedVersionRevision = request.ExpectedVersionRevision,
            Mode = request.Mode,
            Reason = request.Reason,
        };
    }

    public static DocumentResponse ToResponse(this DocumentDto document)
    {
        return new(
            document.DocumentId,
            document.EnrollmentId,
            document.Kind,
            document.Revision,
            document.CurrentVersionId,
            document.Versions.Select(x => x.ToResponse()).ToArray()
        );
    }

    public static DocumentVersionResponse ToResponse(this DocumentVersionDto version)
    {
        return new(
            version.DocumentVersionId,
            version.VersionNo,
            version.State,
            version.Revision,
            version.SnapshotId,
            version.DependencyRevision,
            version.EvidenceStatus,
            version.TemplateVersionId,
            version.Reviewed
        );
    }
}
