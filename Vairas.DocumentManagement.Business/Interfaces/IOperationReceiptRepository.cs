namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IOperationReceiptRepository
{
    Task<OperationReceipt?> FindAsync(Guid schoolId, Guid operationId, CancellationToken ct);

    /// <summary>The saved answer of a command; a command that is still being carried out has none.</summary>
    Task<OperationOutcome?> FindOutcomeAsync(Guid schoolId, Guid operationId, CancellationToken ct);
    void Add(OperationReceipt receipt);
    void AddOutcome(OperationOutcome outcome);
}
