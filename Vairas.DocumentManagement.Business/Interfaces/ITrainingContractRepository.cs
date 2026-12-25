namespace Vairas.DocumentManagement.Business.Interfaces;

public interface ITrainingContractRepository
{
    Task<TrainingContract?> FindAsync(Guid schoolId, Guid contractId, CancellationToken ct);
    Task<IReadOnlyList<TrainingContract>> ListByEnrollmentAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct);
    Task<ContractSignedCopy?> FindSignedCopyAsync(Guid schoolId, Guid signedCopyId, CancellationToken ct);
    Task<IReadOnlyList<ContractSignedCopy>> ListSignedCopiesAsync(Guid schoolId, Guid contractId, CancellationToken ct);
    void Add(TrainingContract contract);
    void AddSignedCopy(ContractSignedCopy signedCopy);
}
