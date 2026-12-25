namespace Vairas.DocumentManagement.Business.Mappings;

public static class TrainingDocumentMappings
{
    public static DocumentDto ToDto(this TrainingDocument document, IEnumerable<DocumentVersionDto> versions)
    {
        return new(
            document.DocumentId,
            document.EnrollmentId,
            document.Kind,
            document.Revision,
            document.CurrentVersionId,
            versions.ToArray()
        );
    }

    public static DocumentVersionDto ToDto(this DocumentVersion version, bool reviewed)
    {
        return new(
            version.DocumentVersionId,
            version.VersionNo,
            version.State,
            version.Revision,
            version.EvidenceSnapshotId,
            version.DependencyRevision,
            version.EvidenceStatus,
            version.TemplateVersionId,
            reviewed
        );
    }
}
