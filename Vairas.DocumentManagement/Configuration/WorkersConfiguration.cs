namespace Vairas.DocumentManagement.Configuration;

public static class WorkersConfiguration
{
    public static IServiceCollection AddBackgroundWorkers(this IServiceCollection services)
    {
        services.AddHostedService<DocumentWorker>();
        services.AddHostedService<DocumentInboxWorker>();
        return services;
    }
}
