namespace Vairas.DocumentManagement.Business.Constants;

/// <summary>What happened, as written in the history of a template, a contract, a document or a version.</summary>
public static class AuditActions
{
    public const string Created = "Created";
    public const string Renamed = "Renamed";
    public const string VersionAdded = "VersionAdded";
    public const string VersionActivated = "VersionActivated";
    public const string VersionArchived = "VersionArchived";
    public const string Generated = "Generated";
    public const string SignedCopyAttached = "SignedCopyAttached";
    public const string SignedCopyReplaced = "SignedCopyReplaced";
    public const string Cancelled = "Cancelled";
    public const string Prepared = "Prepared";
    public const string Withdrawn = "Withdrawn";
    public const string PublicationRequested = "PublicationRequested";
    public const string PublishedReview = "PublishedReview";
    public const string PublishedReady = "PublishedReady";
    public const string PublicationRejected = "PublicationRejected";
    public const string EvidenceInvalidated = "EvidenceInvalidated";
    public const string DocumentCreated = "DocumentCreated";
    public const string DocumentChanged = "DocumentChanged";
    public const string CurrentVersionCleared = "CurrentVersionCleared";
    public const string CurrentVersionSelected = "CurrentVersionSelected";
}
