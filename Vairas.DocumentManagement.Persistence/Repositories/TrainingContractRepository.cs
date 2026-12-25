namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class TrainingContractRepository(DocumentDbContext db) : ITrainingContractRepository
{
    public Task<TrainingContract?> FindAsync(Guid schoolId, Guid contractId, CancellationToken ct)
    {
        return db.TrainingContracts.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.ContractId == contractId, ct);
    }

    public async Task<IReadOnlyList<TrainingContract>> ListByEnrollmentAsync(
        Guid schoolId,
        Guid enrollmentId,
        CancellationToken ct
    )
    {
        return await db
            .TrainingContracts.Where(x => x.SchoolId == schoolId && x.EnrollmentId == enrollmentId)
            .ToArrayAsync(ct);
    }

    public Task<ContractSignedCopy?> FindSignedCopyAsync(Guid schoolId, Guid signedCopyId, CancellationToken ct)
    {
        return db.ContractSignedCopies.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.SignedCopyId == signedCopyId,
            ct
        );
    }

    public async Task<IReadOnlyList<ContractSignedCopy>> ListSignedCopiesAsync(
        Guid schoolId,
        Guid contractId,
        CancellationToken ct
    )
    {
        return await db
            .ContractSignedCopies.Where(x => x.SchoolId == schoolId && x.ContractId == contractId)
            .ToArrayAsync(ct);
    }

    public void Add(TrainingContract contract)
    {
        db.TrainingContracts.Add(contract);
    }

    public void AddSignedCopy(ContractSignedCopy signedCopy)
    {
        db.ContractSignedCopies.Add(signedCopy);
    }
}
