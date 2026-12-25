namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>
/// Publication of a version: for review at once, as ready only after Learning Tracking accepts exactly this version.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class DocumentPublicationServiceTests : BusinessTestBase
{
    private TrainingDocument document = null!;
    private DocumentVersion version = null!;

    [SetUp]
    public void GivenReviewedVersion()
    {
        document = GivenDocument();
        version = GivenVersion(document, reviewed: true);
        GivenCheckpoint(3);
    }

    [Test]
    public async Task Publishing_for_review_makes_the_version_the_current_one_at_once()
    {
        var answer = await PublicationService.PublishVersionAsync(Publish(PublicationModes.Review), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.PublishedReview));
            Assert.That(version.Revision, Is.EqualTo(2));
            Assert.That(document.CurrentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(document.Revision, Is.EqualTo(2));
            Assert.That(answer.Value.CurrentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(answer.Value.Versions.Single().State, Is.EqualTo(DocumentVersionState.PublishedReview));
            Assert.That(
                Events.Select(line => line.Action),
                Is.EqualTo(new[] { AuditActions.PublishedReview, AuditActions.CurrentVersionSelected })
            );
            Assert.That(Events[0].FromState, Is.EqualTo("Prepared"));
            Assert.That(Events[0].Reason, Is.EqualTo(Reason));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Succeeded));
            Assert.That(Receipts.Single().OutcomeCode, Is.EqualTo(OutcomeCodes.Applied));
            Assert.That(Receipts.Single().DocumentId, Is.EqualTo(document.DocumentId));
            Assert.That(Publications, Is.Empty);
            Assert.That(DecisionRequests, Is.Empty);
        });
    }

    [Test]
    public async Task Publishing_as_ready_leaves_the_version_waiting_for_the_decision()
    {
        var command = Publish(PublicationModes.Ready);

        var answer = await PublicationService.PublishVersionAsync(command, Actor, default);

        var publication = Publications.Single();
        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Indeterminate));
            Assert.That(document.CurrentVersionId, Is.Null);
            Assert.That(document.Revision, Is.EqualTo(2));
            Assert.That(answer.Value.Versions.Single().State, Is.EqualTo(DocumentVersionState.Indeterminate));
            Assert.That(publication.Id, Is.EqualTo(command.OperationId));
            Assert.That(publication.DocumentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(publication.ActorId, Is.EqualTo(Admin));
            Assert.That(publication.IdentityId, Is.EqualTo(Identity));
            Assert.That(publication.SessionId, Is.EqualTo(Session));
            // The worker publishes only if the document and the version are still as this command left them.
            Assert.That(publication.ExpectedRevision, Is.EqualTo(document.Revision));
            Assert.That(publication.ExpectedVersionRevision, Is.EqualTo(version.Revision));
            Assert.That(publication.Status, Is.EqualTo(PublicationStatus.Pending));
            Assert.That(publication.Reason, Is.EqualTo(Reason));
            Assert.That(publication.CreatedAt, Is.EqualTo(Start));
            Assert.That(publication.ArtifactDigest, Has.Length.EqualTo(64));
            Assert.That(
                Events.Select(line => line.Action),
                Is.EqualTo(new[] { AuditActions.PublicationRequested, AuditActions.DocumentChanged })
            );
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Indeterminate));
            Assert.That(Outcomes.Single().Id, Is.EqualTo(command.OperationId));
            Assert.That(DecisionRequests, Is.Empty);
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public void Only_a_reviewed_prepared_version_with_evidence_that_has_not_moved_is_published()
    {
        var unreviewed = GivenVersion(document);
        var incomplete = GivenVersion(document, evidenceStatus: EvidenceStatus.Incomplete, reviewed: true);
        var behind = GivenVersion(document, dependencyRevision: 2, reviewed: true);
        var published = GivenVersion(document, DocumentVersionState.PublishedReview, reviewed: true);

        AssertThrows<UnprocessableEntityException>(
            () => PublicationService.PublishVersionAsync(Publish(PublicationModes.Review, unreviewed), Actor, default),
            ErrorMessages.ReviewedPreparedVersionRequired
        );
        AssertThrows<UnprocessableEntityException>(
            () => PublicationService.PublishVersionAsync(Publish(PublicationModes.Review, published), Actor, default),
            ErrorMessages.ReviewedPreparedVersionRequired
        );
        AssertThrows<UnprocessableEntityException>(
            () => PublicationService.PublishVersionAsync(Publish(PublicationModes.Ready, incomplete), Actor, default),
            ErrorMessages.ReadyEvidenceRequired
        );
        AssertThrows<ConflictException>(
            () => PublicationService.PublishVersionAsync(Publish(PublicationModes.Review, behind), Actor, default),
            ErrorMessages.EvidenceStale
        );
        Assert.That(document.CurrentVersionId, Is.Null);
        Assert.That(Publications, Is.Empty);
    }

    [Test]
    public async Task Evidence_that_is_not_ready_may_still_be_published_for_review()
    {
        var incomplete = GivenVersion(document, evidenceStatus: EvidenceStatus.Incomplete, reviewed: true);

        await PublicationService.PublishVersionAsync(Publish(PublicationModes.Review, incomplete), Actor, default);

        Assert.That(incomplete.State, Is.EqualTo(DocumentVersionState.PublishedReview));
    }

    [Test]
    public void A_publication_needs_a_known_mode_a_reason_the_expected_revisions_and_an_administrator()
    {
        var foreign = GivenVersion(GivenDocument(DocumentKind.CompletionReport), reviewed: true);

        Assert.ThrowsAsync<BadRequestException>(() =>
            PublicationService.PublishVersionAsync(Publish("ready"), Actor, default)
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            PublicationService.PublishVersionAsync(Publish(PublicationModes.Ready) with { Reason = "" }, Actor, default)
        );
        AssertThrows<ConflictException>(
            () =>
                PublicationService.PublishVersionAsync(
                    Publish(PublicationModes.Ready) with
                    {
                        ExpectedRevision = 4,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.RevisionConflict
        );
        AssertThrows<ConflictException>(
            () =>
                PublicationService.PublishVersionAsync(
                    Publish(PublicationModes.Ready) with
                    {
                        ExpectedVersionRevision = 4,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.RevisionConflict
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            PublicationService.PublishVersionAsync(Publish(PublicationModes.Ready, foreign), Actor, default)
        );
        GivenTeacherReader();
        Assert.ThrowsAsync<ForbiddenException>(() =>
            PublicationService.PublishVersionAsync(Publish(PublicationModes.Ready), Actor, default)
        );
        Assert.That(version.State, Is.EqualTo(DocumentVersionState.Prepared));
    }

    [Test]
    public async Task An_accepted_version_is_published_as_ready_and_becomes_the_current_one()
    {
        var command = await RequestReadyAsync();
        Clock.Advance(TimeSpan.FromSeconds(30));

        await PublicationService.ProcessPublicationAsync(School, command.OperationId, default);

        var request = DecisionRequests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.PublishedReady));
            Assert.That(document.CurrentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(Publications.Single().Status, Is.EqualTo(PublicationStatus.Accepted));
            Assert.That(Publications.Single().DecidedAt, Is.EqualTo(Start.AddSeconds(30)));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Succeeded));
            Assert.That(Receipts.Single().OutcomeCode, Is.EqualTo(OutcomeCodes.PublishedReady));
            Assert.That(Receipts.Single().CompletedAt, Is.EqualTo(Start.AddSeconds(30)));
            // The question is asked under the ID of the command, so a repeated attempt gets the same decision.
            Assert.That(request.OperationId, Is.EqualTo(command.OperationId));
            Assert.That(request.Request.Purpose, Is.EqualTo(LearningDecisions.PublicationPurpose));
            Assert.That(request.Request.DocumentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(request.Request.ArtifactDigest, Is.EqualTo(Publications.Single().ArtifactDigest));
            Assert.That(
                Events.Skip(2).Select(line => line.Action),
                Is.EqualTo(new[] { AuditActions.PublishedReady, AuditActions.CurrentVersionSelected })
            );
            Assert.That(Events[2].FromState, Is.EqualTo("Indeterminate"));
            Assert.That(Events[2].Reason, Is.EqualTo(Reason));
            // The work runs for the administrator who asked, under the ID of the operation.
            Assert.That(AdmissionRequests[0].UserId, Is.EqualTo(Admin));
            Assert.That(AdmissionRequests[0].SessionId, Is.EqualTo(Session));
            Assert.That(AdmissionRequests[0].CorrelationId, Is.EqualTo(command.OperationId.ToString("D")));
        });
    }

    [Test]
    public async Task A_refused_version_becomes_stale_and_the_command_ends_as_rejected()
    {
        var command = await RequestReadyAsync();
        DecisionReply = (operationId, request) =>
            new(operationId, LearningDecisions.Rejected, request.ExpectedDependencyRevision, Clock.GetUtcNow(), "No.");

        await PublicationService.ProcessPublicationAsync(School, command.OperationId, default);

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Stale));
            Assert.That(document.CurrentVersionId, Is.Null);
            Assert.That(document.Revision, Is.EqualTo(3));
            Assert.That(Publications.Single().Status, Is.EqualTo(PublicationStatus.Rejected));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Rejected));
            Assert.That(Receipts.Single().OutcomeCode, Is.EqualTo(OutcomeCodes.PublicationRejected));
            Assert.That(
                Events.Skip(2).Select(line => line.Action),
                Is.EqualTo(new[] { AuditActions.PublicationRejected, AuditActions.DocumentChanged })
            );
        });
    }

    [TestCase("evidence moved")]
    [TestCase("checkpoint moved")]
    [TestCase("document changed")]
    [TestCase("another operation")]
    [TestCase("another revision")]
    public async Task An_acceptance_counts_only_while_nothing_has_changed_since_the_request(string change)
    {
        var command = await RequestReadyAsync();
        switch (change)
        {
            case "evidence moved":
                EvidenceRevision = 4;
                break;
            case "checkpoint moved":
                Checkpoints.Single().Advance(4, Guid.NewGuid(), Clock.GetUtcNow());
                break;
            case "document changed":
                document.RecordChange();
                break;
            case "another operation":
                DecisionReply = (_, request) =>
                    new(
                        Guid.NewGuid(),
                        LearningDecisions.Accepted,
                        request.ExpectedDependencyRevision,
                        Clock.GetUtcNow(),
                        ""
                    );
                break;
            default:
                DecisionReply = (operationId, request) =>
                    new(
                        operationId,
                        LearningDecisions.Accepted,
                        request.ExpectedDependencyRevision + 1,
                        Clock.GetUtcNow(),
                        ""
                    );
                break;
        }

        await PublicationService.ProcessPublicationAsync(School, command.OperationId, default);

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Stale));
            Assert.That(document.CurrentVersionId, Is.Null);
            Assert.That(Publications.Single().Status, Is.EqualTo(PublicationStatus.Stale));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Rejected));
            Assert.That(Receipts.Single().OutcomeCode, Is.EqualTo(OutcomeCodes.PublicationRejected));
        });
    }

    [Test]
    public async Task A_decision_that_was_already_made_for_the_operation_is_not_asked_again()
    {
        var command = await RequestReadyAsync();
        Learning
            .Setup(x => x.FindDecisionAsync(School, command.OperationId, Admin, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new OwnerDecision(command.OperationId, LearningDecisions.Accepted, 3, Start.AddSeconds(-5), "Earlier.")
            );

        await PublicationService.ProcessPublicationAsync(School, command.OperationId, default);

        Assert.That(DecisionRequests, Is.Empty);
        Assert.That(version.State, Is.EqualTo(DocumentVersionState.PublishedReady));
        Assert.That(Publications.Single().DecidedAt, Is.EqualTo(Start.AddSeconds(-5)));
    }

    [Test]
    public async Task A_publication_that_is_closed_is_not_processed_again()
    {
        var command = await RequestReadyAsync();
        await PublicationService.ProcessPublicationAsync(School, command.OperationId, default);

        await PublicationService.ProcessPublicationAsync(School, command.OperationId, default);

        Assert.That(DecisionRequests, Has.Count.EqualTo(1));
        Assert.That(version.Revision, Is.EqualTo(3));
        Assert.ThrowsAsync<NotFoundException>(() =>
            PublicationService.ProcessPublicationAsync(School, Guid.NewGuid(), default)
        );
    }

    [Test]
    public async Task A_version_that_was_withdrawn_while_waiting_is_given_up_without_asking()
    {
        var command = await RequestReadyAsync();
        version.MoveTo(DocumentVersionState.Withdrawn);

        await PublicationService.ProcessPublicationAsync(School, command.OperationId, default);

        Assert.Multiple(() =>
        {
            Assert.That(Publications.Single().Status, Is.EqualTo(PublicationStatus.Stale));
            Assert.That(Publications.Single().DecidedAt, Is.Null);
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Rejected));
            Assert.That(Receipts.Single().OutcomeCode, Is.EqualTo(OutcomeCodes.CandidateNoLongerPublishable));
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Withdrawn));
            Assert.That(DecisionRequests, Is.Empty);
            Assert.That(AdmissionRequests, Is.Empty);
        });
    }

    [Test]
    public async Task A_version_that_is_no_longer_waiting_keeps_its_state_and_the_publication_is_closed()
    {
        var command = await RequestReadyAsync();
        Learning
            .Setup(x => x.GetRevisionAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Callback(() => version.MoveTo(DocumentVersionState.Withdrawn))
            .ReturnsAsync(3);
        var lines = Events.Count;

        await PublicationService.ProcessPublicationAsync(School, command.OperationId, default);

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Withdrawn));
            Assert.That(Events, Has.Count.EqualTo(lines));
            Assert.That(Publications.Single().Status, Is.EqualTo(PublicationStatus.Stale));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Rejected));
        });
    }

    private async Task<PublishVersionCommand> RequestReadyAsync()
    {
        var command = Publish(PublicationModes.Ready);
        await PublicationService.PublishVersionAsync(command, Actor, default);
        return command;
    }

    private PublishVersionCommand Publish(string mode, DocumentVersion? target = null)
    {
        return new()
        {
            SchoolId = School,
            DocumentId = document.DocumentId,
            VersionId = (target ?? version).DocumentVersionId,
            OperationId = Guid.NewGuid(),
            ExpectedRevision = document.Revision,
            ExpectedVersionRevision = (target ?? version).Revision,
            Mode = mode,
            Reason = Reason,
        };
    }
}
