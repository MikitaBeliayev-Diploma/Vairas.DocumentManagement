namespace Vairas.DocumentManagement.Security.Actors;

public interface IDocumentActorFactory
{
    Task<DocumentActor> CreateAsync(HttpContext http, CancellationToken ct);
}
