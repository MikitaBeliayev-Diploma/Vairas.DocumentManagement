namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>Registers an uploaded and scanned PDF as the signed copy of a contract.</summary>
public sealed record AttachSignedCopyCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid ContractId { get; init; }
    public required Guid OperationId { get; init; }
    public required Guid FileId { get; init; }
    public required long ExpectedRevision { get; init; }
    public required DateTimeOffset DeclaredSignedAt { get; init; }

    /// <summary>On what ground the copy is accepted as signed.</summary>
    public required string Basis { get; init; }
}
