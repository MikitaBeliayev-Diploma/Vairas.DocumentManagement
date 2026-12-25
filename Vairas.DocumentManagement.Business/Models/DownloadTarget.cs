namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// The file a download link will lead to, and what it is a file of: a version of a document, a signed copy of a
/// contract, or the generated contract itself when neither is named.
/// </summary>
public sealed record DownloadTarget(Guid FileId, Guid? VersionId, Guid? SignedCopyId);
