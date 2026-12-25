namespace Vairas.DocumentManagement.Controllers.Common.Requests;

/// <summary>Exact expected root revision and auditable reason.</summary>
public sealed record RevisionRequest(long ExpectedRevision, string Reason);
