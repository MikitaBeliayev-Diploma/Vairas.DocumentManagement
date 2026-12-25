namespace Vairas.DocumentManagement.Configuration;

public static class HealthChecksConfiguration
{
    private const string DatabaseCheckName = "database";
    private const string ReadyTag = "ready";

    public static IServiceCollection AddServiceHealthChecks(this IServiceCollection services)
    {
        services
            .AddHealthChecks()
            .AddDbContextCheck<DocumentDbContext>(
                DatabaseCheckName,
                tags: [ReadyTag],
                customTestQuery: CanReadEveryTableAsync
            );
        return services;
    }

    /// <summary>
    /// Ready means the migrations are applied and the service may read its tables, not only that a connection
    /// opens. The results are not used: a missing table or a lost grant makes a query throw. No school is selected
    /// here, so row-level security shows these queries no rows.
    /// </summary>
    private static async Task<bool> CanReadEveryTableAsync(DocumentDbContext db, CancellationToken ct)
    {
        await db.DocumentTemplates.AnyAsync(ct);
        await db.TemplateVersions.AnyAsync(ct);
        await db.FileObjects.AnyAsync(ct);
        await db.TrainingContracts.AnyAsync(ct);
        await db.ContractSignedCopies.AnyAsync(ct);
        await db.TrainingDocuments.AnyAsync(ct);
        await db.DocumentVersions.AnyAsync(ct);
        await db.DocumentReviews.AnyAsync(ct);
        await db.RenderedArtifacts.AnyAsync(ct);
        await db.DocumentJobs.AnyAsync(ct);
        await db.PublicationDecisions.AnyAsync(ct);
        await db.DownloadGrants.AnyAsync(ct);
        await db.EvidenceCheckpoints.AnyAsync(ct);
        await db.OperationReceipts.AnyAsync(ct);
        await db.OperationOutcomes.AnyAsync(ct);
        await db.StateEvents.AnyAsync(ct);
        await db.InboxMessages.AnyAsync(ct);
        return true;
    }

    public static WebApplication MapServiceHealthChecks(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks(
            "/health/ready",
            new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) }
        );
        return app;
    }
}
