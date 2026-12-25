namespace Vairas.DocumentManagement.Business.Dtos;

public sealed record DocumentVersionDto(
    Guid DocumentVersionId,
    int VersionNo,
    DocumentVersionState State,
    long Revision,
    Guid SnapshotId,
    long DependencyRevision,
    EvidenceStatus EvidenceStatus,
    Guid TemplateVersionId,
    bool Reviewed
);
