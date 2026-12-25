namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IPublicationDecisionRepository
{
    Task<PublicationDecision?> FindAsync(Guid schoolId, Guid operationId, CancellationToken ct);
    void Add(PublicationDecision decision);
}
