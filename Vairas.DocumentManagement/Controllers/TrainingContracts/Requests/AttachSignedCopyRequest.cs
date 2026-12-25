namespace Vairas.DocumentManagement.Controllers.TrainingContracts.Requests;

/// <summary>Attach an already scanned PDF and declare its external signing basis.</summary>
public sealed record AttachSignedCopyRequest(
    Guid FileId,
    long ExpectedRevision,
    DateTimeOffset DeclaredSignedAt,
    string Basis
);
