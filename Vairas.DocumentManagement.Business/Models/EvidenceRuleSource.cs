namespace Vairas.DocumentManagement.Business.Models;

/// <summary>The exact edition of a rule the training programme was checked against.</summary>
public sealed record EvidenceRuleSource(
    string Code,
    string SourceUri,
    string Edition,
    string Applicability,
    Guid? VerifiedBy,
    DateTimeOffset? VerifiedAt
);
