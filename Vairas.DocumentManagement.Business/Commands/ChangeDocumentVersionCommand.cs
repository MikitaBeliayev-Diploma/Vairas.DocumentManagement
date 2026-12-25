namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>
/// Reviews, withdraws, selects or clears one version of a document. The four commands carry the same data: the
/// revisions of the document and of the version the administrator saw, and the reason.
/// </summary>
public sealed record ChangeDocumentVersionCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid DocumentId { get; init; }
    public required Guid VersionId { get; init; }
    public required Guid OperationId { get; init; }
    public required long ExpectedRevision { get; init; }
    public required long ExpectedVersionRevision { get; init; }
    public required string Reason { get; init; }
}
