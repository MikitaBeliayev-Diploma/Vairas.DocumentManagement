namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>
/// A request to generate a document, carried out later by a worker. Its ID is the ID of the command that asked for
/// it. A worker holds the job by a lease, so two workers never render the same document.
/// </summary>
public sealed class DocumentJob
{
    /// <summary>After this many failed attempts the job is given up.</summary>
    public const int MaxAttempts = 5;

    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(5);
    private const int FirstRetryDelaySeconds = 5;
    private const int LongestRetryDelaySeconds = 300;

    public required Guid Id { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public required Guid ActorId { get; init; }
    public required Guid IdentityId { get; init; }
    public required Guid SessionId { get; init; }
    public required Guid TemplateVersionId { get; init; }
    public Guid? SnapshotId { get; init; }
    public Guid? ReplacesContractId { get; init; }
    public string SourceSnapshotVersion { get; init; } = "";
    public DocumentKind Kind { get; init; }
    public JobStatus Status { get; set; } = JobStatus.Pending;
    public Guid? DocumentId { get; set; }
    public Guid? ResultVersionId { get; set; }
    public string MissingItemsJson { get; init; } = "[]";
    public string? ErrorCode { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset CreatedAt { get; init; }

    public bool IsFinished => Status is JobStatus.Completed or JobStatus.Failed;

    /// <summary>A worker may take the job when it is not finished, is due and no other worker holds it.</summary>
    public bool CanBeClaimed(DateTimeOffset now)
    {
        return !IsFinished && !(LeaseUntil > now) && !(NextAttemptAt > now);
    }

    /// <summary>Gives the job to one worker for a few minutes and counts the attempt.</summary>
    public void Claim(Guid leaseId, DateTimeOffset now)
    {
        Status = JobStatus.Generating;
        Attempts++;
        LeaseId = leaseId;
        LeaseUntil = now.Add(LeaseDuration);
    }

    /// <summary>Whether the worker with this lease is still the one that may write the outcome of the job.</summary>
    public bool IsHeldBy(Guid leaseId)
    {
        return Status == JobStatus.Generating && LeaseId == leaseId;
    }

    public bool LeaseHasExpired(DateTimeOffset now)
    {
        return LeaseUntil <= now;
    }

    public void Complete(Guid documentId, Guid? versionId)
    {
        DocumentId = documentId;
        ResultVersionId = versionId;
        Status = JobStatus.Completed;
        ReleaseLease();
    }

    /// <summary>
    /// Stores why the attempt failed. A failure that may pass is tried again later, each time after a longer wait,
    /// until the attempts run out; any other failure ends the job.
    /// </summary>
    public void RecordFailure(string errorCode, bool mayPass, DateTimeOffset now)
    {
        Status = mayPass && Attempts < MaxAttempts ? JobStatus.Pending : JobStatus.Failed;
        NextAttemptAt = now.AddSeconds(
            Math.Min(LongestRetryDelaySeconds, Math.Pow(2, Attempts) * FirstRetryDelaySeconds)
        );
        ErrorCode = errorCode;
        ReleaseLease();
    }

    private void ReleaseLease()
    {
        LeaseUntil = null;
        LeaseId = null;
    }
}
