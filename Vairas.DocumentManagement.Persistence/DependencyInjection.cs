namespace Vairas.DocumentManagement.Persistence;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the database context, the repositories and the unit of work. The work queue reads with a
    /// connection of its own: its database role may list what the workers have to look at and nothing else.
    /// </summary>
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        string connectionString,
        string deliveryConnectionString
    )
    {
        services.AddDbContext<DocumentDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IDocumentTemplateRepository, DocumentTemplateRepository>();
        services.AddScoped<IFileObjectRepository, FileObjectRepository>();
        services.AddScoped<ITrainingContractRepository, TrainingContractRepository>();
        services.AddScoped<ITrainingDocumentRepository, TrainingDocumentRepository>();
        services.AddScoped<IRenderedArtifactRepository, RenderedArtifactRepository>();
        services.AddScoped<IDocumentJobRepository, DocumentJobRepository>();
        services.AddScoped<IPublicationDecisionRepository, PublicationDecisionRepository>();
        services.AddScoped<IDownloadGrantRepository, DownloadGrantRepository>();
        services.AddScoped<IEvidenceCheckpointRepository, EvidenceCheckpointRepository>();
        services.AddScoped<IOperationReceiptRepository, OperationReceiptRepository>();
        services.AddScoped<IStateEventRepository, StateEventRepository>();
        services.AddScoped<IInboxMessageRepository, InboxMessageRepository>();
        services.AddScoped<IWorkQueueRepository>(_ => new WorkQueueRepository(deliveryConnectionString));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        return services;
    }
}
