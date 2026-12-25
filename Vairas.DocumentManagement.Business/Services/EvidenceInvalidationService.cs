namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// Keeps the documents in step with the training evidence. For every enrollment the service remembers the newest
/// revision of the evidence it has seen; when a newer one appears, every version rendered from older evidence
/// becomes stale and stops being the version in use.
/// </summary>
public sealed class EvidenceInvalidationService(
    IUnitOfWork unitOfWork,
    IEvidenceCheckpointRepository checkpoints,
    ITrainingDocumentRepository documents,
    IInboxMessageRepository inbox,
    IDocumentCommandJournal journal,
    IDocumentAuditService audit,
    ILearningEvidenceClient learning,
    TimeProvider clock
) : IEvidenceInvalidationService
{
    public async Task ReconcileAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct)
    {
        var revision = await learning.GetRevisionAsync(schoolId, enrollmentId, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: true, ct);
        var checkpoint = await checkpoints.FindAsync(schoolId, enrollmentId, ct);
        if (checkpoint is not null && checkpoint.DependencyRevision >= revision)
        {
            return;
        }

        var receipt = await journal.OpenSystemReceiptAsync(schoolId, CommandNames.ReconcileEvidence, ct);
        await InvalidateAsync(schoolId, enrollmentId, revision, receipt.CommandId, receipt, ct);
        receipt.Succeed(OutcomeCodes.Reconciled, clock.GetUtcNow());
        await transaction.CommitAsync(ct);
    }

    public async Task ConsumeAsync(SourceEvent message, CancellationToken ct)
    {
        DocumentCommandValidator.RequireId(message.EventId);
        DocumentCommandValidator.RequireId(message.SchoolId);
        DocumentCommandValidator.RequireId(message.EnrollmentId);
        if (
            message.EventVersion != SourceEvents.SupportedVersion
            || message.AggregateVersion < 1
            || message.OccurredAt == default
            || !SourceEvents.IsSupported(message.Producer, message.EventType)
        )
        {
            throw new BadRequestException(ErrorMessages.EventNotValid);
        }

        // The correlation ID differs between deliveries of the same message, so it is left out of the fingerprint.
        var fingerprint = DocumentRules.Digest(StoredJson.Serialize(message with { CorrelationId = "" }));
        await using (var read = await unitOfWork.BeginTransactionAsync(message.SchoolId, write: false, ct))
        {
            if (await IsHandledAsync(message, fingerprint, ct))
            {
                return;
            }
        }

        // The message is only a hint: what the evidence is now is asked from its owner.
        var revision = await learning.GetRevisionAsync(message.SchoolId, message.EnrollmentId, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(message.SchoolId, write: true, ct);
        if (await IsHandledAsync(message, fingerprint, ct))
        {
            return;
        }

        var receipt = await journal.OpenSystemReceiptAsync(message.SchoolId, CommandNames.ReconcileEvent, ct);
        await InvalidateAsync(message.SchoolId, message.EnrollmentId, revision, message.EventId, receipt, ct);
        var now = clock.GetUtcNow();
        inbox.Add(
            new InboxMessage
            {
                Id = message.EventId,
                SchoolId = message.SchoolId,
                Fingerprint = fingerprint,
                ProcessedAt = now,
            }
        );
        receipt.Succeed(OutcomeCodes.Reconciled, now);
        await transaction.CommitAsync(ct);
    }

    public async Task InvalidateAsync(
        Guid schoolId,
        Guid enrollmentId,
        long revision,
        Guid changeId,
        OperationReceipt receipt,
        CancellationToken ct
    )
    {
        var checkpoint = await checkpoints.FindAsync(schoolId, enrollmentId, ct);
        if (checkpoint is null)
        {
            // Nothing was rendered for the enrollment before, so there is nothing to make stale.
            checkpoints.Add(
                new EvidenceCheckpoint
                {
                    EnrollmentId = enrollmentId,
                    SchoolId = schoolId,
                    DependencyRevision = revision,
                    LastChangeId = changeId,
                    ObservedAt = clock.GetUtcNow(),
                }
            );
            return;
        }

        if (checkpoint.DependencyRevision >= revision)
        {
            return;
        }

        checkpoint.Advance(revision, changeId, clock.GetUtcNow());
        var affected = await documents.ListByEnrollmentAsync(schoolId, enrollmentId, ct);
        foreach (var document in affected.OrderBy(document => document.DocumentId))
        {
            await InvalidateVersionsAsync(document, revision, receipt, ct);
        }
    }

    private async Task InvalidateVersionsAsync(
        TrainingDocument document,
        long revision,
        OperationReceipt receipt,
        CancellationToken ct
    )
    {
        var changed = false;
        var currentVersionLost = false;
        var previousVersionId = document.CurrentVersionId;
        var older = await documents.ListVersionsBeforeRevisionAsync(
            document.SchoolId,
            document.DocumentId,
            revision,
            ct
        );
        foreach (var version in older.OrderBy(version => version.DocumentVersionId))
        {
            if (version.IsRetired)
            {
                continue;
            }

            var previousState = version.State;
            version.MoveTo(DocumentVersionState.Stale);
            changed = true;
            await audit.RecordVersionAsync(
                version,
                AuditActions.EvidenceInvalidated,
                previousState,
                receipt,
                AuditReasons.EvidenceAdvanced,
                ct
            );
            // Recording saves what was changed so far. The document must be saved with its selection and its
            // revision changed together (the database checks it), so it is changed only after the loop.
            currentVersionLost |= document.CurrentVersionId == version.DocumentVersionId;
        }

        if (!changed)
        {
            return;
        }

        if (currentVersionLost)
        {
            document.ClearCurrentVersion();
        }
        else
        {
            document.RecordChange();
        }

        await audit.RecordDocumentAsync(
            document,
            previousVersionId,
            created: false,
            receipt,
            AuditReasons.EvidenceAdvanced,
            ct
        );
    }

    /// <summary>
    /// Whether the message was handled before. Throws <see cref="ConflictException"/> when the same event ID came
    /// with another content.
    /// </summary>
    private async Task<bool> IsHandledAsync(SourceEvent message, string fingerprint, CancellationToken ct)
    {
        var earlier = await inbox.FindAsync(message.SchoolId, message.EventId, ct);
        if (earlier is null)
        {
            return false;
        }

        if (earlier.Fingerprint != fingerprint)
        {
            throw new ConflictException(ErrorMessages.EventIdReused);
        }

        return true;
    }
}
