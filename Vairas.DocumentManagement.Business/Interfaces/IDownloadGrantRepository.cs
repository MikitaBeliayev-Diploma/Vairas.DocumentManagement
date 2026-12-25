namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IDownloadGrantRepository
{
    Task<DownloadGrant?> FindAsync(Guid schoolId, Guid grantId, CancellationToken ct);
    void Add(DownloadGrant grant);
}
