namespace Vairas.DocumentManagement.Controllers.DocumentDownloads.Responses;

/// <summary>Opaque authenticated service URL; private Blob URLs are never exposed.</summary>
public sealed record DocumentDownloadResponse(Guid DocumentId, string DownloadUrl, DateTimeOffset ExpiresAt);
