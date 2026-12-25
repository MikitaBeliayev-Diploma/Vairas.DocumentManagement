namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>The answer a command gave, kept as JSON so that a repetition of the command gets the same answer.</summary>
public sealed class OperationOutcome
{
    public required Guid Id { get; init; }
    public required Guid SchoolId { get; init; }
    public string ResponseJson { get; init; } = "";
}
