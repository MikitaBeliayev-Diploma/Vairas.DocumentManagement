namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class DocumentJobRepository(DocumentDbContext db) : IDocumentJobRepository
{
    public Task<DocumentJob?> FindAsync(Guid schoolId, Guid jobId, CancellationToken ct)
    {
        return db.DocumentJobs.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.Id == jobId, ct);
    }

    public void Add(DocumentJob job)
    {
        db.DocumentJobs.Add(job);
    }
}
