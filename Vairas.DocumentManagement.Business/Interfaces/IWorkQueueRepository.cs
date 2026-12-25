namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>
/// What the workers have to look at, across all schools. It reads with a database role of its own, which may only
/// list these identifiers and sees no other data.
/// </summary>
public interface IWorkQueueRepository
{
    Task<IReadOnlyList<WorkItem>> ListPendingJobsAsync(CancellationToken ct);
    Task<IReadOnlyList<WorkItem>> ListPendingPublicationsAsync(CancellationToken ct);
    Task<IReadOnlyList<WorkItem>> ListPendingFilesAsync(CancellationToken ct);

    /// <summary>Every enrollment the service keeps documents of; the item is the enrollment.</summary>
    Task<IReadOnlyList<WorkItem>> ListEnrollmentsAsync(CancellationToken ct);
}
