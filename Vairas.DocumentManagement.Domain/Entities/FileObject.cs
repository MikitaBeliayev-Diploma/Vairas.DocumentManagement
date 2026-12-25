namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>What the service knows about a file in the private storage. The bytes themselves are never changed.</summary>
public sealed class FileObject
{
    public required Guid FileId { get; init; }
    public required Guid SchoolId { get; init; }
    public string StorageKey { get; init; } = "";
    public FilePurpose Purpose { get; init; }
    public string Sha256 { get; init; } = "";
    public long ByteLength { get; init; }
    public string MediaType { get; init; } = "";
    public ScanStatus ScanStatus { get; set; } = ScanStatus.Pending;
    public required Guid UploadedBy { get; init; }
    public DateTimeOffset UploadedAt { get; init; }

    public bool IsAwaitingScan => ScanStatus == ScanStatus.Pending;

    /// <summary>A file may be used only after a clean scan, and only for what it was stored for.</summary>
    public bool IsUsableAs(FilePurpose purpose)
    {
        return ScanStatus == ScanStatus.Clean && Purpose == purpose;
    }

    public void RecordScan(ScanStatus verdict)
    {
        ScanStatus = verdict;
    }
}
