namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>
/// Asks for a download link of a document or a contract. Without a version the current one is meant; for a contract
/// the version is the ID of a signed copy.
/// </summary>
public sealed record RequestDownloadCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid DocumentId { get; init; }
    public required Guid? VersionId { get; init; }

    /// <summary>Asks for a version as a record of the past, not as the document that is in use now.</summary>
    public required bool Historical { get; init; }
    public required string Format { get; init; }
}
