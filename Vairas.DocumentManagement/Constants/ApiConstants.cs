namespace Vairas.DocumentManagement.Constants;

/// <summary>Names that are part of the HTTP contract: headers, problem fields and the texts of problem responses.</summary>
public static class ApiConstants
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string CorrelationIdHeader = "X-Correlation-ID";
    public const string UserAuthorizationHeader = "X-User-Authorization";
    public const string ContentTypeOptionsHeader = "X-Content-Type-Options";

    /// <summary>Tells the browser to trust the declared type of a downloaded file and not to guess it.</summary>
    public const string NoSniff = "nosniff";

    /// <summary>Routes under this prefix are called by other services, never by a browser.</summary>
    public const string InternalRoutePrefix = "/internal";

    /// <summary>The health routes are polled by the platform and are not counted against the request limit.</summary>
    public const string HealthRoutePrefix = "/health";

    public const string ProblemContentType = "application/problem+json";
    public const string ProblemCodeField = "code";
    public const string ProblemCorrelationIdField = "correlationId";

    public const string RequestInvalidTitle = "The request is invalid.";
    public const string RequestNotCompletedTitle = "The request could not be completed.";
    public const string UnexpectedErrorTitle = "An unexpected error occurred.";
    public const string AuthenticationRequiredTitle = "Authentication required.";
    public const string AccessDeniedTitle = "Access denied.";
    public const string RateLimitExceededTitle = "Request limit exceeded.";

    /// <summary>How many requests one user, or one address without a user, may send in a minute.</summary>
    public const int RequestsPerMinute = 120;

    /// <summary>After how many seconds a client that hit the request limit should try again.</summary>
    public const string RateLimitRetryAfterSeconds = "60";

    /// <summary>
    /// The largest upload request the host reads at all. A little above the largest file, because the request
    /// carries the multipart envelope too; the exact file limit is <see cref="DocumentOptions.MaxUploadBytes"/>.
    /// </summary>
    public const long MaxUploadRequestBytes = 21 * 1024 * 1024;

    /// <summary>The format of a download when the caller names none.</summary>
    public const string DefaultDownloadFormat = ArtifactFormats.Pdf;
}
