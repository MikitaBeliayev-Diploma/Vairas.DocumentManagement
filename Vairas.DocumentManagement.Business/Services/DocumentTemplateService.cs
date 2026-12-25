namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// Templates of a school and their versions. Only administrators of the school work with templates. Every command
/// follows the same order, and the order decides which error the client sees: authorize the actor, check the
/// arguments, return the saved answer of a repeated command, check the current state, change it, record it.
/// </summary>
public sealed class DocumentTemplateService(
    IUnitOfWork unitOfWork,
    IDocumentTemplateRepository templates,
    IFileObjectRepository files,
    IDocumentAuthorizationService authorization,
    IDocumentCommandJournal journal,
    IDocumentAuditService audit,
    IFileContentService content,
    IDocumentRenderer renderer,
    TimeProvider clock
) : IDocumentTemplateService
{
    public async Task<TemplateDto[]> ListTemplatesAsync(Guid schoolId, DocumentActor actor, CancellationToken ct)
    {
        await authorization.AuthorizeAsync(schoolId, null, actor, administratorRequired: true, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var result = new List<TemplateDto>();
        var found = await templates.ListAsync(schoolId, ct);
        foreach (var template in found.OrderBy(template => template.Name).ThenBy(template => template.TemplateId))
        {
            result.Add(await ToDtoAsync(template, ct));
        }

        return result.ToArray();
    }

    public async Task<TemplateDto> GetTemplateAsync(
        Guid schoolId,
        Guid templateId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        await authorization.AuthorizeAsync(schoolId, null, actor, administratorRequired: true, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        return await ToDtoAsync(await FindTemplateAsync(schoolId, templateId, ct), ct);
    }

    public async Task<CommandAnswer<TemplateDto>> CreateTemplateAsync(
        CreateTemplateCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            null,
            actor,
            administratorRequired: true,
            ct
        );
        DocumentCommandValidator.RequireText(command.Name, DocumentTemplateMetadata.NameMaxLength);
        var kind = DocumentCommandValidator.ParseKind(command.Kind);
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.CreateTemplate,
            CommandFingerprint.Compute(command, actor.UserId),
            actor,
            authority
        );

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<TemplateDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        var template = new DocumentTemplate
        {
            TemplateId = Guid.NewGuid(),
            SchoolId = command.SchoolId,
            Kind = kind,
            Name = command.Name,
        };
        templates.Add(template);
        await audit.RecordTemplateAsync(
            template,
            AuditActions.Created,
            versionId: null,
            receipt,
            AuditReasons.TemplateCreated,
            ct
        );
        receipt.TemplateId = template.TemplateId;
        return await journal.CompleteAsync(transaction, receipt, await ToDtoAsync(template, ct), ct);
    }

    public async Task<CommandAnswer<TemplateDto>> RenameTemplateAsync(
        RenameTemplateCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            null,
            actor,
            administratorRequired: true,
            ct
        );
        DocumentCommandValidator.RequireText(command.Name, DocumentTemplateMetadata.NameMaxLength);
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.RenameTemplate,
            CommandFingerprint.Compute(command, actor.UserId),
            actor,
            authority
        );

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<TemplateDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        var template = await FindTemplateAsync(command.SchoolId, command.TemplateId, ct);
        DocumentCommandValidator.RequireRevision(template.Revision, command.ExpectedRevision);
        template.Rename(command.Name);
        await audit.RecordTemplateAsync(
            template,
            AuditActions.Renamed,
            versionId: null,
            receipt,
            AuditReasons.TemplateRenamed,
            ct
        );
        receipt.TemplateId = template.TemplateId;
        return await journal.CompleteAsync(transaction, receipt, await ToDtoAsync(template, ct), ct);
    }

    public async Task<CommandAnswer<TemplateDto>> AddVersionAsync(
        AddTemplateVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            null,
            actor,
            administratorRequired: true,
            ct
        );
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.AddTemplateVersion,
            CommandFingerprint.Compute(command, actor.UserId),
            actor,
            authority
        );

        // The file is read and checked outside a writing transaction: it may be large.
        FileObject file;
        DocumentTemplate found;
        await using (var read = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: false, ct))
        {
            var earlier = await journal.FindSavedAnswerAsync<TemplateDto>(context, ct);
            if (earlier is not null)
            {
                return earlier;
            }

            file = await FindFileAsync(command.SchoolId, command.FileId, ct);
            found = await FindTemplateAsync(command.SchoolId, command.TemplateId, ct);
        }

        DocumentCommandValidator.RequireUsable(file, FilePurpose.Template);
        renderer.ValidateTemplate(await content.ReadAsync(file, ct), found.Kind);

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<TemplateDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        var template = await FindTemplateAsync(command.SchoolId, command.TemplateId, ct);
        DocumentCommandValidator.RequireRevision(template.Revision, command.ExpectedRevision);
        DocumentCommandValidator.RequireUsable(
            await FindFileAsync(command.SchoolId, command.FileId, ct),
            FilePurpose.Template
        );
        var versions = await templates.ListVersionsAsync(command.SchoolId, command.TemplateId, ct);
        var version = new TemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(),
            SchoolId = command.SchoolId,
            TemplateId = command.TemplateId,
            VersionNo = versions.Count == 0 ? 1 : versions.Max(existing => existing.VersionNo) + 1,
            FileId = command.FileId,
            CreatedBy = actor.UserId,
            CreatedAt = clock.GetUtcNow(),
        };
        template.RecordNewVersion();
        templates.AddVersion(version);
        await audit.RecordTemplateAsync(
            template,
            AuditActions.VersionAdded,
            version.TemplateVersionId,
            receipt,
            AuditReasons.TemplateVersionUploaded,
            ct
        );
        receipt.TemplateId = template.TemplateId;
        receipt.TemplateVersionId = version.TemplateVersionId;
        return await journal.CompleteAsync(transaction, receipt, await ToDtoAsync(template, ct), ct);
    }

    public Task<CommandAnswer<TemplateDto>> ActivateVersionAsync(
        ChangeTemplateVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        return ChangeVersionAsync(command, activate: true, actor, ct);
    }

    public Task<CommandAnswer<TemplateDto>> ArchiveVersionAsync(
        ChangeTemplateVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        return ChangeVersionAsync(command, activate: false, actor, ct);
    }

    private async Task<CommandAnswer<TemplateDto>> ChangeVersionAsync(
        ChangeTemplateVersionCommand command,
        bool activate,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            null,
            actor,
            administratorRequired: true,
            ct
        );
        DocumentCommandValidator.RequireText(command.Reason);
        var commandName = activate ? CommandNames.ActivateTemplateVersion : CommandNames.ArchiveTemplateVersion;
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            commandName,
            CommandFingerprint.Compute(commandName, command, actor.UserId),
            actor,
            authority
        );

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<TemplateDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        var template = await FindTemplateAsync(command.SchoolId, command.TemplateId, ct);
        var version = await FindVersionAsync(command.SchoolId, command.VersionId, ct);
        if (version.TemplateId != command.TemplateId)
        {
            throw new NotFoundException();
        }

        DocumentCommandValidator.RequireRevision(template.Revision, command.ExpectedRevision);
        if (version.IsArchived || activate && !version.CanBeActivated)
        {
            throw new UnprocessableEntityException(ErrorMessages.TemplateTransitionNotAllowed);
        }

        if (activate)
        {
            await ActivateAsync(template, version, ct);
        }
        else
        {
            version.Archive();
            template.Archive(version.TemplateVersionId);
        }

        await audit.RecordTemplateAsync(
            template,
            activate ? AuditActions.VersionActivated : AuditActions.VersionArchived,
            version.TemplateVersionId,
            receipt,
            command.Reason,
            ct
        );
        receipt.TemplateId = template.TemplateId;
        receipt.TemplateVersionId = version.TemplateVersionId;
        return await journal.CompleteAsync(transaction, receipt, await ToDtoAsync(template, ct), ct);
    }

    private async Task ActivateAsync(DocumentTemplate template, TemplateVersion version, CancellationToken ct)
    {
        if (template.ActiveVersionId is Guid previousId)
        {
            (await FindVersionAsync(template.SchoolId, previousId, ct)).Archive();
            // A template has at most one active version, and the database checks it on every save: the previous
            // version has to be archived there before the new one becomes active.
            await unitOfWork.SaveChangesAsync(ct);
        }

        version.Activate();
        template.Activate(version.TemplateVersionId);
    }

    private async Task<TemplateDto> ToDtoAsync(DocumentTemplate template, CancellationToken ct)
    {
        return template.ToDto(await templates.ListVersionsAsync(template.SchoolId, template.TemplateId, ct));
    }

    private async Task<DocumentTemplate> FindTemplateAsync(Guid schoolId, Guid templateId, CancellationToken ct)
    {
        return await templates.FindAsync(schoolId, templateId, ct) ?? throw new NotFoundException();
    }

    private async Task<TemplateVersion> FindVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct)
    {
        return await templates.FindVersionAsync(schoolId, versionId, ct) ?? throw new NotFoundException();
    }

    private async Task<FileObject> FindFileAsync(Guid schoolId, Guid fileId, CancellationToken ct)
    {
        return await files.FindAsync(schoolId, fileId, ct) ?? throw new NotFoundException();
    }
}
