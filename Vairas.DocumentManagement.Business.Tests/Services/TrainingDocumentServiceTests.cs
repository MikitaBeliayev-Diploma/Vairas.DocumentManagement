namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>Documents of an enrollment and their versions: reading, reviewing, withdrawing, selecting, clearing.</summary>
[TestFixture, Category("Unit")]
public sealed class TrainingDocumentServiceTests : BusinessTestBase
{
    [Test]
    public async Task An_administrator_sees_every_document_by_the_name_of_its_kind_with_every_version()
    {
        var journal = GivenDocument(DocumentKind.PracticalJournal);
        var report = GivenDocument(DocumentKind.CompletionReport);
        var prepared = GivenVersion(journal);
        var published = GivenVersion(journal, DocumentVersionState.PublishedReview, reviewed: true);

        var list = await DocumentService.ListDocumentsAsync(School, Enrollment, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(
                list.Select(document => document.DocumentId),
                Is.EqualTo(new[] { report.DocumentId, journal.DocumentId })
            );
            Assert.That(list[0].Versions, Is.Empty);
            Assert.That(
                list[1].Versions.Select(version => version.DocumentVersionId),
                Is.EqualTo(new[] { prepared.DocumentVersionId, published.DocumentVersionId })
            );
            Assert.That(list[1].Versions.Select(version => version.Reviewed), Is.EqualTo(new[] { false, true }));
        });
    }

    [Test]
    public async Task A_student_or_a_teacher_gets_no_journal_or_report_and_a_stranger_is_told_nothing_exists()
    {
        var document = GivenDocument();
        GivenVersion(document, DocumentVersionState.PublishedReview);

        GivenStudentReader();
        Assert.That(await DocumentService.ListDocumentsAsync(School, Enrollment, Actor, default), Is.Empty);
        Assert.ThrowsAsync<NotFoundException>(() =>
            DocumentService.GetDocumentAsync(School, document.DocumentId, Actor, default)
        );

        GivenTeacherReader();
        Assert.That(await DocumentService.ListDocumentsAsync(School, Enrollment, Actor, default), Is.Empty);

        GivenAuthority(reply => reply with { Administrator = false });
        Assert.ThrowsAsync<NotFoundException>(() =>
            DocumentService.ListDocumentsAsync(School, Enrollment, Actor, default)
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            DocumentService.GetDocumentAsync(School, document.DocumentId, Actor, default)
        );
    }

    [Test]
    public async Task A_document_is_read_by_its_id_with_the_authority_of_its_own_enrollment()
    {
        var document = GivenDocument();
        var version = GivenVersion(document);

        var dto = await DocumentService.GetDocumentAsync(School, document.DocumentId, Actor, default);

        Assert.That(dto.DocumentId, Is.EqualTo(document.DocumentId));
        Assert.That(dto.Kind, Is.EqualTo(DocumentKind.PracticalJournal));
        Assert.That(dto.Versions.Single().DocumentVersionId, Is.EqualTo(version.DocumentVersionId));
        Schools.Verify(
            x => x.GetAuthorityAsync(School, Enrollment, It.IsAny<DocumentActor>(), It.IsAny<CancellationToken>()),
            Times.Once()
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            DocumentService.GetDocumentAsync(School, Guid.NewGuid(), Actor, default)
        );
    }

    [Test]
    public async Task An_administrator_reads_the_whole_history_of_a_document()
    {
        var document = GivenDocument();
        var version = GivenVersion(document);
        await DocumentService.ReviewVersionAsync(Change(document, version), Actor, default);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await DocumentService.WithdrawVersionAsync(Change(document, version), Actor, default);

        var history = await DocumentService.GetHistoryAsync(School, document.DocumentId, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(history.Select(entry => entry.Action), Has.Member(AuditActions.Withdrawn));
            Assert.That(history, Has.Length.EqualTo(3));
            Assert.That(history[0].Action, Is.EqualTo(AuditActions.DocumentChanged));
            Assert.That(history[0].Reason, Is.EqualTo(AuditReasons.ReviewedPrefix + Reason));
            Assert.That(HistoryQueries.Single().EveryDocumentEvent, Is.True);
            Assert.That(HistoryQueries.Single().VersionIds, Is.EqualTo(new[] { version.DocumentVersionId }));
        });
    }

    [Test]
    public async Task A_review_is_recorded_for_a_prepared_version_only()
    {
        var document = GivenDocument();
        var version = GivenVersion(document);
        var published = GivenVersion(document, DocumentVersionState.PublishedReview);
        var command = Change(document, version);

        var answer = await DocumentService.ReviewVersionAsync(command, Actor, default);

        var review = Reviews.Single();
        Assert.Multiple(() =>
        {
            Assert.That(review.DocumentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(review.ActorId, Is.EqualTo(Admin));
            Assert.That(review.ReviewedAt, Is.EqualTo(Start));
            Assert.That(review.Reason, Is.EqualTo(Reason));
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Prepared));
            Assert.That(version.Revision, Is.EqualTo(1));
            Assert.That(document.Revision, Is.EqualTo(2));
            Assert.That(answer.Value.Versions[0].Reviewed, Is.True);
            Assert.That(answer.Value.Revision, Is.EqualTo(2));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.DocumentChanged));
            Assert.That(Events.Single().Reason, Is.EqualTo("Reviewed: " + Reason));
            Assert.That(Receipts.Single().Operation, Is.EqualTo(CommandNames.ReviewVersion));
            Assert.That(Receipts.Single().DocumentId, Is.EqualTo(document.DocumentId));
            // The saved answer is looked up without a writing transaction, then the change is made in one.
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false), (School, false), (School, true) }));
        });
        AssertThrows<UnprocessableEntityException>(
            () => DocumentService.ReviewVersionAsync(Change(document, published), Actor, default),
            ErrorMessages.PreparedVersionRequired
        );
    }

    [Test]
    public async Task Withdrawing_a_version_published_as_ready_tells_Learning_Tracking_first()
    {
        var document = GivenDocument();
        var version = GivenVersion(document, DocumentVersionState.PublishedReady);
        var command = Change(document, version);

        await DocumentService.WithdrawVersionAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Withdrawn));
            Assert.That(DecisionRequests, Has.Count.EqualTo(1));
            Assert.That(DecisionRequests[0].OperationId, Is.EqualTo(command.OperationId));
            Assert.That(DecisionRequests[0].Request.Purpose, Is.EqualTo(LearningDecisions.WithdrawalPurpose));
            Assert.That(DecisionRequests[0].Request.DocumentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(DecisionRequests[0].Request.SnapshotId, Is.EqualTo(version.EvidenceSnapshotId));
        });
    }

    [Test]
    public void A_version_published_as_ready_is_not_withdrawn_while_Learning_Tracking_cannot_be_told()
    {
        var document = GivenDocument();
        var version = GivenVersion(document, DocumentVersionState.PublishedReady);
        DecisionReply = (_, _) => throw new ServiceUnavailableException();

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            DocumentService.WithdrawVersionAsync(Change(document, version), Actor, default)
        );

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.PublishedReady));
            Assert.That(Events, Is.Empty);
        });
    }

    [TestCase(DocumentVersionState.Prepared)]
    [TestCase(DocumentVersionState.PublishedReview)]
    [TestCase(DocumentVersionState.Stale)]
    public async Task Learning_Tracking_is_told_only_about_versions_it_accepted_for_publication(
        DocumentVersionState state
    )
    {
        var document = GivenDocument();
        var version = GivenVersion(document, state);

        await DocumentService.WithdrawVersionAsync(Change(document, version), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Withdrawn));
            Assert.That(DecisionRequests, Is.Empty);
        });
    }

    [Test]
    public async Task Withdrawing_the_current_version_leaves_the_document_without_one()
    {
        var document = GivenDocument();
        var version = GivenVersion(document, DocumentVersionState.PublishedReview);
        document.SelectVersion(version.DocumentVersionId);

        var answer = await DocumentService.WithdrawVersionAsync(Change(document, version), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Withdrawn));
            Assert.That(version.Revision, Is.EqualTo(2));
            Assert.That(document.CurrentVersionId, Is.Null);
            Assert.That(document.Revision, Is.EqualTo(3));
            Assert.That(answer.Value.CurrentVersionId, Is.Null);
            Assert.That(answer.Value.Versions.Single().State, Is.EqualTo(DocumentVersionState.Withdrawn));
            Assert.That(
                Events.Select(line => line.Action),
                Is.EqualTo(new[] { AuditActions.Withdrawn, AuditActions.CurrentVersionCleared })
            );
            Assert.That(Events[0].FromState, Is.EqualTo("PublishedReview"));
            Assert.That(Events[0].ToState, Is.EqualTo("Withdrawn"));
            Assert.That(Events[0].Reason, Is.EqualTo(Reason));
            Assert.That(Events[1].FromState, Is.EqualTo(version.DocumentVersionId.ToString("D")));
            Assert.That(Events[1].ToState, Is.EqualTo("Unselected"));
        });
    }

    [Test]
    public async Task Withdrawing_another_version_keeps_the_selection_and_a_withdrawn_one_stays_withdrawn()
    {
        var document = GivenDocument();
        var current = GivenVersion(document, DocumentVersionState.PublishedReview);
        var prepared = GivenVersion(document);
        document.SelectVersion(current.DocumentVersionId);

        await DocumentService.WithdrawVersionAsync(Change(document, prepared), Actor, default);

        Assert.That(document.CurrentVersionId, Is.EqualTo(current.DocumentVersionId));
        Assert.That(Events.Last().Action, Is.EqualTo(AuditActions.DocumentChanged));
        AssertThrows<UnprocessableEntityException>(
            () => DocumentService.WithdrawVersionAsync(Change(document, prepared), Actor, default),
            ErrorMessages.DocumentTransitionNotAllowed
        );
    }

    [Test]
    public async Task A_version_published_for_review_is_selected_without_asking_about_its_evidence()
    {
        var document = GivenDocument();
        var version = GivenVersion(document, DocumentVersionState.PublishedReview);
        GivenCheckpoint(3);

        var answer = await DocumentService.SelectVersionAsync(Change(document, version), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(document.CurrentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(document.Revision, Is.EqualTo(2));
            Assert.That(answer.Value.CurrentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.CurrentVersionSelected));
            Assert.That(Events.Single().FromState, Is.EqualTo("Unselected"));
            Assert.That(Events.Single().ToState, Is.EqualTo(version.DocumentVersionId.ToString("D")));
            Assert.That(DecisionRequests, Is.Empty);
        });
    }

    [Test]
    public async Task A_version_published_as_ready_is_selected_only_while_its_evidence_is_current()
    {
        var document = GivenDocument();
        var version = GivenVersion(document, DocumentVersionState.PublishedReady);
        GivenCheckpoint(3);

        await DocumentService.SelectVersionAsync(Change(document, version), Actor, default);

        Assert.That(document.CurrentVersionId, Is.EqualTo(version.DocumentVersionId));
        Assert.That(DecisionRequests.Single().Request.Purpose, Is.EqualTo(LearningDecisions.CurrentUsePurpose));
        Assert.That(DecisionRequests.Single().Request.DocumentVersionId, Is.EqualTo(version.DocumentVersionId));

        document.ClearCurrentVersion();
        DecisionReply = (operationId, request) =>
            new(operationId, LearningDecisions.Rejected, request.ExpectedDependencyRevision, Clock.GetUtcNow(), "");
        AssertThrows<ConflictException>(
            () => DocumentService.SelectVersionAsync(Change(document, version), Actor, default),
            ErrorMessages.EvidenceNotCurrent
        );
        Assert.That(document.CurrentVersionId, Is.Null);
    }

    [Test]
    public void Only_a_published_version_that_is_not_behind_the_evidence_can_be_selected()
    {
        var document = GivenDocument();
        var prepared = GivenVersion(document);
        var behind = GivenVersion(document, DocumentVersionState.PublishedReview, dependencyRevision: 2);
        var foreign = GivenVersion(GivenDocument(DocumentKind.CompletionReport), DocumentVersionState.PublishedReview);
        GivenCheckpoint(3);

        AssertThrows<UnprocessableEntityException>(
            () => DocumentService.SelectVersionAsync(Change(document, prepared), Actor, default),
            ErrorMessages.PublishedVersionRequired
        );
        AssertThrows<UnprocessableEntityException>(
            () => DocumentService.SelectVersionAsync(Change(document, foreign), Actor, default),
            ErrorMessages.PublishedVersionRequired
        );
        AssertThrows<UnprocessableEntityException>(
            () => DocumentService.SelectVersionAsync(Change(document, behind), Actor, default),
            ErrorMessages.CurrentPublicationRequired
        );
        Assert.That(document.CurrentVersionId, Is.Null);
    }

    [Test]
    public async Task Clearing_removes_the_selection_of_exactly_the_version_that_is_current()
    {
        var document = GivenDocument();
        var current = GivenVersion(document, DocumentVersionState.PublishedReview);
        var other = GivenVersion(document, DocumentVersionState.PublishedReview);
        document.SelectVersion(current.DocumentVersionId);

        AssertThrows<ConflictException>(
            () => DocumentService.ClearCurrentVersionAsync(Change(document, other), Actor, default),
            ErrorMessages.CurrentVersionMismatch
        );
        var answer = await DocumentService.ClearCurrentVersionAsync(Change(document, current), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(document.CurrentVersionId, Is.Null);
            Assert.That(answer.Value.CurrentVersionId, Is.Null);
            Assert.That(current.State, Is.EqualTo(DocumentVersionState.PublishedReview));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.CurrentVersionCleared));
            Assert.That(Receipts.Last().Operation, Is.EqualTo(CommandNames.ClearCurrentVersion));
        });
    }

    [Test]
    public void A_change_needs_a_reason_the_expected_revisions_and_a_version_of_this_document()
    {
        var document = GivenDocument();
        var version = GivenVersion(document);
        var foreign = GivenVersion(GivenDocument(DocumentKind.CompletionReport));

        Assert.ThrowsAsync<BadRequestException>(() =>
            DocumentService.ReviewVersionAsync(Change(document, version) with { Reason = "" }, Actor, default)
        );
        AssertThrows<ConflictException>(
            () =>
                DocumentService.ReviewVersionAsync(
                    Change(document, version) with
                    {
                        ExpectedRevision = 5,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.RevisionConflict
        );
        AssertThrows<ConflictException>(
            () =>
                DocumentService.ReviewVersionAsync(
                    Change(document, version) with
                    {
                        ExpectedVersionRevision = 5,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.RevisionConflict
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            DocumentService.ReviewVersionAsync(Change(document, foreign), Actor, default)
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            DocumentService.ReviewVersionAsync(
                Change(document, version) with
                {
                    DocumentId = Guid.NewGuid(),
                },
                Actor,
                default
            )
        );
        Assert.That(Reviews, Is.Empty);
    }

    [Test]
    public async Task The_same_change_again_returns_the_saved_answer_and_only_an_administrator_makes_one()
    {
        var document = GivenDocument();
        var version = GivenVersion(document);
        var command = Change(document, version);
        var first = await DocumentService.ReviewVersionAsync(command, Actor, default);

        var replay = await DocumentService.ReviewVersionAsync(command, Actor, default);

        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.Value.Revision, Is.EqualTo(first.Value.Revision));
        Assert.That(Reviews, Has.Count.EqualTo(1));
        GivenStudentReader();
        Assert.ThrowsAsync<ForbiddenException>(() =>
            DocumentService.WithdrawVersionAsync(Change(document, version), Actor, default)
        );
    }

    private ChangeDocumentVersionCommand Change(TrainingDocument document, DocumentVersion version)
    {
        return new()
        {
            SchoolId = School,
            DocumentId = document.DocumentId,
            VersionId = version.DocumentVersionId,
            OperationId = Guid.NewGuid(),
            ExpectedRevision = document.Revision,
            ExpectedVersionRevision = version.Revision,
            Reason = Reason,
        };
    }
}
