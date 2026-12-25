namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>A generated training contract of one enrollment. Its file is fixed; signed copies are attached to it.</summary>
public sealed class TrainingContract
{
    public required Guid ContractId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid EnrollmentId { get; init; }
    public required Guid StudentId { get; init; }
    public required Guid TemplateVersionId { get; init; }
    public required Guid GeneratedFileId { get; init; }
    public required Guid BasisFileId { get; init; }
    public string BasisSchemaVersion { get; init; } = "";
    public ContractStatus Status { get; set; } = ContractStatus.Generated;
    public Guid? ReplacesContractId { get; init; }
    public required Guid GeneratedBy { get; init; }
    public DateTimeOffset GeneratedAt { get; init; }
    public long Revision { get; set; } = 1;

    public bool IsCancelled => Status == ContractStatus.Cancelled;

    public void RecordSignedCopy()
    {
        Status = ContractStatus.Signed;
        Revision++;
    }

    public void Cancel()
    {
        Status = ContractStatus.Cancelled;
        Revision++;
    }
}
