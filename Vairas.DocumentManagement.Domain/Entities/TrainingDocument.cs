namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>
/// The practical journal or the completion report of one enrollment. It keeps every version ever prepared and
/// points at the one that is in use. Every change of the document moves its revision on.
/// </summary>
public sealed class TrainingDocument
{
    public required Guid DocumentId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public DocumentKind Kind { get; init; }
    public long Revision { get; set; } = 1;
    public Guid? CurrentVersionId { get; set; }

    public void SelectVersion(Guid versionId)
    {
        CurrentVersionId = versionId;
        Revision++;
    }

    public void ClearCurrentVersion()
    {
        CurrentVersionId = null;
        Revision++;
    }

    /// <summary>Something about a version changed while the selection stayed as it was.</summary>
    public void RecordChange()
    {
        Revision++;
    }

    /// <summary>A version that stops being usable is no longer the current one; otherwise the selection stays.</summary>
    public void RecordLossOf(Guid versionId)
    {
        if (CurrentVersionId == versionId)
        {
            ClearCurrentVersion();
        }
        else
        {
            RecordChange();
        }
    }
}
