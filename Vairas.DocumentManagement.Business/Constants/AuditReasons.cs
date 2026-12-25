namespace Vairas.DocumentManagement.Business.Constants;

/// <summary>The reasons the service itself writes into the history when the user gives none.</summary>
public static class AuditReasons
{
    public const string TemplateCreated = "Template created.";
    public const string TemplateRenamed = "Template renamed.";
    public const string TemplateVersionUploaded = "Immutable template version uploaded.";
    public const string ContractGenerated = "Contract generated from frozen owner projections.";
    public const string VersionRendered = "Exact evidence snapshot rendered.";
    public const string VersionPrepared = "New immutable document version prepared.";
    public const string EvidenceAdvanced = "Owner dependency revision advanced.";
    public const string ReviewedPrefix = "Reviewed: ";
}
