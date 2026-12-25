namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// The fingerprint of a command: a hash of who asked for what. It is stored with the receipt, and a repeated
/// operation ID with another fingerprint is refused. The canonical form (names and order of the fields) is fixed:
/// changing it would make every stored fingerprint differ from a repetition of the same command.
/// </summary>
public static class CommandFingerprint
{
    private const string Channel = "Web";

    public static string Compute(CreateTemplateCommand command, Guid userId)
    {
        return Compute(CommandNames.CreateTemplate, null, userId, new { command.Kind, command.Name });
    }

    public static string Compute(RenameTemplateCommand command, Guid userId)
    {
        return Compute(
            CommandNames.RenameTemplate,
            command.TemplateId,
            userId,
            new { command.Name, command.ExpectedRevision }
        );
    }

    public static string Compute(AddTemplateVersionCommand command, Guid userId)
    {
        return Compute(
            CommandNames.AddTemplateVersion,
            command.TemplateId,
            userId,
            new { command.FileId, command.ExpectedRevision }
        );
    }

    public static string Compute(string commandName, ChangeTemplateVersionCommand command, Guid userId)
    {
        return Compute(
            commandName,
            command.TemplateId,
            userId,
            new { Version = command.VersionId, Request = new { command.ExpectedRevision, command.Reason } }
        );
    }

    public static string Compute(UploadFileCommand command, Guid userId)
    {
        return Compute(
            CommandNames.UploadFile,
            null,
            userId,
            new { command.Purpose, Digest = DocumentRules.Digest(command.Content) }
        );
    }

    public static string Compute(GenerateContractCommand command, Guid userId)
    {
        return Compute(
            CommandNames.GenerateContract,
            command.EnrollmentId,
            userId,
            new
            {
                command.EnrollmentId,
                command.TemplateId,
                command.ReplacesContractId,
            }
        );
    }

    public static string Compute(GenerateTrainingDocumentCommand command, Guid userId)
    {
        return Compute(
            CommandNames.GenerateDocument(command.Kind),
            command.EnrollmentId,
            userId,
            new { command.SourceSnapshotVersion, command.TemplateId }
        );
    }

    public static string Compute(AttachSignedCopyCommand command, Guid userId)
    {
        return Compute(
            CommandNames.AttachSignedCopy,
            command.ContractId,
            userId,
            new
            {
                command.FileId,
                command.ExpectedRevision,
                command.DeclaredSignedAt,
                command.Basis,
            }
        );
    }

    public static string Compute(CancelContractCommand command, Guid userId)
    {
        return Compute(
            CommandNames.CancelContract,
            command.ContractId,
            userId,
            new { command.ExpectedRevision, command.Reason }
        );
    }

    public static string Compute(string commandName, ChangeDocumentVersionCommand command, Guid userId)
    {
        return Compute(
            commandName,
            command.DocumentId,
            userId,
            new
            {
                Version = command.VersionId,
                Request = new
                {
                    command.ExpectedRevision,
                    command.ExpectedVersionRevision,
                    command.Reason,
                },
            }
        );
    }

    public static string Compute(PublishVersionCommand command, Guid userId)
    {
        return Compute(
            CommandNames.Publish,
            command.DocumentId,
            userId,
            new
            {
                Version = command.VersionId,
                Request = new
                {
                    command.ExpectedRevision,
                    command.ExpectedVersionRevision,
                    command.Mode,
                    command.Reason,
                },
            }
        );
    }

    /// <summary>What the service does on its own has no request: the fingerprint only tells the receipts apart.</summary>
    public static string ComputeForSystem(string commandName, Guid operationId)
    {
        return DocumentRules.Digest(commandName + operationId);
    }

    private static string Compute(string command, Guid? target, Guid userId, object request)
    {
        return DocumentRules.Digest(
            StoredJson.Serialize(
                new
                {
                    command,
                    target,
                    UserId = userId,
                    channel = Channel,
                    request,
                }
            )
        );
    }
}
