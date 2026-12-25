namespace Vairas.DocumentManagement.Business.Dtos;

/// <summary>
/// How far the generation of a document got. <see cref="Ready"/> and <see cref="DocumentState"/> describe the
/// generated version, not the job.
/// </summary>
public sealed record DocumentJobDto(
    Guid JobId,
    JobStatus Status,
    Guid? DocumentId,
    bool Ready,
    string[] MissingItems,
    string SourceSnapshotVersion,
    DocumentVersionState? DocumentState,
    string? ErrorCode
);
