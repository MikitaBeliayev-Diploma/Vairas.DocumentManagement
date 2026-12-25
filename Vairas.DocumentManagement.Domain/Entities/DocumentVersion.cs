namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>One rendered version of a journal or report, bound to the exact evidence it was rendered from.</summary>
public sealed class DocumentVersion
{
    public required Guid DocumentVersionId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid DocumentId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public int VersionNo { get; init; }
    public required Guid TemplateVersionId { get; init; }
    public required Guid EvidenceSnapshotId { get; init; }
    public long DependencyRevision { get; init; }
    public EvidenceStatus EvidenceStatus { get; init; }
    public required Guid RenderedFileId { get; init; }
    public required Guid BasisFileId { get; init; }
    public string BasisSchemaVersion { get; init; } = "";
    public string RendererVersion { get; init; } = "";
    public DocumentVersionState State { get; set; } = DocumentVersionState.Prepared;
    public long Revision { get; set; } = 1;
    public required Guid GeneratedBy { get; init; }
    public DateTimeOffset GeneratedAt { get; init; }

    public bool IsPublished => DocumentRules.Published(State);

    /// <summary>Only administrators see a version that is not published yet.</summary>
    public bool IsVisibleToReaders =>
        State is not (DocumentVersionState.Prepared or DocumentVersionState.Indeterminate);

    /// <summary>A stale or withdrawn version takes part in nothing any more.</summary>
    public bool IsRetired => State is DocumentVersionState.Stale or DocumentVersionState.Withdrawn;

    public bool CanBecome(DocumentVersionState state)
    {
        return DocumentRules.CanTransition(State, state);
    }

    public void MoveTo(DocumentVersionState state)
    {
        State = state;
        Revision++;
    }
}
