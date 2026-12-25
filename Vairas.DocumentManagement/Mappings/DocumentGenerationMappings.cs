namespace Vairas.DocumentManagement.Mappings;

public static class DocumentGenerationMappings
{
    public static GenerateContractCommand ToCommand(
        this GenerateContractRequest request,
        Guid schoolId,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            OperationId = operationId,
            EnrollmentId = request.EnrollmentId,
            TemplateId = request.TemplateId,
            ReplacesContractId = request.ReplacesContractId,
        };
    }

    public static GenerateTrainingDocumentCommand ToCommand(
        this GenerateTrainingDocumentRequest request,
        Guid schoolId,
        Guid enrollmentId,
        DocumentKind kind,
        Guid operationId
    )
    {
        return new()
        {
            SchoolId = schoolId,
            EnrollmentId = enrollmentId,
            OperationId = operationId,
            Kind = kind,
            SourceSnapshotVersion = request.SourceSnapshotVersion,
            TemplateId = request.TemplateId,
        };
    }

    public static DocumentJobResponse ToResponse(this DocumentJobDto job)
    {
        return new(
            job.JobId,
            job.Status,
            job.DocumentId,
            job.Ready,
            job.MissingItems,
            job.SourceSnapshotVersion,
            job.DocumentState,
            job.ErrorCode
        );
    }
}
