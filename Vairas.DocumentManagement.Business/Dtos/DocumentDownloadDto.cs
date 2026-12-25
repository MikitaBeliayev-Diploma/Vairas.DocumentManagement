namespace Vairas.DocumentManagement.Business.Dtos;

/// <summary>A short-lived link of the service itself. The address of the file in the private storage is never given out.</summary>
public sealed record DocumentDownloadDto(Guid DocumentId, string DownloadUrl, DateTimeOffset ExpiresAt);
