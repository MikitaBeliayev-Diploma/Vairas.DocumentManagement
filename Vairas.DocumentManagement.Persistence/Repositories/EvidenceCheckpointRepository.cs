namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class EvidenceCheckpointRepository(DocumentDbContext db) : IEvidenceCheckpointRepository
{
    public Task<EvidenceCheckpoint?> FindAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct)
    {
        return db.EvidenceCheckpoints.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.EnrollmentId == enrollmentId,
            ct
        );
    }

    public void Add(EvidenceCheckpoint checkpoint)
    {
        db.EvidenceCheckpoints.Add(checkpoint);
    }
}
