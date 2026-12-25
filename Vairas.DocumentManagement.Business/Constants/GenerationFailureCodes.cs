namespace Vairas.DocumentManagement.Business.Constants;

/// <summary>Why a generation job failed, as stored with the job and shown to the administrator.</summary>
public static class GenerationFailureCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string AuthenticationRequired = "AUTHENTICATION_REQUIRED";
    public const string AccessDenied = "ACCESS_DENIED";
    public const string NotFound = "NOT_FOUND";
    public const string ResourceConflict = "RESOURCE_CONFLICT";
    public const string BusinessRuleRejected = "BUSINESS_RULE_REJECTED";
    public const string DependencyUnavailable = "DEPENDENCY_UNAVAILABLE";

    /// <summary>Anything unexpected: the job could not be carried out for a reason that is not the request's.</summary>
    public const string GenerationUnavailable = "GENERATION_UNAVAILABLE";

    public static string From(Exception exception)
    {
        return exception switch
        {
            BadRequestException => ValidationFailed,
            UnauthorizedException => AuthenticationRequired,
            ForbiddenException => AccessDenied,
            NotFoundException => NotFound,
            ConflictException => ResourceConflict,
            UnprocessableEntityException => BusinessRuleRejected,
            ServiceUnavailableException => DependencyUnavailable,
            _ => GenerationUnavailable,
        };
    }

    /// <summary>
    /// A failure may pass when it is not the request's fault: a dependency did not answer, or something unexpected
    /// happened. A refusal of the request itself stays a refusal however often it is repeated.
    /// </summary>
    public static bool MayPass(Exception exception)
    {
        return exception is not VairasBaseException or ServiceUnavailableException;
    }
}
