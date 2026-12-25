namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class InboxMessageRepository(DocumentDbContext db) : IInboxMessageRepository
{
    public Task<InboxMessage?> FindAsync(Guid schoolId, Guid eventId, CancellationToken ct)
    {
        return db.InboxMessages.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.Id == eventId, ct);
    }

    public void Add(InboxMessage message)
    {
        db.InboxMessages.Add(message);
    }
}
