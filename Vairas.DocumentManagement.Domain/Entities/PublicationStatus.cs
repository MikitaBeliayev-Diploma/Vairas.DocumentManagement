namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>What became of a request to publish a version as Ready.</summary>
public enum PublicationStatus
{
    Pending,
    Accepted,
    Rejected,
    Stale,
}
