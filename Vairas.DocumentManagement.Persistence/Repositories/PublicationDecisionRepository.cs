namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class PublicationDecisionRepository(DocumentDbContext db) : IPublicationDecisionRepository
{
    public Task<PublicationDecision?> FindAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        return db.PublicationDecisions.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.Id == operationId, ct);
    }

    public void Add(PublicationDecision decision)
    {
        db.PublicationDecisions.Add(decision);
    }
}
