namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IDocumentPublicationService
{
    /// <summary>
    /// Publishes a reviewed version. For review it is published at once; as ready it waits for the decision of
    /// Learning Tracking, which a worker asks for.
    /// </summary>
    Task<CommandAnswer<DocumentDto>> PublishVersionAsync(
        PublishVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    );

    /// <summary>Asks Learning Tracking about one waiting publication and ends it either way.</summary>
    Task ProcessPublicationAsync(Guid schoolId, Guid operationId, CancellationToken ct);
}
