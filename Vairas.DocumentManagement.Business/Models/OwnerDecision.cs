namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// The answer of Learning Tracking, given for one revision of the evidence. An acceptance says nothing about any
/// later moment.
/// </summary>
public sealed record OwnerDecision(
    Guid OperationId,
    string Status,
    long EvaluatedRevision,
    DateTimeOffset DecidedAt,
    string Reason
)
{
    /// <summary>The answer is an acceptance, and it was given for exactly the evidence the version was rendered from.</summary>
    public bool Accepts(DocumentVersion version)
    {
        return Status == LearningDecisions.Accepted && EvaluatedRevision == version.DependencyRevision;
    }
}
