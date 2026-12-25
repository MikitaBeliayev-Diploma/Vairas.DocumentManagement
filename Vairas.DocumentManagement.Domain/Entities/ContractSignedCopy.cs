namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>A scan of a contract that was signed on paper. A newer copy replaces it but never removes it.</summary>
public sealed class ContractSignedCopy
{
    public required Guid SignedCopyId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid ContractId { get; init; }
    public int CopyNo { get; init; }
    public required Guid FileId { get; init; }
    public bool IsCurrent { get; set; }
    public DateTimeOffset DeclaredSignedAt { get; init; }
    public DateTimeOffset RecordedAt { get; init; }
    public required Guid RecordedBy { get; init; }
    public string Basis { get; init; } = "";

    public void Supersede()
    {
        IsCurrent = false;
    }
}
