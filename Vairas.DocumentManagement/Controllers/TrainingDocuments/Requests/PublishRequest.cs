namespace Vairas.DocumentManagement.Controllers.TrainingDocuments.Requests;

/// <summary>Publish as Ready or explicitly Review-only after recorded review.</summary>
public sealed record PublishRequest(long ExpectedRevision, long ExpectedVersionRevision, string Mode, string Reason);
