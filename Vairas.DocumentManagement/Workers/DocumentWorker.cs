namespace Vairas.DocumentManagement.Workers;

/// <summary>
/// Finishes what a request only started or what failed halfway: scans uploaded files, generates documents, asks
/// Learning Tracking for publication decisions and checks whether the evidence of an enrollment has changed.
/// </summary>
public sealed class DocumentWorker(IServiceScopeFactory scopes, DocumentOptions options, ILogger<DocumentWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan IterationDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.WorkersEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunIterationAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(e, "Document worker iteration failed");
            }

            try
            {
                await Task.Delay(IterationDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task RunIterationAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var queue = scope.ServiceProvider.GetRequiredService<IWorkQueueRepository>();
        foreach (var item in await queue.ListPendingFilesAsync(ct))
        {
            await ProcessAsync<IFileContentService>(item, x => x.ScanAsync(item.SchoolId, item.ItemId, ct), ct);
        }

        foreach (var item in await queue.ListPendingJobsAsync(ct))
        {
            await ProcessAsync<IGenerationJobProcessor>(item, x => x.ProcessAsync(item.SchoolId, item.ItemId, ct), ct);
        }

        foreach (var item in await queue.ListPendingPublicationsAsync(ct))
        {
            await ProcessAsync<IDocumentPublicationService>(
                item,
                x => x.ProcessPublicationAsync(item.SchoolId, item.ItemId, ct),
                ct
            );
        }

        foreach (var item in await queue.ListEnrollmentsAsync(ct))
        {
            await ProcessAsync<IEvidenceInvalidationService>(
                item,
                x => x.ReconcileAsync(item.SchoolId, item.ItemId, ct),
                ct
            );
        }
    }

    /// <summary>
    /// Carries out one piece of work in a scope of its own. A failure is logged and the item stays in the queue, so
    /// it is tried again at the next iteration and the other items are not held up.
    /// </summary>
    private async Task ProcessAsync<TService>(WorkItem item, Func<TService, Task> step, CancellationToken ct)
        where TService : notnull
    {
        try
        {
            using var scope = scopes.CreateScope();
            await step(scope.ServiceProvider.GetRequiredService<TService>());
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Document recovery deferred for {SchoolId}/{ItemId}", item.SchoolId, item.ItemId);
        }
    }
}
