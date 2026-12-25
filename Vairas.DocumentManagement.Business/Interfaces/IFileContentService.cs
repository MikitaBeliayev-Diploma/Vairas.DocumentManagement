namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Reads and writes the bytes of the files and has them scanned.</summary>
public interface IFileContentService
{
    /// <summary>
    /// The bytes of a file. Throws <see cref="ServiceUnavailableException"/> when they do not match the size and
    /// the checksum recorded when the file was stored.
    /// </summary>
    Task<byte[]> ReadAsync(FileObject file, CancellationToken ct);

    /// <summary>Stores the bytes, records the file and has it scanned. Returns the file with the verdict so far.</summary>
    Task<FileObject> SaveAsync(
        Guid schoolId,
        Guid userId,
        FilePurpose purpose,
        byte[] bytes,
        string mediaType,
        CancellationToken ct
    );

    /// <summary>Has a file scanned that has no verdict yet. A file that already has one is left alone.</summary>
    Task ScanAsync(Guid schoolId, Guid fileId, CancellationToken ct);
}
