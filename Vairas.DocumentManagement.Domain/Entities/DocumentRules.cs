namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>Rules of documents that do not belong to one entity, and the forms of the values the service derives.</summary>
public static class DocumentRules
{
    private const string NoVersionSelected = "Unselected";

    public static bool Published(DocumentVersionState state)
    {
        return state is DocumentVersionState.PublishedReady or DocumentVersionState.PublishedReview;
    }

    /// <summary>A stale version can only be withdrawn, and a withdrawn version never changes again.</summary>
    public static bool CanTransition(DocumentVersionState from, DocumentVersionState to)
    {
        return from switch
        {
            DocumentVersionState.Prepared or DocumentVersionState.Indeterminate => to
                is DocumentVersionState.PublishedReview
                    or DocumentVersionState.PublishedReady
                    or DocumentVersionState.Stale
                    or DocumentVersionState.Withdrawn
                || from == DocumentVersionState.Prepared && to == DocumentVersionState.Indeterminate,
            DocumentVersionState.PublishedReview or DocumentVersionState.PublishedReady => to == from
                || to is DocumentVersionState.Stale or DocumentVersionState.Withdrawn,
            DocumentVersionState.Stale => to == DocumentVersionState.Withdrawn,
            _ => false,
        };
    }

    /// <summary>
    /// A version counts as ready for use only when it was published as Ready, is the selected one, is not older
    /// than the known evidence and Learning Tracking still confirms it.
    /// </summary>
    public static bool CurrentUse(
        DocumentVersionState state,
        bool selected,
        long versionRevision,
        long checkpoint,
        bool ownerCurrent
    )
    {
        return state == DocumentVersionState.PublishedReady
            && selected
            && versionRevision >= checkpoint
            && ownerCurrent;
    }

    public static string Digest(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    public static string Digest(string value)
    {
        return Digest(Encoding.UTF8.GetBytes(value));
    }

    /// <summary>How the selected version of a document is written in its history.</summary>
    public static string Pointer(Guid? id)
    {
        return id?.ToString("D") ?? NoVersionSelected;
    }

    /// <summary>
    /// US-015/016, AC-039/042: the practical journal and the completion report are administrative documents, prepared and read
    /// by administrators only. The learner reads only the published training contract, to which the learner is a party.
    /// </summary>
    public static bool CanRead(bool administrator, bool self, bool assignedTeacher, DocumentKind kind, bool published)
    {
        return administrator || published && self && kind == DocumentKind.TrainingContract;
    }

    /// <summary>The name under which Learning Tracking gives out one exact snapshot of the evidence.</summary>
    public static string SourceVersion(Guid snapshot, long revision)
    {
        return $"evidence-{snapshot:D}-{revision}";
    }
}
