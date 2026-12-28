namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// Practical journals and completion reports and what administrators do with their versions, except publishing.
/// A document belongs to an enrollment, so the actor is authorized twice: first in the school, to read the document
/// at all, and then for the enrollment the document turned out to belong to.
/// </summary>
public sealed class TrainingDocumentService(
    IUnitOfWork unitOfWork,
    ITrainingDocumentRepository documents,
    IEvidenceCheckpointRepository checkpoints,
    IStateEventRepository events,
    IDocumentAuthorizationService authorization,
    IDocumentCommandJournal journal,
    IDocumentAuditService audit,
    IOwnerDecisionService ownerDecisions,
    TimeProvider clock
) : ITrainingDocumentService
{
    public async Task<DocumentDto[]> ListDocumentsAsync(
        Guid schoolId,
        Guid enrollmentId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            schoolId,
            enrollmentId,
            actor,
            administratorRequired: false,
            ct
        );
        if (!authority.IsParticipant)
        {
            throw new NotFoundException();
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var result = new List<DocumentDto>();
        var found = await documents.ListByEnrollmentAsync(schoolId, enrollmentId, ct);
        // The list is ordered by the name of the kind, as clients have always received it.
        foreach (var document in found.OrderBy(document => document.Kind.ToString(), StringComparer.Ordinal))
        {
            if (!CanRead(authority, document.Kind, published: true))
            {
                continue;
            }

            var dto = await DocumentDtoReader.ReadAsync(documents, document, authority.Administrator, ct);
            if (authority.Administrator || dto.Versions.Length > 0)
            {
                result.Add(dto);
            }
        }

        return result.ToArray();
    }

    public async Task<DocumentDto> GetDocumentAsync(
        Guid schoolId,
        Guid documentId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        await authorization.AuthorizeAsync(schoolId, null, actor, administratorRequired: false, ct);
        var found = await ReadDocumentAsync(schoolId, documentId, ct);
        var authority = await authorization.AuthorizeAsync(
            schoolId,
            found.EnrollmentId,
            actor,
            administratorRequired: false,
            ct
        );
        if (!authority.IsParticipant)
        {
            throw new NotFoundException();
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var document = await FindDocumentAsync(schoolId, documentId, ct);
        var dto = await DocumentDtoReader.ReadAsync(documents, document, authority.Administrator, ct);
        if (!authority.Administrator && (dto.Versions.Length == 0 || !CanRead(authority, found.Kind, published: true)))
        {
            throw new NotFoundException();
        }

        return dto;
    }

    public async Task<HistoryEntryDto[]> GetHistoryAsync(
        Guid schoolId,
        Guid documentId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var document = await GetDocumentAsync(schoolId, documentId, actor, ct);
        var authority = await authorization.AuthorizeAsync(
            schoolId,
            document.EnrollmentId,
            actor,
            administratorRequired: false,
            ct
        );
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        // A reader who is not an administrator sees the history only of the versions that were published.
        var visibleVersionIds = (await documents.ListVersionsAsync(schoolId, documentId, ct))
            .Where(version => authority.Administrator || version.IsVisibleToReaders)
            .Select(version => version.DocumentVersionId)
            .ToArray();
        var found = await events.ListByDocumentAsync(
            schoolId,
            documentId,
            visibleVersionIds,
            everyDocumentEvent: authority.Administrator,
            ct
        );
        return found.ToHistory();
    }

    public Task<CommandAnswer<DocumentDto>> ReviewVersionAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        return ChangeVersionAsync(command, CommandNames.ReviewVersion, actor, ct);
    }

    public Task<CommandAnswer<DocumentDto>> WithdrawVersionAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        return ChangeVersionAsync(command, CommandNames.WithdrawVersion, actor, ct);
    }

    public Task<CommandAnswer<DocumentDto>> SelectVersionAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        return ChangeVersionAsync(command, CommandNames.SelectVersion, actor, ct);
    }

    public Task<CommandAnswer<DocumentDto>> ClearCurrentVersionAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        return ChangeVersionAsync(command, CommandNames.ClearCurrentVersion, actor, ct);
    }

    /// <summary>
    /// The four commands on a version share everything but the change itself: authorization, the saved answer of a
    /// repetition, the comparison of both revisions and the line in the history of the document.
    /// </summary>
    private async Task<CommandAnswer<DocumentDto>> ChangeVersionAsync(
        ChangeDocumentVersionCommand command,
        string commandName,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        await authorization.AuthorizeAsync(command.SchoolId, null, actor, administratorRequired: false, ct);
        var found = await ReadDocumentAsync(command.SchoolId, command.DocumentId, ct);
        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            found.EnrollmentId,
            actor,
            administratorRequired: true,
            ct
        );
        DocumentCommandValidator.RequireText(command.Reason);
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            commandName,
            CommandFingerprint.Compute(commandName, command, actor.UserId),
            actor,
            authority
        );
        await using (var read = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: false, ct))
        {
            var earlier = await journal.FindSavedAnswerAsync<DocumentDto>(context, ct);
            if (earlier is not null)
            {
                return earlier;
            }
        }

        if (commandName == CommandNames.SelectVersion)
        {
            await RequireSelectableAsync(command, actor, ct);
        }

        if (commandName == CommandNames.WithdrawVersion)
        {
            await TellWithdrawalAsync(command, actor, ct);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<DocumentDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        var document = await FindDocumentAsync(command.SchoolId, command.DocumentId, ct);
        var version = await FindVersionAsync(command.SchoolId, command.VersionId, ct);
        if (version.DocumentId != command.DocumentId)
        {
            throw new NotFoundException();
        }

        DocumentCommandValidator.RequireRevision(document.Revision, command.ExpectedRevision);
        DocumentCommandValidator.RequireRevision(version.Revision, command.ExpectedVersionRevision);
        var previousVersionId = document.CurrentVersionId;
        var reason = command.Reason;
        switch (commandName)
        {
            case CommandNames.ReviewVersion:
                Review(document, version, command.Reason, actor);
                reason = AuditReasons.ReviewedPrefix + command.Reason;
                break;
            case CommandNames.WithdrawVersion:
                await WithdrawAsync(document, version, command.Reason, receipt, ct);
                break;
            case CommandNames.SelectVersion:
                await SelectAsync(document, version, ct);
                break;
            default:
                Clear(document, version);
                break;
        }

        await audit.RecordDocumentAsync(document, previousVersionId, created: false, receipt, reason, ct);
        receipt.DocumentId = document.DocumentId;
        var answer = await DocumentDtoReader.ReadAsync(documents, document, administrator: true, ct);
        return await journal.CompleteAsync(transaction, receipt, answer, ct);
    }

    /// <summary>
    /// Selecting a version says that it is the document in use, never a fallback to something from the past. A
    /// version published as ready is selected only when Learning Tracking confirms now that its evidence is current.
    /// </summary>
    private async Task RequireSelectableAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        DocumentVersion candidate;
        await using (var read = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: false, ct))
        {
            candidate = await FindVersionAsync(command.SchoolId, command.VersionId, ct);
        }

        if (candidate.DocumentId != command.DocumentId || !candidate.IsPublished)
        {
            throw new UnprocessableEntityException(ErrorMessages.PublishedVersionRequired);
        }

        if (candidate.State == DocumentVersionState.PublishedReady)
        {
            await ownerDecisions.RequireCurrentAsync(command.SchoolId, candidate, actor, ct);
        }
    }

    /// <summary>
    /// Learning Tracking accepted the publication of a version published as ready and lets its report be declared
    /// as reported. It is told before the version is withdrawn here: if it cannot be reached, nothing is withdrawn.
    /// </summary>
    private async Task TellWithdrawalAsync(
        ChangeDocumentVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        DocumentVersion? candidate;
        await using (var read = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: false, ct))
        {
            candidate = await documents.FindVersionAsync(command.SchoolId, command.VersionId, ct);
        }

        // Anything else is refused by the command itself, under the write lock.
        if (
            candidate is null
            || candidate.DocumentId != command.DocumentId
            || candidate.Revision != command.ExpectedVersionRevision
            || candidate.State != DocumentVersionState.PublishedReady
        )
        {
            return;
        }

        await ownerDecisions.TellWithdrawalAsync(command.SchoolId, command.OperationId, candidate, actor, ct);
    }

    private void Review(TrainingDocument document, DocumentVersion version, string reason, DocumentActor actor)
    {
        if (version.State != DocumentVersionState.Prepared)
        {
            throw new UnprocessableEntityException(ErrorMessages.PreparedVersionRequired);
        }

        documents.AddReview(
            new DocumentReview
            {
                Id = Guid.NewGuid(),
                SchoolId = document.SchoolId,
                DocumentVersionId = version.DocumentVersionId,
                ActorId = actor.UserId,
                ReviewedAt = clock.GetUtcNow(),
                Reason = reason,
            }
        );
        document.RecordChange();
    }

    private async Task WithdrawAsync(
        TrainingDocument document,
        DocumentVersion version,
        string reason,
        OperationReceipt receipt,
        CancellationToken ct
    )
    {
        if (!version.CanBecome(DocumentVersionState.Withdrawn))
        {
            throw new UnprocessableEntityException(ErrorMessages.DocumentTransitionNotAllowed);
        }

        var previousState = version.State;
        version.MoveTo(DocumentVersionState.Withdrawn);
        await audit.RecordVersionAsync(version, AuditActions.Withdrawn, previousState, receipt, reason, ct);
        document.RecordLossOf(version.DocumentVersionId);
    }

    private async Task SelectAsync(TrainingDocument document, DocumentVersion version, CancellationToken ct)
    {
        var checkpoint = await checkpoints.FindAsync(document.SchoolId, document.EnrollmentId, ct)
            ?? throw new NotFoundException();
        if (!version.IsPublished || version.DependencyRevision < checkpoint.DependencyRevision)
        {
            throw new UnprocessableEntityException(ErrorMessages.CurrentPublicationRequired);
        }

        document.SelectVersion(version.DocumentVersionId);
    }

    private static void Clear(TrainingDocument document, DocumentVersion version)
    {
        if (document.CurrentVersionId != version.DocumentVersionId)
        {
            throw new ConflictException(ErrorMessages.CurrentVersionMismatch);
        }

        document.ClearCurrentVersion();
    }

    private static bool CanRead(DocumentAuthority authority, DocumentKind kind, bool published)
    {
        return DocumentRules.CanRead(
            authority.Administrator,
            authority.Self,
            authority.AssignedTeacher,
            kind,
            published
        );
    }

    /// <summary>Reads a document in a transaction of its own, before the actor is authorized for its enrollment.</summary>
    private async Task<TrainingDocument> ReadDocumentAsync(Guid schoolId, Guid documentId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        return await FindDocumentAsync(schoolId, documentId, ct);
    }

    private async Task<TrainingDocument> FindDocumentAsync(Guid schoolId, Guid documentId, CancellationToken ct)
    {
        return await documents.FindAsync(schoolId, documentId, ct) ?? throw new NotFoundException();
    }

    private async Task<DocumentVersion> FindVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct)
    {
        return await documents.FindVersionAsync(schoolId, versionId, ct) ?? throw new NotFoundException();
    }
}
