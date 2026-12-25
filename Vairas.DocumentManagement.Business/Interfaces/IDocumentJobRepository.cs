namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IDocumentJobRepository
{
    Task<DocumentJob?> FindAsync(Guid schoolId, Guid jobId, CancellationToken ct);
    void Add(DocumentJob job);
}
