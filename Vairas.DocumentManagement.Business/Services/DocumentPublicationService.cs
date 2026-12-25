namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// Publishing of reviewed versions. For review a version is published at once. As ready it is published only when
/// Learning Tracking accepts it: the command leaves the version waiting, and a worker asks for the decision and
/// ends the publication either way.
/// </summary>
public sealed class DocumentPublicationService(
    IUnitOfWork unitOfWork,
    ITrainingDocumentRepository documents,
    IPublicationDecisionRepository publications,
    IOperationReceiptRepository receipts,
    IEvidenceCheckpointRepository checkpoints,
    IDocumentAuthorizationService authorization,
    IDocumentCommandJournal journal,
    IDocumentAuditService audit,
    IOwnerDecisionService ownerDecisions,
    ILearningEvidenceClient learning,
    TimeProvider clock
) : IDocumentPublicationService
{
    public async Task<CommandAnswer<DocumentDto>> PublishVersionAsync(
        PublishVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        await authorization.AuthorizeAsync(command.SchoolId, null, actor, administratorRequired: false, ct);
        TrainingDocument found;
        await using (var read = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: false, ct))
        {
            found = await FindDocumentAsync(command.SchoolId, command.DocumentId, ct);
        }

        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            found.EnrollmentId,
            actor,
            administratorRequired: true,
            ct
        );
        DocumentCommandValidator.RequireText(command.Reason);
        if (command.Mode is not (PublicationModes.Ready or PublicationModes.Review))
        {
            throw new BadRequestException();
        }

        var asReady = command.Mode == PublicationModes.Ready;
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.Publish,
            CommandFingerprint.Compute(command, actor.UserId),
            actor,
            authority
        );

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
        if (
            version.State != DocumentVersionState.Prepared
            || !await documents.IsReviewedAsync(command.SchoolId, version.DocumentVersionId, ct)
        )
        {
            throw new UnprocessableEntityException(ErrorMessages.ReviewedPreparedVersionRequired);
        }

        var checkpoint = await FindCheckpointAsync(command.SchoolId, document.EnrollmentId, ct);
        if (checkpoint.DependencyRevision > version.DependencyRevision)
        {
            throw new ConflictException(ErrorMessages.EvidenceStale);
        }

        var previousVersionId = document.CurrentVersionId;
        var previousState = version.State;
        if (asReady)
        {
            await RequestDecisionAsync(command, document, version, actor, receipt, ct);
        }
        else
        {
            version.MoveTo(DocumentVersionState.PublishedReview);
        }

        await audit.RecordVersionAsync(
            version,
            asReady ? AuditActions.PublicationRequested : AuditActions.PublishedReview,
            previousState,
            receipt,
            command.Reason,
            ct
        );
        // Recording saved the change of the version. The document is changed only now, so that its selection and
        // its revision are saved together; both changes and their lines of history commit in this transaction.
        if (asReady)
        {
            document.RecordChange();
        }
        else
        {
            document.SelectVersion(version.DocumentVersionId);
        }

        await audit.RecordDocumentAsync(document, previousVersionId, created: false, receipt, command.Reason, ct);
        receipt.DocumentId = document.DocumentId;
        var answer = await DocumentDtoReader.ReadAsync(documents, document, administrator: true, ct);
        return asReady
            ? await journal.AcceptAsync(transaction, receipt, answer, ct)
            : await journal.CompleteAsync(transaction, receipt, answer, ct);
    }

    public async Task ProcessPublicationAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        PublicationDecision waiting;
        DocumentVersion candidate;
        await using (var read = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            waiting = await FindPublicationAsync(schoolId, operationId, ct);
            if (!waiting.IsPending)
            {
                return;
            }

            candidate = await FindVersionAsync(schoolId, waiting.DocumentVersionId, ct);
        }

        if (candidate.IsRetired)
        {
            await AbandonAsync(schoolId, operationId, candidate.DocumentVersionId, ct);
            return;
        }

        // The publication runs on behalf of the administrator who asked for it, if that session is still active.
        var actor = await authorization.ReadmitAsync(
            waiting.IdentityId,
            waiting.SessionId,
            waiting.ActorId,
            operationId.ToString("D"),
            ct
        );
        await authorization.AuthorizeAsync(schoolId, candidate.EnrollmentId, actor, administratorRequired: true, ct);
        // A decision that was already made under this operation ID is reused: an earlier attempt may have asked.
        var decision = await learning.FindDecisionAsync(schoolId, operationId, actor.UserId, ct)
            ?? await learning.DecideAsync(
                operationId,
                await ownerDecisions.BuildRequestAsync(
                    schoolId,
                    candidate,
                    actor,
                    LearningDecisions.PublicationPurpose,
                    ct
                ),
                ct
            );
        var currentRevision = await learning.GetRevisionAsync(schoolId, candidate.EnrollmentId, ct);
        actor = await authorization.ReadmitAsync(actor, ct);
        var authority = await authorization.AuthorizeAsync(
            schoolId,
            candidate.EnrollmentId,
            actor,
            administratorRequired: true,
            ct
        );

        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: true, ct);
        authorization.RequireAdmission(actor);
        authorization.RequireUnexpired(authority);
        var publication = await FindPublicationAsync(schoolId, operationId, ct);
        if (!publication.IsPending)
        {
            return;
        }

        var version = await FindVersionAsync(schoolId, publication.DocumentVersionId, ct);
        var document = await FindDocumentAsync(schoolId, version.DocumentId, ct);
        var receipt = await FindReceiptAsync(schoolId, operationId, ct);
        var checkpoint = await FindCheckpointAsync(schoolId, version.EnrollmentId, ct);
        var previousVersionId = document.CurrentVersionId;
        // The version is published only when the decision is an acceptance of exactly this request, the evidence
        // has not moved since, and nobody has changed the document or the version while the decision was awaited.
        var eligible =
            decision.Accepts(version)
            && decision.OperationId == operationId
            && currentRevision == version.DependencyRevision
            && checkpoint.DependencyRevision <= version.DependencyRevision
            && document.Revision == publication.ExpectedRevision
            && version.Revision == publication.ExpectedVersionRevision
            && version.State == DocumentVersionState.Indeterminate;
        if (version.State == DocumentVersionState.Indeterminate)
        {
            var previousState = version.State;
            version.MoveTo(eligible ? DocumentVersionState.PublishedReady : DocumentVersionState.Stale);
            await audit.RecordVersionAsync(
                version,
                eligible ? AuditActions.PublishedReady : AuditActions.PublicationRejected,
                previousState,
                receipt,
                publication.Reason,
                ct
            );
            if (eligible)
            {
                document.SelectVersion(version.DocumentVersionId);
            }
            else
            {
                document.RecordLossOf(version.DocumentVersionId);
            }

            await audit.RecordDocumentAsync(
                document,
                previousVersionId,
                created: false,
                receipt,
                publication.Reason,
                ct
            );
        }

        var status =
            eligible ? PublicationStatus.Accepted
            : decision.Status == LearningDecisions.Rejected ? PublicationStatus.Rejected
            : PublicationStatus.Stale;
        publication.Close(status, decision.DecidedAt);
        var now = clock.GetUtcNow();
        if (eligible)
        {
            receipt.Succeed(OutcomeCodes.PublishedReady, now);
        }
        else
        {
            receipt.Reject(OutcomeCodes.PublicationRejected, now);
        }

        await transaction.CommitAsync(ct);
    }

    /// <summary>
    /// Leaves the version waiting for the decision of Learning Tracking and stores what the decision is asked for:
    /// the files, and the revisions the document and the version will have once this command is recorded.
    /// </summary>
    private async Task RequestDecisionAsync(
        PublishVersionCommand command,
        TrainingDocument document,
        DocumentVersion version,
        DocumentActor actor,
        OperationReceipt receipt,
        CancellationToken ct
    )
    {
        if (version.EvidenceStatus != EvidenceStatus.Ready)
        {
            throw new UnprocessableEntityException(ErrorMessages.ReadyEvidenceRequired);
        }

        var artifactDigest = await ownerDecisions.ComputeArtifactDigestAsync(version, ct);
        version.MoveTo(DocumentVersionState.Indeterminate);
        publications.Add(
            new PublicationDecision
            {
                Id = command.OperationId,
                SchoolId = command.SchoolId,
                DocumentVersionId = version.DocumentVersionId,
                ActorId = actor.UserId,
                IdentityId = actor.IdentityId,
                SessionId = actor.SessionId,
                ExpectedRevision = document.Revision + 1,
                ExpectedVersionRevision = version.Revision,
                ArtifactDigest = artifactDigest,
                Reason = command.Reason,
                CreatedAt = clock.GetUtcNow(),
            }
        );
        receipt.AwaitDecision();
    }

    /// <summary>The version was withdrawn or became stale while it waited: there is nothing left to decide.</summary>
    private async Task AbandonAsync(Guid schoolId, Guid operationId, Guid versionId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: true, ct);
        var candidate = await FindVersionAsync(schoolId, versionId, ct);
        var publication = await FindPublicationAsync(schoolId, operationId, ct);
        if (!publication.IsPending || !candidate.IsRetired)
        {
            return;
        }

        publication.Abandon();
        var receipt = await FindReceiptAsync(schoolId, operationId, ct);
        receipt.Reject(OutcomeCodes.CandidateNoLongerPublishable, clock.GetUtcNow());
        await transaction.CommitAsync(ct);
    }

    private async Task<TrainingDocument> FindDocumentAsync(Guid schoolId, Guid documentId, CancellationToken ct)
    {
        return await documents.FindAsync(schoolId, documentId, ct) ?? throw new NotFoundException();
    }

    private async Task<DocumentVersion> FindVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct)
    {
        return await documents.FindVersionAsync(schoolId, versionId, ct) ?? throw new NotFoundException();
    }

    private async Task<PublicationDecision> FindPublicationAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        return await publications.FindAsync(schoolId, operationId, ct) ?? throw new NotFoundException();
    }

    private async Task<OperationReceipt> FindReceiptAsync(Guid schoolId, Guid operationId, CancellationToken ct)
    {
        return await receipts.FindAsync(schoolId, operationId, ct) ?? throw new NotFoundException();
    }

    private async Task<EvidenceCheckpoint> FindCheckpointAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct)
    {
        return await checkpoints.FindAsync(schoolId, enrollmentId, ct) ?? throw new NotFoundException();
    }
}
