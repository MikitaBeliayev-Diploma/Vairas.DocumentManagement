namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>Asks to generate the training contract of an enrollment from the active version of a template.</summary>
public sealed record GenerateContractCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid OperationId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public required Guid TemplateId { get; init; }
    public required Guid? ReplacesContractId { get; init; }
}
