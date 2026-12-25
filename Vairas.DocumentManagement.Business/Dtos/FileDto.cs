namespace Vairas.DocumentManagement.Business.Dtos;

/// <summary>An uploaded file and the verdict of the malware scanner so far.</summary>
public sealed record FileDto(Guid FileId, ScanStatus ScanStatus, string Sha256, long ByteLength);
