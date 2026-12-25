namespace Vairas.DocumentManagement.Configuration;

public static class OpenApiConfiguration
{
    public static IServiceCollection AddOpenApiDocument(this IServiceCollection services)
    {
        return services.AddOpenApi(options => options.AddDocumentTransformer<ApiDocumentTransformer>());
    }

    /// <summary>The OpenAPI document is served by local and test hosts, never in production.</summary>
    public static WebApplication MapOpenApiDocument(this WebApplication app)
    {
        if (!app.Environment.IsProduction())
        {
            app.MapOpenApi();
        }

        return app;
    }
}
