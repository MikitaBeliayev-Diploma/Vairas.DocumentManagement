namespace Vairas.DocumentManagement.Business.Services;

public sealed class FileContentService(
    IUnitOfWork unitOfWork,
    IFileObjectRepository files,
    IFileStorage storage,
    IFileScanner scanner,
    TimeProvider clock
) : IFileContentService
{
    public async Task<byte[]> ReadAsync(FileObject file, CancellationToken ct)
    {
        var bytes = await storage.GetAsync(file.StorageKey, file.ByteLength, ct);
        if (bytes.LongLength != file.ByteLength || DocumentRules.Digest(bytes) != file.Sha256)
        {
            throw new ServiceUnavailableException(ErrorMessages.FileIntegrityFailure);
        }

        return bytes;
    }

    public async Task<FileObject> SaveAsync(
        Guid schoolId,
        Guid userId,
        FilePurpose purpose,
        byte[] bytes,
        string mediaType,
        CancellationToken ct
    )
    {
        var fileId = Guid.NewGuid();
        var key = $"{schoolId:D}/{fileId:D}";
        // The bytes go first: a record without a file would be worse than a file nobody knows about.
        await storage.PutAsync(key, bytes, mediaType, ct);
        var file = new FileObject
        {
            FileId = fileId,
            SchoolId = schoolId,
            Purpose = purpose,
            StorageKey = key,
            Sha256 = DocumentRules.Digest(bytes),
            ByteLength = bytes.LongLength,
            MediaType = mediaType,
            UploadedBy = userId,
            UploadedAt = clock.GetUtcNow(),
        };
        await using (var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: true, ct))
        {
            files.Add(file);
            await transaction.CommitAsync(ct);
        }

        await ScanAsync(schoolId, fileId, ct);
        await using var read = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        return await FindFileAsync(schoolId, fileId, ct);
    }

    public async Task ScanAsync(Guid schoolId, Guid fileId, CancellationToken ct)
    {
        FileObject file;
        await using (var read = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            file = await FindFileAsync(schoolId, fileId, ct);
        }

        if (!file.IsAwaitingScan)
        {
            return;
        }

        // No transaction is open while the file is read and scanned: both may take long.
        var verdict = await scanner.ScanAsync(await ReadAsync(file, ct), ct);
        if (verdict == ScanStatus.Pending)
        {
            return;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: true, ct);
        var current = await FindFileAsync(schoolId, fileId, ct);
        if (current.IsAwaitingScan)
        {
            current.RecordScan(verdict);
            await transaction.CommitAsync(ct);
        }
    }

    private async Task<FileObject> FindFileAsync(Guid schoolId, Guid fileId, CancellationToken ct)
    {
        return await files.FindAsync(schoolId, fileId, ct) ?? throw new NotFoundException();
    }
}
