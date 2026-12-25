namespace Vairas.DocumentManagement.Configuration;

/// <summary>Binds and validates every strongly typed options section; invalid required settings fail at startup.</summary>
public static class OptionsConfiguration
{
    public static IServiceCollection AddDocumentOptions(this IServiceCollection services, IConfiguration configuration)
    {
        AddValidated<JwtOptions, JwtOptionsValidator>(
            services,
            configuration.GetSection(ConfigurationConstants.AuthenticationSection)
        );
        AddValidated<DependencyOptions, DependencyOptionsValidator>(
            services,
            configuration.GetSection(ConfigurationConstants.DependenciesSection)
        );
        AddValidated<DocumentOptions, DocumentOptionsValidator>(
            services,
            configuration.GetSection(ConfigurationConstants.DocumentsSection)
        );
        AddValidated<BlobOptions, BlobOptionsValidator>(
            services,
            configuration.GetSection(ConfigurationConstants.BlobSection)
        );
        AddValidated<DocumentBusOptions, DocumentBusOptionsValidator>(
            services,
            configuration.GetSection(ConfigurationConstants.ServiceBusSection)
        );
        services.AddOptions<ScannerOptions>().Bind(configuration.GetSection(ConfigurationConstants.ScannerSection));
        services.AddOptions<RendererOptions>().Bind(configuration.GetSection(ConfigurationConstants.RendererSection));
        // The business layer and the renderer take the plain settings objects.
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<DocumentOptions>>().Value);
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<RendererOptions>>().Value);
        return services;
    }

    private static void AddValidated<TOptions, TValidator>(IServiceCollection services, IConfigurationSection section)
        where TOptions : class
        where TValidator : class, IValidateOptions<TOptions>
    {
        services.AddOptions<TOptions>().Bind(section).ValidateOnStart();
        services.AddSingleton<IValidateOptions<TOptions>, TValidator>();
    }
}
