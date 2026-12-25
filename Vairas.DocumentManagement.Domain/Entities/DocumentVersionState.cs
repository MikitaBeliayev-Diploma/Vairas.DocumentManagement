namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>
/// The life of one version of a journal or report. <see cref="Indeterminate"/> means a Ready publication was asked
/// for and Learning Tracking has not decided yet.
/// </summary>
public enum DocumentVersionState
{
    Prepared,
    Indeterminate,
    PublishedReady,
    PublishedReview,
    Stale,
    Withdrawn,
}
