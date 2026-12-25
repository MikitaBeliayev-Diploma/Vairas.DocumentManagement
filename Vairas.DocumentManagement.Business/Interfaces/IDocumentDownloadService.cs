namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IDocumentDownloadService
{
    /// <summary>Gives a link that the same user may follow for a short while.</summary>
    Task<DocumentDownloadDto> RequestDownloadAsync(
        RequestDownloadCommand command,
        DocumentActor actor,
        CancellationToken ct
    );

    /// <summary>The file behind a link, after checking again that the user may still have it.</summary>
    Task<DownloadContentDto> GetContentAsync(Guid schoolId, Guid grantId, DocumentActor actor, CancellationToken ct);
}
