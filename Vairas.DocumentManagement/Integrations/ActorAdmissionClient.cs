namespace Vairas.DocumentManagement.Integrations;

public sealed class ActorAdmissionClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    AuthSessionClient sessions,
    IOptions<DependencyOptions> options,
    TimeProvider clock
) : DependencyClient(http, tokens), IActorAdmissionClient
{
    /// <summary>
    /// Checks again that the session is open and the user is active, and returns the actor trusted from now on.
    /// Needed where work continues long after the request that started it.
    /// </summary>
    public async Task<DocumentActor> ReadmitAsync(DocumentActor actor, CancellationToken ct)
    {
        var started = clock.GetUtcNow();
        var sessionValidUntil = await sessions.ValidateAsync(actor.IdentityId, actor.SessionId, ct);
        if (sessionValidUntil <= started)
        {
            throw new UnauthorizedException(ErrorMessages.SessionInvalid);
        }

        var status = await GetAsync<UserStatusResponse>(
            options.Value.UserManagementBaseUrl,
            Route(IntegrationConstants.UserStatusPathFormat, actor.UserId),
            ct
        );
        if (status.UserId != actor.UserId || !status.Active)
        {
            throw new ForbiddenException();
        }

        var trustedUntil = started.AddSeconds(IntegrationConstants.ActorTrustSeconds);
        return actor with { ValidUntil = sessionValidUntil < trustedUntil ? sessionValidUntil : trustedUntil };
    }
}
