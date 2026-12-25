namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>
/// How far a command got. <see cref="Indeterminate"/> is a command that was accepted and waits for a decision of
/// another service.
/// </summary>
public enum ReceiptStatus
{
    Pending,
    Succeeded,
    Rejected,
    Indeterminate,
}
