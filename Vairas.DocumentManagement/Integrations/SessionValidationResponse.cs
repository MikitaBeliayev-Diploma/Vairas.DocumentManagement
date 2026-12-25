namespace Vairas.DocumentManagement.Integrations;

/// <summary>The reply of Authentication to a session check.</summary>
internal sealed record SessionValidationResponse(
    bool Active,
    Guid IdentityId,
    Guid SessionId,
    DateTimeOffset ValidUntil
);
