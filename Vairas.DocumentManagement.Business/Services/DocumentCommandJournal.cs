namespace Vairas.DocumentManagement.Business.Services;

public sealed class DocumentCommandJournal(
    IUnitOfWork unitOfWork,
    IOperationReceiptRepository receipts,
    IDocumentAuthorizationService authorization,
    TimeProvider clock
) : IDocumentCommandJournal
{
    public async Task<CommandAnswer<T>?> FindSavedAnswerAsync<T>(DocumentCommandContext context, CancellationToken ct)
    {
        DocumentCommandValidator.RequireId(context.OperationId);
        authorization.RequireAdmission(context.Actor);
        authorization.RequireUnexpired(context.Authority);
        var receipt = await receipts.FindAsync(context.SchoolId, context.OperationId, ct);
        if (receipt is null)
        {
            return null;
        }

        if (receipt.ActorId != context.Actor.UserId || receipt.RequestDigest != context.Fingerprint)
        {
            throw new ConflictException(ErrorMessages.IdempotencyKeyReused);
        }

        var outcome = await receipts.FindOutcomeAsync(context.SchoolId, context.OperationId, ct);
        return outcome is null ? null : new(StoredJson.Deserialize<T>(outcome.ResponseJson), true);
    }

    public async Task<OperationReceipt> OpenAsync(DocumentCommandContext context, CancellationToken ct)
    {
        if (await receipts.FindAsync(context.SchoolId, context.OperationId, ct) is not null)
        {
            throw new ConflictException(ErrorMessages.OperationPending);
        }

        var receipt = new OperationReceipt
        {
            CommandId = context.OperationId,
            SchoolId = context.SchoolId,
            ActorId = context.Actor.UserId,
            Operation = context.CommandName,
            RequestDigest = context.Fingerprint,
            CreatedAt = clock.GetUtcNow(),
        };
        receipts.Add(receipt);
        await unitOfWork.SaveChangesAsync(ct);
        return receipt;
    }

    public async Task<CommandAnswer<T>> CompleteAsync<T>(
        IUnitOfWorkTransaction transaction,
        OperationReceipt receipt,
        T answer,
        CancellationToken ct
    )
    {
        AddOutcome(receipt, answer);
        receipt.Succeed(OutcomeCodes.Applied, clock.GetUtcNow());
        await transaction.CommitAsync(ct);
        return new(answer, false);
    }

    public async Task<CommandAnswer<T>> AcceptAsync<T>(
        IUnitOfWorkTransaction transaction,
        OperationReceipt receipt,
        T answer,
        CancellationToken ct
    )
    {
        AddOutcome(receipt, answer);
        await transaction.CommitAsync(ct);
        return new(answer, false);
    }

    public async Task<OperationReceipt> OpenSystemReceiptAsync(Guid schoolId, string commandName, CancellationToken ct)
    {
        var operationId = Guid.NewGuid();
        var receipt = new OperationReceipt
        {
            CommandId = operationId,
            SchoolId = schoolId,
            ActorId = Guid.Empty,
            Operation = commandName,
            RequestDigest = CommandFingerprint.ComputeForSystem(commandName, operationId),
            CreatedAt = clock.GetUtcNow(),
        };
        receipts.Add(receipt);
        await unitOfWork.SaveChangesAsync(ct);
        return receipt;
    }

    private void AddOutcome<T>(OperationReceipt receipt, T answer)
    {
        receipts.AddOutcome(
            new OperationOutcome
            {
                Id = receipt.CommandId,
                SchoolId = receipt.SchoolId,
                ResponseJson = StoredJson.Serialize(answer),
            }
        );
    }
}
