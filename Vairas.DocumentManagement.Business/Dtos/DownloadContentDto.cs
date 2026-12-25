namespace Vairas.DocumentManagement.Business.Dtos;

public sealed record DownloadContentDto(byte[] Bytes, string MediaType, string Name);
