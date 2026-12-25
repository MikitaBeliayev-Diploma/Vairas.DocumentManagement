namespace Vairas.DocumentManagement.Mappings;

public static class TrainingContractMappings
{
    public static AttachSignedCopyCommand ToCommand(
        this AttachSignedCopyRequest request,
        Guid schoolId,
        Guid contractId,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            ContractId = contractId,
            OperationId = operationId,
            FileId = request.FileId,
            ExpectedRevision = request.ExpectedRevision,
            DeclaredSignedAt = request.DeclaredSignedAt,
            Basis = request.Basis,
        };
    }

    public static CancelContractCommand ToCancelContractCommand(
        this RevisionRequest request,
        Guid schoolId,
        Guid contractId,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            ContractId = contractId,
            OperationId = operationId,
            ExpectedRevision = request.ExpectedRevision,
            Reason = request.Reason,
        };
    }

    public static ContractResponse ToResponse(this ContractDto contract)
    {
        return new(
            contract.ContractId,
            contract.EnrollmentId,
            contract.StudentId,
            contract.TemplateVersionId,
            contract.Status,
            contract.Revision,
            contract.ReplacesContractId,
            contract.SignedCopies.Select(x => x.ToResponse()).ToArray()
        );
    }

    public static SignedCopyResponse ToResponse(this SignedCopyDto copy)
    {
        return new(
            copy.SignedCopyId,
            copy.CopyNo,
            copy.FileId,
            copy.IsCurrent,
            copy.DeclaredSignedAt,
            copy.RecordedAt,
            copy.Basis
        );
    }
}
