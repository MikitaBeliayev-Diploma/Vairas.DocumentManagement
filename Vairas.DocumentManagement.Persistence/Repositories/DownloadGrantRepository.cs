namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class DownloadGrantRepository(DocumentDbContext db) : IDownloadGrantRepository
{
    public Task<DownloadGrant?> FindAsync(Guid schoolId, Guid grantId, CancellationToken ct)
    {
        return db.DownloadGrants.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.Id == grantId, ct);
    }

    public void Add(DownloadGrant grant)
    {
        db.DownloadGrants.Add(grant);
    }
}
