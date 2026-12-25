namespace Vairas.DocumentManagement.Business.Interfaces;

public interface ITrainingContractService
{
    Task<ContractDto[]> ListContractsAsync(Guid schoolId, Guid enrollmentId, DocumentActor actor, CancellationToken ct);
    Task<ContractDto> GetContractAsync(Guid schoolId, Guid contractId, DocumentActor actor, CancellationToken ct);
    Task<HistoryEntryDto[]> GetHistoryAsync(Guid schoolId, Guid contractId, DocumentActor actor, CancellationToken ct);
    Task<CommandAnswer<ContractDto>> AttachSignedCopyAsync(
        AttachSignedCopyCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<CommandAnswer<ContractDto>> CancelContractAsync(
        CancelContractCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
}
