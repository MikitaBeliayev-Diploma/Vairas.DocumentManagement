namespace Vairas.DocumentManagement.Constants;

/// <summary>
/// Outgoing calls to other services: the HTTP client they share, the routes that are called and the fixed values
/// sent or expected in those calls. A route whose name ends with <c>Format</c> has placeholders for identifiers
/// and is filled in with <c>string.Format</c>.
/// </summary>
public static class IntegrationConstants
{
    public const string DependenciesClientName = "dependencies";

    public static readonly TimeSpan DependencyTimeout = TimeSpan.FromSeconds(5);

    /// <summary>For how long, in seconds, a checked session is trusted; never longer than the session itself.</summary>
    public const int ActorTrustSeconds = 30;

    // Authentication
    public const string TokenPath = "connect/token";
    public const string SessionValidationPath = "internal/v1/sessions/validate";

    // User Management
    public const string SelfProfilePath = "api/v1/users/me";
    public const string UserStatusPathFormat = "internal/v1/users/{0:D}/status";
    public const string DocumentProfilePathFormat = "internal/v1/users/{0:D}/document-profile";
    public const string StudentBindingPathFormat = "internal/v1/profiles/student/{0:D}";
    public const string ActiveUserStatus = "Active";

    // School Management
    public const string DocumentAuthorityPath = "internal/v1/documents/authority";

    // Learning Tracking
    public const string DefaultLearningBaseUrl = "https://localhost:7500/";
    public const string EvidencePathFormat =
        "internal/v1/documents/evidence/{0:D}?schoolId={1:D}&enrollmentId={2:D}&actorUserId={3:D}";
    public const string DecisionPathFormat = "internal/v1/documents/decisions/{0:D}";
    public const string DecisionLookupPathFormat = DecisionPathFormat + "?schoolId={1:D}&actorUserId={2:D}";
    public const string EnrollmentRevisionPathFormat =
        "internal/v1/documents/enrollments/{0:D}/revision?schoolId={1:D}";

    /// <summary>A source snapshot version is "evidence-", the snapshot ID and the revision of the evidence.</summary>
    public const string SourceSnapshotVersionPrefix = "evidence-";

    // Service Bus
    public const string EventRejectedReason = "DocumentEventRejected";
    public const string EventRejectedDescription = "Inspect event identifiers and authoritative state before redrive.";
}
