namespace Vairas.DocumentManagement.Business.Dtos;

public sealed record ContractDto(
    Guid ContractId,
    Guid EnrollmentId,
    Guid StudentId,
    Guid TemplateVersionId,
    ContractStatus Status,
    long Revision,
    Guid? ReplacesContractId,
    SignedCopyDto[] SignedCopies
);
