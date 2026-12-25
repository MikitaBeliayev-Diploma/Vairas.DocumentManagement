namespace Vairas.DocumentManagement.Business.Dtos;

/// <summary>A journal or a report with the versions the reader may see and the version that is in use.</summary>
public sealed record DocumentDto(
    Guid DocumentId,
    Guid EnrollmentId,
    DocumentKind Kind,
    long Revision,
    Guid? CurrentVersionId,
    DocumentVersionDto[] Versions
);
