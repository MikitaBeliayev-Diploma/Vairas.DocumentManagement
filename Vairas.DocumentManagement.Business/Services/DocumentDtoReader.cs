namespace Vairas.DocumentManagement.Business.Services;

/// <summary>Reads a document together with the versions the reader may see.</summary>
public static class DocumentDtoReader
{
    /// <summary>Versions that are not published yet are shown to administrators only.</summary>
    public static async Task<DocumentDto> ReadAsync(
        ITrainingDocumentRepository documents,
        TrainingDocument document,
        bool administrator,
        CancellationToken ct
    )
    {
        var versions = new List<DocumentVersionDto>();
        var found = await documents.ListVersionsAsync(document.SchoolId, document.DocumentId, ct);
        foreach (var version in found.OrderBy(version => version.VersionNo))
        {
            if (!administrator && !version.IsVisibleToReaders)
            {
                continue;
            }

            var reviewed = await documents.IsReviewedAsync(document.SchoolId, version.DocumentVersionId, ct);
            versions.Add(version.ToDto(reviewed));
        }

        return document.ToDto(versions);
    }
}
