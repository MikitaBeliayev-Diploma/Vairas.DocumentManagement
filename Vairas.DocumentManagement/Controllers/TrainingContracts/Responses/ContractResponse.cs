namespace Vairas.DocumentManagement.Controllers.TrainingContracts.Responses;

/// <summary>Retained immutable contract and current copy metadata.</summary>
public sealed record ContractResponse(
    Guid ContractId,
    Guid EnrollmentId,
    Guid StudentId,
    Guid TemplateVersionId,
    ContractStatus Status,
    long Revision,
    Guid? ReplacesContractId,
    SignedCopyResponse[] SignedCopies
);
