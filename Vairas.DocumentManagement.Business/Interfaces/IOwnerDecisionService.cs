namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Asks Learning Tracking about one exact version of a document.</summary>
public interface IOwnerDecisionService
{
    /// <summary>
    /// The checksum of both rendered files of a version; the decision is asked for exactly these files. Works
    /// inside the transaction the caller has opened.
    /// </summary>
    Task<string> ComputeArtifactDigestAsync(DocumentVersion version, CancellationToken ct);

    /// <summary>Builds the question about a version for the given purpose.</summary>
    Task<OwnerDecisionRequest> BuildRequestAsync(
        Guid schoolId,
        DocumentVersion version,
        DocumentActor actor,
        string purpose,
        CancellationToken ct
    );

    /// <summary>
    /// Throws <see cref="ConflictException"/> unless Learning Tracking confirms now that the evidence of the
    /// version is still current.
    /// </summary>
    Task RequireCurrentAsync(Guid schoolId, DocumentVersion version, DocumentActor actor, CancellationToken ct);

    /// <summary>
    /// Tells Learning Tracking that a version it accepted for publication is being withdrawn, so that the report
    /// can no longer be declared as reported. The operation ID makes a repeated withdrawal one record there.
    /// </summary>
    Task TellWithdrawalAsync(
        Guid schoolId,
        Guid operationId,
        DocumentVersion version,
        DocumentActor actor,
        CancellationToken ct
    );
}
