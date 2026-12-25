namespace Vairas.DocumentManagement.Persistence.Repositories;

/// <summary>
/// The workers look for work across all schools, but row-level security shows a plain query only the rows of one
/// school. The four database functions used here run with the rights of their owner and return nothing but
/// identifiers. Only the delivery role may call them, so this repository opens connections of its own with that
/// role and does not use the database context of the service.
/// </summary>
public sealed class WorkQueueRepository(string deliveryConnectionString) : IWorkQueueRepository
{
    public Task<IReadOnlyList<WorkItem>> ListPendingJobsAsync(CancellationToken ct)
    {
        return ListAsync("dm_pending_jobs", ct);
    }

    public Task<IReadOnlyList<WorkItem>> ListPendingPublicationsAsync(CancellationToken ct)
    {
        return ListAsync("dm_pending_publications", ct);
    }

    public Task<IReadOnlyList<WorkItem>> ListPendingFilesAsync(CancellationToken ct)
    {
        return ListAsync("dm_pending_files", ct);
    }

    public Task<IReadOnlyList<WorkItem>> ListEnrollmentsAsync(CancellationToken ct)
    {
        return ListAsync("dm_enrollment_catalogue", ct);
    }

    private async Task<IReadOnlyList<WorkItem>> ListAsync(string function, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(deliveryConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand($"SELECT * FROM {function}()", connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var items = new List<WorkItem>();
        while (await reader.ReadAsync(ct))
        {
            items.Add(new(reader.GetGuid(0), reader.GetGuid(1)));
        }

        return items;
    }
}
