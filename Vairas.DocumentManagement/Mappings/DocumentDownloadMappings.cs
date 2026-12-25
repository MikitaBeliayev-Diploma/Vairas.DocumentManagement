namespace Vairas.DocumentManagement.Mappings;

public static class DocumentDownloadMappings
{
    public static DocumentDownloadResponse ToResponse(this DocumentDownloadDto download)
    {
        return new(download.DocumentId, download.DownloadUrl, download.ExpiresAt);
    }
}
