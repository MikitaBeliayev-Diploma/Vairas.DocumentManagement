namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class FileObjectRepository(DocumentDbContext db) : IFileObjectRepository
{
    public Task<FileObject?> FindAsync(Guid schoolId, Guid fileId, CancellationToken ct)
    {
        return db.FileObjects.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.FileId == fileId, ct);
    }

    public void Add(FileObject file)
    {
        db.FileObjects.Add(file);
    }
}
