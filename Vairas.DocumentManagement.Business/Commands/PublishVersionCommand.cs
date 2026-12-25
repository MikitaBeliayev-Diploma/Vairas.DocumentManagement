namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>Publishes a reviewed version, as ready for use or for review only.</summary>
public sealed record PublishVersionCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid DocumentId { get; init; }
    public required Guid VersionId { get; init; }
    public required Guid OperationId { get; init; }
    public required long ExpectedRevision { get; init; }
    public required long ExpectedVersionRevision { get; init; }

    /// <summary>The mode as the client named it; it is checked only after the actor is authorized.</summary>
    public required string Mode { get; init; }
    public required string Reason { get; init; }
}
