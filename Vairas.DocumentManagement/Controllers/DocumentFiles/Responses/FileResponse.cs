namespace Vairas.DocumentManagement.Controllers.DocumentFiles.Responses;

/// <summary>Clean or pending uploaded file receipt.</summary>
public sealed record FileResponse(Guid FileId, ScanStatus ScanStatus, string Sha256, long ByteLength);
