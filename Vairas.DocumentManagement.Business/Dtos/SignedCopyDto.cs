namespace Vairas.DocumentManagement.Business.Dtos;

/// <summary>A registered scan of a contract signed on paper. The service does not verify the signature itself.</summary>
public sealed record SignedCopyDto(
    Guid SignedCopyId,
    int CopyNo,
    Guid FileId,
    bool IsCurrent,
    DateTimeOffset DeclaredSignedAt,
    DateTimeOffset RecordedAt,
    string Basis
);
