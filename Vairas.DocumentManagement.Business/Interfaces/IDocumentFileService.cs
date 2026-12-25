namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IDocumentFileService
{
    Task<FileDto> GetFileAsync(Guid schoolId, Guid fileId, DocumentActor actor, CancellationToken ct);
    Task<CommandAnswer<FileDto>> UploadFileAsync(UploadFileCommand command, DocumentActor actor, CancellationToken ct);
}
