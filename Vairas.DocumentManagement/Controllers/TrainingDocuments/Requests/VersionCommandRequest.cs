namespace Vairas.DocumentManagement.Controllers.TrainingDocuments.Requests;

/// <summary>Review/publication command compares parent and child independently.</summary>
public sealed record VersionCommandRequest(long ExpectedRevision, long ExpectedVersionRevision, string Reason);
