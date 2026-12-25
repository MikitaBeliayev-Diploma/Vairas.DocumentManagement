namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class OperationReceiptRepository(DocumentDbContext db) : IOperationReceiptRepository
{
    public Task<OperationReceipt?> FindAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        return db.OperationReceipts.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.CommandId == operationId, ct);
    }

    public Task<OperationOutcome?> FindOutcomeAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        return db.OperationOutcomes.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.Id == operationId, ct);
    }

    public void Add(OperationReceipt receipt)
    {
        db.OperationReceipts.Add(receipt);
    }

    public void AddOutcome(OperationOutcome outcome)
    {
        db.OperationOutcomes.Add(outcome);
    }
}
