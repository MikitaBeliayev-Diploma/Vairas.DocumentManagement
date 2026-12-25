namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>The private storage of the files. A key is written once and never overwritten.</summary>
public interface IFileStorage
{
    Task PutAsync(string key, byte[] bytes, string mediaType, CancellationToken ct);
    Task<byte[]> GetAsync(string key, long expectedSize, CancellationToken ct);
}
