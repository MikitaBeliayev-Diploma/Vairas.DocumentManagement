namespace Vairas.DocumentManagement.Controllers.TrainingDocuments.Responses;

/// <summary>Document root with immutable version metadata and an explicit selected publication.</summary>
public sealed record DocumentResponse(
    Guid DocumentId,
    Guid EnrollmentId,
    DocumentKind Kind,
    long Revision,
    Guid? CurrentVersionId,
    DocumentVersionResponse[] Versions
);
