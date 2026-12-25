namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IInboxMessageRepository
{
    Task<InboxMessage?> FindAsync(Guid schoolId, Guid eventId, CancellationToken ct);
    void Add(InboxMessage message);
}
