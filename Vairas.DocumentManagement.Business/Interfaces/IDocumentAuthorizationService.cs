namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Checks who may act on the documents of a school, and for how long the check may be relied on.</summary>
public interface IDocumentAuthorizationService
{
    /// <summary>
    /// Asks School Management what the actor is in the school and, when given, in the enrollment. Throws
    /// <see cref="ForbiddenException"/> when an administrator is required and the actor is not one.
    /// </summary>
    Task<DocumentAuthority> AuthorizeAsync(
        Guid schoolId,
        Guid? enrollmentId,
        DocumentActor actor,
        bool administratorRequired,
        CancellationToken ct
    );

    /// <summary>Confirms again that the session of the actor is active. Used when a request takes long.</summary>
    Task<DocumentActor> ReadmitAsync(DocumentActor actor, CancellationToken ct);

    /// <summary>Confirms the session of a user whose request was stored and is carried out later by a worker.</summary>
    Task<DocumentActor> ReadmitAsync(
        Guid identityId,
        Guid sessionId,
        Guid userId,
        string correlationId,
        CancellationToken ct
    );

    /// <summary>Throws <see cref="ServiceUnavailableException"/> when the check of the session is too old to rely on.</summary>
    void RequireAdmission(DocumentActor actor);

    /// <summary>Throws <see cref="ServiceUnavailableException"/> when the answer of School Management is too old to rely on.</summary>
    void RequireUnexpired(DocumentAuthority authority);
}
