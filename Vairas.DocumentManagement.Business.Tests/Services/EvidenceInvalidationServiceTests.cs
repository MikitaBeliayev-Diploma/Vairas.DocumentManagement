namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>
/// When the evidence of an enrollment moves on, every version rendered from an earlier revision becomes stale.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class EvidenceInvalidationServiceTests : BusinessTestBase
{
    [Test]
    public async Task The_first_look_at_an_enrollment_only_remembers_its_revision()
    {
        EvidenceRevision = 4;

        await Invalidation.ReconcileAsync(School, Enrollment, default);

        var receipt = Receipts.Single();
        Assert.Multiple(() =>
        {
            Assert.That(Checkpoints.Single().DependencyRevision, Is.EqualTo(4));
            Assert.That(Checkpoints.Single().EnrollmentId, Is.EqualTo(Enrollment));
            Assert.That(Checkpoints.Single().LastChangeId, Is.EqualTo(receipt.CommandId));
            Assert.That(Checkpoints.Single().ObservedAt, Is.EqualTo(Start));
            Assert.That(receipt.Operation, Is.EqualTo(CommandNames.ReconcileEvidence));
            Assert.That(receipt.ActorId, Is.EqualTo(Guid.Empty));
            Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Succeeded));
            Assert.That(receipt.OutcomeCode, Is.EqualTo(OutcomeCodes.Reconciled));
            Assert.That(Events, Is.Empty);
            Assert.That(Transactions, Is.EqualTo(new[] { (School, true) }));
        });
        VerifyCommitted(Times.Once());
    }

    [TestCase(3)]
    [TestCase(4)]
    public async Task An_enrollment_whose_revision_was_already_seen_is_left_alone(long seen)
    {
        GivenCheckpoint(seen);
        EvidenceRevision = 3;

        await Invalidation.ReconcileAsync(School, Enrollment, default);

        Assert.That(Checkpoints.Single().DependencyRevision, Is.EqualTo(seen));
        Assert.That(Receipts, Is.Empty);
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task Versions_rendered_from_an_earlier_revision_become_stale_and_the_current_one_is_cleared()
    {
        var journal = GivenDocument(DocumentKind.PracticalJournal);
        var current = GivenVersion(journal, DocumentVersionState.PublishedReview, dependencyRevision: 2);
        var withdrawn = GivenVersion(journal, DocumentVersionState.Withdrawn, dependencyRevision: 2);
        var fresh = GivenVersion(journal, dependencyRevision: 3);
        journal.SelectVersion(current.DocumentVersionId);
        var report = GivenDocument(DocumentKind.CompletionReport);
        var prepared = GivenVersion(report, dependencyRevision: 1);
        var untouched = GivenDocument(DocumentKind.TrainingContract);
        GivenVersion(untouched, dependencyRevision: 3);
        GivenCheckpoint(2);
        EvidenceRevision = 3;

        await Invalidation.ReconcileAsync(School, Enrollment, default);

        Assert.Multiple(() =>
        {
            Assert.That(current.State, Is.EqualTo(DocumentVersionState.Stale));
            Assert.That(withdrawn.State, Is.EqualTo(DocumentVersionState.Withdrawn));
            Assert.That(fresh.State, Is.EqualTo(DocumentVersionState.Prepared));
            Assert.That(prepared.State, Is.EqualTo(DocumentVersionState.Stale));
            Assert.That(journal.CurrentVersionId, Is.Null);
            Assert.That(journal.Revision, Is.EqualTo(3));
            Assert.That(report.Revision, Is.EqualTo(2));
            Assert.That(untouched.Revision, Is.EqualTo(1));
            Assert.That(Checkpoints.Single().DependencyRevision, Is.EqualTo(3));
            Assert.That(Checkpoints.Single().LastChangeId, Is.EqualTo(Receipts.Single().CommandId));
            Assert.That(Events, Has.Count.EqualTo(4));
            Assert.That(
                Events.Where(line => line.DocumentId == journal.DocumentId).Single().Action,
                Is.EqualTo(AuditActions.CurrentVersionCleared)
            );
            Assert.That(
                Events.Where(line => line.DocumentId == report.DocumentId).Single().Action,
                Is.EqualTo(AuditActions.DocumentChanged)
            );
            Assert.That(
                Events.Where(line => line.DocumentVersionId is not null).Select(line => line.Action),
                Is.All.EqualTo(AuditActions.EvidenceInvalidated)
            );
            Assert.That(Events.Select(line => line.Reason), Is.All.EqualTo(AuditReasons.EvidenceAdvanced));
            Assert.That(Events.Select(line => line.ActorId), Is.All.EqualTo(Guid.Empty));
        });
    }

    [Test]
    public async Task A_message_makes_the_service_ask_the_owner_and_is_remembered_as_handled()
    {
        EvidenceRevision = 6;
        var message = Message();

        await Invalidation.ConsumeAsync(message, default);

        var receipt = Receipts.Single();
        Assert.Multiple(() =>
        {
            Assert.That(Checkpoints.Single().DependencyRevision, Is.EqualTo(6));
            Assert.That(Checkpoints.Single().LastChangeId, Is.EqualTo(message.EventId));
            Assert.That(Inbox.Single().Id, Is.EqualTo(message.EventId));
            Assert.That(Inbox.Single().SchoolId, Is.EqualTo(School));
            Assert.That(Inbox.Single().ProcessedAt, Is.EqualTo(Start));
            Assert.That(
                Inbox.Single().Fingerprint,
                Is.EqualTo(DocumentRules.Digest(StoredJson.Serialize(message with { CorrelationId = "" })))
            );
            Assert.That(receipt.Operation, Is.EqualTo(CommandNames.ReconcileEvent));
            Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Succeeded));
            Assert.That(receipt.OutcomeCode, Is.EqualTo(OutcomeCodes.Reconciled));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false), (School, true) }));
        });
    }

    [Test]
    public async Task A_message_that_is_delivered_again_is_not_handled_twice()
    {
        var message = Message();
        await Invalidation.ConsumeAsync(message, default);

        await Invalidation.ConsumeAsync(message with { CorrelationId = "second-delivery" }, default);

        Assert.That(Receipts, Has.Count.EqualTo(1));
        Assert.That(Inbox, Has.Count.EqualTo(1));
        Learning.Verify(x => x.GetRevisionAsync(School, Enrollment, It.IsAny<CancellationToken>()), Times.Once());
        AssertThrows<ConflictException>(
            () => Invalidation.ConsumeAsync(message with { AggregateVersion = 9 }, default),
            ErrorMessages.EventIdReused
        );
    }

    [Test]
    public async Task A_message_about_evidence_that_moved_makes_the_earlier_versions_stale()
    {
        var document = GivenDocument();
        var version = GivenVersion(document, DocumentVersionState.PublishedReady, dependencyRevision: 3);
        document.SelectVersion(version.DocumentVersionId);
        GivenCheckpoint(3);
        EvidenceRevision = 4;

        await Invalidation.ConsumeAsync(
            Message(SourceEvents.SchoolProducer, SourceEvents.StudentEnrollmentEnded),
            default
        );

        Assert.That(version.State, Is.EqualTo(DocumentVersionState.Stale));
        Assert.That(document.CurrentVersionId, Is.Null);
        Assert.That(Events.Select(line => line.CommandId), Is.All.EqualTo(Receipts.Single().CommandId));
    }

    [TestCase("version")]
    [TestCase("aggregate version")]
    [TestCase("time")]
    [TestCase("type")]
    [TestCase("producer")]
    public void A_message_that_is_not_a_supported_event_is_refused(string defect)
    {
        var message = defect switch
        {
            "version" => Message() with { EventVersion = 2 },
            "aggregate version" => Message() with { AggregateVersion = 0 },
            "time" => Message() with { OccurredAt = default },
            "type" => Message() with { EventType = "LessonBooked" },
            _ => Message() with { Producer = "scheduling" },
        };

        AssertThrows<BadRequestException>(
            () => Invalidation.ConsumeAsync(message, default),
            ErrorMessages.EventNotValid
        );
        Assert.That(Transactions, Is.Empty);
    }

    [Test]
    public void A_message_without_its_ids_is_refused()
    {
        Assert.ThrowsAsync<BadRequestException>(() =>
            Invalidation.ConsumeAsync(Message() with { EventId = Guid.Empty }, default)
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            Invalidation.ConsumeAsync(Message() with { SchoolId = Guid.Empty }, default)
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            Invalidation.ConsumeAsync(Message() with { EnrollmentId = Guid.Empty }, default)
        );
    }

    private SourceEvent Message(
        string producer = SourceEvents.LearningProducer,
        string eventType = SourceEvents.TrainingEvidenceInvalidated
    )
    {
        return new(
            Guid.NewGuid(),
            producer,
            eventType,
            SourceEvents.SupportedVersion,
            School,
            Enrollment,
            Enrollment,
            4,
            """{"reason":"REVISED"}""",
            "first-delivery",
            Start.AddSeconds(-3)
        );
    }
}
