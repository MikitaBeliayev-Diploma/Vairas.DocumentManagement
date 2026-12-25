namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Makes the versions stale that were rendered from evidence that has changed since.</summary>
public interface IEvidenceInvalidationService
{
    /// <summary>Compares the evidence of an enrollment with what the service has seen and catches up.</summary>
    Task ReconcileAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct);

    /// <summary>Handles a message of another service once; a second delivery of the same message changes nothing.</summary>
    Task ConsumeAsync(SourceEvent message, CancellationToken ct);

    /// <summary>
    /// Records that the evidence of an enrollment reached a revision and makes every older version stale. Works
    /// inside the transaction the caller has opened.
    /// </summary>
    Task InvalidateAsync(
        Guid schoolId,
        Guid enrollmentId,
        long revision,
        Guid changeId,
        OperationReceipt receipt,
        CancellationToken ct
    );
}
