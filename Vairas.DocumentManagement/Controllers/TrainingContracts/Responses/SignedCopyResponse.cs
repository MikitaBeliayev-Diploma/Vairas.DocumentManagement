namespace Vairas.DocumentManagement.Controllers.TrainingContracts.Responses;

/// <summary>Externally signed copy registration; no cryptographic signature assurance.</summary>
public sealed record SignedCopyResponse(
    Guid SignedCopyId,
    int CopyNo,
    Guid FileId,
    bool IsCurrent,
    DateTimeOffset DeclaredSignedAt,
    DateTimeOffset RecordedAt,
    string Basis
);
