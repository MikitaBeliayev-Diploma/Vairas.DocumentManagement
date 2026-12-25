namespace Vairas.DocumentManagement;

public static class DependencyInjection
{
    /// <summary>
    /// Registers everything that belongs to the HTTP host: options, serialization, error handling, the OpenAPI
    /// document, file storage with the scanner and the renderer, outgoing HTTP clients, the background workers,
    /// authentication and authorization, health checks, the request limit and telemetry. Each concern keeps its own
    /// *Configuration class in <c>Configuration/</c>.
    /// </summary>
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        return services
            .AddDocumentOptions(configuration)
            .AddStrictJsonSerialization()
            .AddExceptionHandling()
            .AddOpenApiDocument()
            .AddDocumentStorage()
            .AddDependencyHttpClients()
            .AddBackgroundWorkers()
            .AddBearerAuthentication()
            .AddEntryAuthorization()
            .AddServiceHealthChecks()
            .AddRequestRateLimiting()
            .AddServiceTelemetry(configuration);
    }
}
