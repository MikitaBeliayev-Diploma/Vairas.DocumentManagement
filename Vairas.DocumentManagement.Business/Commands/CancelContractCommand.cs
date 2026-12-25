namespace Vairas.DocumentManagement.Business.Commands;

public sealed record CancelContractCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid ContractId { get; init; }
    public required Guid OperationId { get; init; }
    public required long ExpectedRevision { get; init; }
    public required string Reason { get; init; }
}
