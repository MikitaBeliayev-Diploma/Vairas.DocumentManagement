namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>
/// Writes the history. Every method first saves the change it describes and then the line about it, because the
/// database checks each line against the row it is about.
/// </summary>
public interface IDocumentAuditService
{
    Task RecordTemplateAsync(
        DocumentTemplate template,
        string action,
        Guid? versionId,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct
    );
    Task RecordContractAsync(
        TrainingContract contract,
        string action,
        ContractStatus? previousStatus,
        Guid? signedCopyId,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct
    );
    Task RecordVersionAsync(
        DocumentVersion version,
        string action,
        DocumentVersionState? previousState,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct
    );

    /// <summary>
    /// Records a change of a document. The action is chosen from what happened to the selected version: the
    /// document was created, a version was selected or cleared, or the selection stayed as it was.
    /// </summary>
    Task RecordDocumentAsync(
        TrainingDocument document,
        Guid? previousVersionId,
        bool created,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct
    );
}
