namespace Vairas.DocumentManagement.Integrations;

public sealed class BlobFileStorage(BlobContainerClient container) : IFileStorage
{
    /// <summary>No stored file is larger than this; a larger recorded size means the record cannot be trusted.</summary>
    private const long LargestStoredFileBytes = 200 * 1024 * 1024;

    private const int BufferBytes = 65536;

    /// <summary>
    /// Opens the container with a connection string when one is configured, and with the identity of the service
    /// otherwise.
    /// </summary>
    public static BlobContainerClient CreateContainerClient(BlobOptions options)
    {
        var service = !string.IsNullOrWhiteSpace(options.ConnectionString)
            ? new BlobServiceClient(options.ConnectionString)
            : new BlobServiceClient(
                new Uri(
                    options.ServiceUri ?? throw new ServiceUnavailableException(ErrorMessages.FileStorageNotConfigured)
                ),
                new DefaultAzureCredential()
            );
        return service.GetBlobContainerClient(options.Container);
    }

    public async Task PutAsync(string key, byte[] bytes, string mediaType, CancellationToken ct)
    {
        using var stream = new MemoryStream(bytes, false);
        await container
            .GetBlobClient(key)
            .UploadAsync(
                stream,
                new BlobUploadOptions
                {
                    HttpHeaders = new BlobHttpHeaders { ContentType = mediaType },
                    // A stored file is never overwritten.
                    Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
                },
                ct
            );
    }

    public async Task<byte[]> GetAsync(string key, long expectedSize, CancellationToken ct)
    {
        if (expectedSize is <= 0 or > LargestStoredFileBytes)
        {
            throw new ServiceUnavailableException(ErrorMessages.FileSizeNotValid);
        }

        var result = await container.GetBlobClient(key).DownloadStreamingAsync(cancellationToken: ct);
        await using var source = result.Value.Content;
        using var destination = new MemoryStream();
        var buffer = new byte[BufferBytes];
        int count;
        while ((count = await source.ReadAsync(buffer, ct)) > 0)
        {
            if (destination.Length + count > expectedSize)
            {
                throw new ServiceUnavailableException(ErrorMessages.FileIntegrityFailure);
            }

            await destination.WriteAsync(buffer.AsMemory(0, count), ct);
        }

        return destination.ToArray();
    }
}
