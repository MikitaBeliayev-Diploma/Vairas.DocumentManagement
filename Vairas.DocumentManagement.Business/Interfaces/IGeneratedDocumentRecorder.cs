namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>
/// Records what a generation job produced. Both methods work inside the transaction the caller has opened and
/// write the result into the receipt of the job.
/// </summary>
public interface IGeneratedDocumentRecorder
{
    Task<TrainingContract> RecordContractAsync(
        DocumentJob job,
        Guid studentId,
        RenderBasis basis,
        GeneratedFiles generated,
        Guid userId,
        OperationReceipt receipt,
        CancellationToken ct
    );

    /// <summary>
    /// Adds a prepared version to the journal or report of the enrollment, creating the document when it is the
    /// first version. Throws <see cref="ConflictException"/> when the service has already seen newer evidence.
    /// </summary>
    Task<DocumentVersion> RecordDocumentVersionAsync(
        DocumentJob job,
        EvidencePayload evidence,
        RenderBasis basis,
        string rendererVersion,
        GeneratedFiles generated,
        long currentRevision,
        Guid userId,
        OperationReceipt receipt,
        CancellationToken ct
    );
}
