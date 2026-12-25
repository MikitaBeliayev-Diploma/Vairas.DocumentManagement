namespace Vairas.DocumentManagement.Security.Actors;

public sealed class DocumentActorFactory(AuthSessionClient sessions, SelfProfileClient profiles, TimeProvider clock)
    : IDocumentActorFactory
{
    /// <summary>
    /// Turns the signed token of a request into the acting user. The order of the checks decides which error the
    /// caller sees: the token, then the session, then the bearer header, then the profile.
    /// </summary>
    public async Task<DocumentActor> CreateAsync(HttpContext http, CancellationToken ct)
    {
        var authenticated = await http.AuthenticateAsync(SecurityConstants.UserScheme);
        if (
            !authenticated.Succeeded
            || authenticated.Principal is not ClaimsPrincipal user
            || !Guid.TryParse(user.FindFirstValue(SecurityConstants.SubjectClaim), out var identityId)
            || !Guid.TryParse(user.FindFirstValue(SecurityConstants.SessionIdClaim), out var sessionId)
        )
        {
            throw new UnauthorizedException(ErrorMessages.InvalidIdentity);
        }

        var started = clock.GetUtcNow();
        var sessionValidUntil = await sessions.ValidateAsync(identityId, sessionId, ct);
        if (sessionValidUntil <= clock.GetUtcNow())
        {
            throw new UnauthorizedException(ErrorMessages.SessionInvalid);
        }

        var authorizationHeader = http.Request.Headers.Authorization.ToString();
        if (!authorizationHeader.StartsWith(SecurityConstants.BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedException();
        }

        var profile = await profiles.GetAsync(authorizationHeader[SecurityConstants.BearerPrefix.Length..], ct);
        // The actor is trusted for a short time from the start of the check, and never longer than the session.
        var trustedUntil = started.AddSeconds(IntegrationConstants.ActorTrustSeconds);
        return new(
            identityId,
            sessionId,
            profile.UserId,
            profile.StudentId,
            profile.TeacherId,
            sessionValidUntil < trustedUntil ? sessionValidUntil : trustedUntil,
            CorrelationMiddleware.GetId(http)
        );
    }
}
