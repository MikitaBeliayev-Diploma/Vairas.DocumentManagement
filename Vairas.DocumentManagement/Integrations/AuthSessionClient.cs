namespace Vairas.DocumentManagement.Integrations;

public sealed class AuthSessionClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> options
) : DependencyClient(http, tokens)
{
    /// <summary>
    /// Asks Authentication whether the session of a signed token is still open. Returns the moment until which the
    /// answer may be relied on; the caller compares it with the time it trusts.
    /// </summary>
    public async Task<DateTimeOffset> ValidateAsync(Guid identityId, Guid sessionId, CancellationToken ct)
    {
        var session = await PostAsync<SessionValidationResponse>(
            options.Value.AuthBaseUrl,
            IntegrationConstants.SessionValidationPath,
            new { identityId, sessionId },
            ct
        );
        if (!session.Active || session.IdentityId != identityId || session.SessionId != sessionId)
        {
            throw new UnauthorizedException(ErrorMessages.SessionInvalid);
        }

        return session.ValidUntil;
    }
}
