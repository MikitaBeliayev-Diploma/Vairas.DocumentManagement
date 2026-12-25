namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Asks Learning Tracking, the owner of the training evidence.</summary>
public interface ILearningEvidenceClient
{
    /// <summary>One exact snapshot of the evidence of an enrollment.</summary>
    Task<EvidencePayload> GetEvidenceAsync(
        Guid schoolId,
        Guid enrollmentId,
        string sourceSnapshotVersion,
        DocumentActor actor,
        CancellationToken ct
    );

    /// <summary>Asks for a decision. The same operation ID always gets the same answer.</summary>
    Task<OwnerDecision> DecideAsync(Guid operationId, OwnerDecisionRequest request, CancellationToken ct);

    /// <summary>The decision that was already made under an operation ID, or null when none was.</summary>
    Task<OwnerDecision?> FindDecisionAsync(Guid schoolId, Guid operationId, Guid actorUserId, CancellationToken ct);

    /// <summary>The current revision of the evidence of an enrollment.</summary>
    Task<long> GetRevisionAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct);
}
