namespace Vairas.DocumentManagement.Controllers.DocumentGeneration.Responses;

/// <summary>Generation progress independent of document lifecycle and readiness.</summary>
public sealed record DocumentJobResponse(
    Guid JobId,
    JobStatus Status,
    Guid? DocumentId,
    bool Ready,
    string[] MissingItems,
    string SourceSnapshotVersion,
    DocumentVersionState? DocumentState,
    string? ErrorCode
);
