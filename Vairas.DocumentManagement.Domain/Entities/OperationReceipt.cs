namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>
/// The record of one command: who asked for what, and how it ended. Its ID is the idempotency key of the command,
/// and the digest tells a repetition of the same command from a different one under the same key.
/// </summary>
public sealed class OperationReceipt
{
    public required Guid CommandId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid ActorId { get; init; }
    public Guid? TemplateId { get; set; }
    public Guid? TemplateVersionId { get; set; }
    public string Operation { get; init; } = "";
    public string RequestDigest { get; init; } = "";
    public ReceiptStatus Status { get; set; } = ReceiptStatus.Pending;
    public Guid? ContractId { get; set; }
    public Guid? DocumentId { get; set; }
    public Guid? DocumentVersionId { get; set; }
    public string? OutcomeCode { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; set; }

    public void Succeed(string outcomeCode, DateTimeOffset now)
    {
        Close(ReceiptStatus.Succeeded, outcomeCode, now);
    }

    public void Reject(string outcomeCode, DateTimeOffset now)
    {
        Close(ReceiptStatus.Rejected, outcomeCode, now);
    }

    /// <summary>The command is accepted, and its outcome depends on a decision that is still to come.</summary>
    public void AwaitDecision()
    {
        Status = ReceiptStatus.Indeterminate;
    }

    private void Close(ReceiptStatus status, string outcomeCode, DateTimeOffset now)
    {
        Status = status;
        OutcomeCode = outcomeCode;
        CompletedAt = now;
    }
}
