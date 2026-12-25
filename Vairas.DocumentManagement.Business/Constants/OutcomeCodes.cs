namespace Vairas.DocumentManagement.Business.Constants;

/// <summary>How a command ended, as stored in its receipt.</summary>
public static class OutcomeCodes
{
    public const string Applied = "APPLIED";
    public const string Generated = "GENERATED";
    public const string PublishedReady = "PUBLISHED_READY";
    public const string PublicationRejected = "PUBLICATION_REJECTED";
    public const string CandidateNoLongerPublishable = "CANDIDATE_NO_LONGER_PUBLISHABLE";
    public const string Reconciled = "RECONCILED";
}
