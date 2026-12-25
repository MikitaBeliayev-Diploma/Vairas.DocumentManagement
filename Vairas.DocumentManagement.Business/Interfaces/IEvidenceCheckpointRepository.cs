namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IEvidenceCheckpointRepository
{
    Task<EvidenceCheckpoint?> FindAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct);
    void Add(EvidenceCheckpoint checkpoint);
}
