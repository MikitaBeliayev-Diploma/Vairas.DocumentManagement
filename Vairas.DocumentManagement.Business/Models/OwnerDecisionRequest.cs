namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// The question to Learning Tracking whether one exact version may be published or used now. The same operation ID
/// always gets the same answer.
/// </summary>
public sealed record OwnerDecisionRequest(
    Guid SchoolId,
    Guid EnrollmentId,
    Guid SnapshotId,
    long ExpectedDependencyRevision,
    Guid DocumentVersionId,
    Guid ActorUserId,
    DocumentKind Kind,
    string ArtifactDigest,
    string Purpose,
    Guid? TeacherId = null
);
