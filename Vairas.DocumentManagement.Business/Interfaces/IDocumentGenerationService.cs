namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Accepts requests to generate documents. The documents themselves are generated later by a worker.</summary>
public interface IDocumentGenerationService
{
    Task<CommandAnswer<DocumentJobDto>> RequestContractAsync(
        GenerateContractCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<CommandAnswer<DocumentJobDto>> RequestTrainingDocumentAsync(
        GenerateTrainingDocumentCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<DocumentJobDto> GetJobAsync(Guid schoolId, Guid jobId, DocumentActor actor, CancellationToken ct);
}
