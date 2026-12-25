namespace Vairas.DocumentManagement.Business.Constants;

/// <summary>
/// The names of the commands as they are stored in the receipts and hashed into the fingerprints. Changing a name
/// would make a repetition of an already stored command look like a different command.
/// </summary>
public static class CommandNames
{
    public const string CreateTemplate = "CreateTemplate";
    public const string RenameTemplate = "RenameTemplate";
    public const string AddTemplateVersion = "AddTemplateVersion";
    public const string ActivateTemplateVersion = "Template:activate";
    public const string ArchiveTemplateVersion = "Template:archive";
    public const string UploadFile = "UploadFile";
    public const string GenerateContract = "GenerateContract";
    public const string AttachSignedCopy = "AttachSignedCopy";
    public const string CancelContract = "CancelContract";
    public const string ReviewVersion = "Version:review";
    public const string WithdrawVersion = "Version:withdraw";
    public const string SelectVersion = "Version:select";
    public const string ClearCurrentVersion = "Version:clear";
    public const string Publish = "Publish";

    /// <summary>The service itself noticed that the training evidence of an enrollment moved on.</summary>
    public const string ReconcileEvidence = "ReconcileEvidence";

    /// <summary>Another service told that the training evidence of an enrollment may have moved on.</summary>
    public const string ReconcileEvent = "ReconcileEvent";

    private const string GenerateDocumentPrefix = "Generate:";

    public static string GenerateDocument(DocumentKind kind)
    {
        return GenerateDocumentPrefix + kind;
    }
}
