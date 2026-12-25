namespace Vairas.DocumentManagement.Business.Commands;

/// <summary>
/// Asks to generate a practical journal or a completion report from one exact snapshot of the training evidence.
/// The template has to be named only when the school has several active templates of the kind.
/// </summary>
public sealed record GenerateTrainingDocumentCommand
{
    public required Guid SchoolId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public required Guid OperationId { get; init; }
    public required DocumentKind Kind { get; init; }
    public required string SourceSnapshotVersion { get; init; }
    public required Guid? TemplateId { get; init; }
}
