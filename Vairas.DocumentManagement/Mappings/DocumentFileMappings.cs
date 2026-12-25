namespace Vairas.DocumentManagement.Mappings;

public static class DocumentFileMappings
{
    public static FileResponse ToResponse(this FileDto file)
    {
        return new(file.FileId, file.ScanStatus, file.Sha256, file.ByteLength);
    }
}
