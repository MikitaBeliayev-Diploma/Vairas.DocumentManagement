namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IFileObjectRepository
{
    Task<FileObject?> FindAsync(Guid schoolId, Guid fileId, CancellationToken ct);
    void Add(FileObject file);
}
