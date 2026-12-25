namespace Vairas.DocumentManagement.Business.Interfaces;

public interface ITrainingDocumentService
{
    Task<DocumentDto[]> ListDocumentsAsync(Guid schoolId, Guid enrollmentId, DocumentActor actor, CancellationToken ct);
    Task<DocumentDto> GetDocumentAsync(Guid schoolId, Guid documentId, DocumentActor actor, CancellationToken ct);
    Task<HistoryEntryDto[]> GetHistoryAsync(Guid schoolId, Guid documentId, DocumentActor actor, CancellationToken ct);

    /// <summary>Records that an administrator looked through a prepared version. Without it nothing is published.</summary>
    Task<CommandAnswer<DocumentDto>> ReviewVersionAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<CommandAnswer<DocumentDto>> WithdrawVersionAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    );

    /// <summary>Makes a published version the one that is in use.</summary>
    Task<CommandAnswer<DocumentDto>> SelectVersionAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    );

    /// <summary>Leaves the document without a version in use.</summary>
    Task<CommandAnswer<DocumentDto>> ClearCurrentVersionAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
}
