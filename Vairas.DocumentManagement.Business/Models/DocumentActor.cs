namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// The signed-in user on whose behalf a request runs. It comes from the token and the session, never from the
/// request body, and is trusted only until <see cref="ValidUntil"/>.
/// </summary>
public sealed record DocumentActor(
    Guid IdentityId,
    Guid SessionId,
    Guid UserId,
    Guid? StudentId,
    Guid? TeacherId,
    DateTimeOffset ValidUntil,
    string CorrelationId
);
