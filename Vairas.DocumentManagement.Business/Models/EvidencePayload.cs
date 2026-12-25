namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// One exact snapshot of the training evidence of an enrollment, as Learning Tracking gives it out. The snapshot
/// itself never changes; whether it is still the newest one is told separately.
/// </summary>
public sealed record EvidencePayload(
    Guid SchoolId,
    Guid EnrollmentId,
    Guid SnapshotId,
    string Kind,
    long DependencyRevision,
    long CurrentDependencyRevision,
    string Status,
    bool IsCurrent,
    bool SourcesVerified,
    string SourceSnapshotVersion,
    string SchemaVersion,
    DateTimeOffset PreparedAt,
    EvidenceRow[] Rows,
    EvidenceCheck[] Checks,
    Guid? ProgramVersionId = null,
    Guid? ChecklistVersionId = null,
    EvidenceRuleSource[]? RuleSources = null,
    Guid? PreparedBy = null,
    int? ConfirmedTheoryMinutes = null,
    int? ConfirmedPracticalMinutes = null
);
