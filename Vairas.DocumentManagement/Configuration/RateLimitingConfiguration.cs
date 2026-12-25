namespace Vairas.DocumentManagement.Configuration;

public static class RateLimitingConfiguration
{
    private const string HealthPartition = "health";
    private const string AnonymousPartition = "anonymous";

    /// <summary>
    /// Limits the requests of one user, or of one address when nobody is signed in, to a fixed number a minute.
    /// The health routes are not limited.
    /// </summary>
    public static IServiceCollection AddRequestRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                http.Request.Path.StartsWithSegments(ApiConstants.HealthRoutePrefix)
                    ? RateLimitPartition.GetNoLimiter(HealthPartition)
                    : RateLimitPartition.GetFixedWindowLimiter(
                        http.User.FindFirst(SecurityConstants.SubjectClaim)?.Value
                            ?? http.Connection.RemoteIpAddress?.ToString()
                            ?? AnonymousPartition,
                        _ =>
                            new()
                            {
                                PermitLimit = ApiConstants.RequestsPerMinute,
                                Window = TimeSpan.FromMinutes(1),
                                QueueLimit = 0,
                            }
                    )
            );
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = ApiConstants.RateLimitRetryAfterSeconds;
                await context.HttpContext.WriteProblemAsync(
                    StatusCodes.Status429TooManyRequests,
                    ApiErrorCodes.RateLimitExceeded,
                    ApiConstants.RateLimitExceededTitle,
                    ct
                );
            };
        });
        return services;
    }
}
