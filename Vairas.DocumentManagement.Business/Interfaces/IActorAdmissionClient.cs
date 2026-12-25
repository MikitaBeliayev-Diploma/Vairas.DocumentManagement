namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Asks Authentication and User Management whether a user may still act.</summary>
public interface IActorAdmissionClient
{
    /// <summary>
    /// Confirms again, without the token of the user, that the session is active and the user is not blocked.
    /// Returns the actor trusted for another short while. Used when a request takes long or is carried out later.
    /// </summary>
    Task<DocumentActor> ReadmitAsync(DocumentActor actor, CancellationToken ct);
}
