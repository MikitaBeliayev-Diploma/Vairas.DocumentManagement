namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>The malware scanner.</summary>
public interface IFileScanner
{
    /// <summary>
    /// The verdict about the bytes. <see cref="ScanStatus.Pending"/> means the scanner could not be asked now and
    /// the file is to be scanned again later.
    /// </summary>
    Task<ScanStatus> ScanAsync(byte[] bytes, CancellationToken ct);
}
