namespace Vairas.DocumentManagement.Configuration;

/// <summary>Private blob storage, malware scanning and document rendering.</summary>
public static class StorageConfiguration
{
    public static IServiceCollection AddDocumentStorage(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
            BlobFileStorage.CreateContainerClient(provider.GetRequiredService<IOptions<BlobOptions>>().Value)
        );
        services.AddSingleton<IFileStorage, BlobFileStorage>();
        services.AddSingleton<IFileScanner>(provider => new ClamAvFileScanner(
            provider.GetRequiredService<IOptions<ScannerOptions>>().Value
        ));
        services.AddSingleton<IDocumentRenderer, DocxRenderer>();
        return services;
    }
}
