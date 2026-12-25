namespace Vairas.DocumentManagement.Controllers.TrainingDocuments.Responses;

/// <summary>Exact published or prepared artifact provenance.</summary>
public sealed record DocumentVersionResponse(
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
