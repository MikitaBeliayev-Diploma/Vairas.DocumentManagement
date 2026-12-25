namespace Vairas.DocumentManagement.Business.Mappings;

public static class TrainingContractMappings
{
    public static ContractDto ToDto(this TrainingContract contract, IEnumerable<ContractSignedCopy> signedCopies)
    {
        return new(
            contract.ContractId,
            contract.EnrollmentId,
            contract.StudentId,
            contract.TemplateVersionId,
            contract.Status,
            contract.Revision,
            contract.ReplacesContractId,
            signedCopies
                .OrderBy(copy => copy.CopyNo)
                .Select(copy => new SignedCopyDto(
                    copy.SignedCopyId,
                    copy.CopyNo,
                    copy.FileId,
                    copy.IsCurrent,
                    copy.DeclaredSignedAt,
                    copy.RecordedAt,
                    copy.Basis
                ))
                .ToArray()
        );
    }
}
