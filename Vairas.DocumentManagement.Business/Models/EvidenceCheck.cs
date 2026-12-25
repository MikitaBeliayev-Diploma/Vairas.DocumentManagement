namespace Vairas.DocumentManagement.Business.Models;

/// <summary>A requirement Learning Tracking checked, with the outcome and an explanation for the administrator.</summary>
public sealed record EvidenceCheck(string Code, string Field, string Outcome, string Explanation);
