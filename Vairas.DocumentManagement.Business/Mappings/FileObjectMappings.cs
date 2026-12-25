namespace Vairas.DocumentManagement.Business.Mappings;

public static class FileObjectMappings
{
    public static FileDto ToDto(this FileObject file)
    {
        return new(file.FileId, file.ScanStatus, file.Sha256, file.ByteLength);
    }
}
