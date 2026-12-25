namespace Vairas.DocumentManagement.Tests.Infrastructure;

/// <summary>A decision Learning Tracking stored for one operation, with the request it was asked with.</summary>
public sealed record LearningDecision(string Request, string Status, long EvaluatedRevision, DateTimeOffset DecidedAt);
