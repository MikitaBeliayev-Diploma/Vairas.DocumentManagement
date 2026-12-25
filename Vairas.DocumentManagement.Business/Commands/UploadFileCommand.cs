namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>Stores an uploaded file in the private storage and has it scanned.</summary>
public sealed record UploadFileCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid OperationId { get; init; }

    /// <summary>The purpose as the client named it; it is checked only after the actor is authorized.</summary>
    public required string Purpose { get; init; }
    public required byte[] Content { get; init; }
}
