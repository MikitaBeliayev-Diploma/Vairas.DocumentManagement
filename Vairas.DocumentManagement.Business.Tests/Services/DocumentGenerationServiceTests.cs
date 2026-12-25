namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>A request to generate a contract, a journal or a report: it is checked and left to the worker as a job.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentGenerationServiceTests : BusinessTestBase
{
    [Test]
    public async Task A_contract_request_is_accepted_as_a_waiting_job_for_the_active_template()
    {
        var template = GivenTemplate(DocumentKind.TrainingContract);
        var active = GivenTemplateVersion(template, TemplateVersionStatus.Active);
        var command = Contract(template);

        var answer = await GenerationService.RequestContractAsync(command, Actor, default);

        var job = Jobs.Single();
        Assert.Multiple(() =>
        {
            Assert.That(job.Id, Is.EqualTo(command.OperationId));
            Assert.That(job.Kind, Is.EqualTo(DocumentKind.TrainingContract));
            Assert.That(job.EnrollmentId, Is.EqualTo(Enrollment));
            Assert.That(job.TemplateVersionId, Is.EqualTo(active.TemplateVersionId));
            Assert.That(job.ActorId, Is.EqualTo(Admin));
            Assert.That(job.IdentityId, Is.EqualTo(Identity));
            Assert.That(job.SessionId, Is.EqualTo(Session));
            Assert.That(job.Status, Is.EqualTo(JobStatus.Pending));
            Assert.That(job.SnapshotId, Is.Null);
            Assert.That(job.SourceSnapshotVersion, Is.Empty);
            Assert.That(job.MissingItemsJson, Is.EqualTo("[]"));
            Assert.That(job.CreatedAt, Is.EqualTo(Start));
            Assert.That(job.NextAttemptAt, Is.EqualTo(Start));
            Assert.That(answer.Replayed, Is.False);
            Assert.That(answer.Value.JobId, Is.EqualTo(command.OperationId));
            Assert.That(answer.Value.Status, Is.EqualTo(JobStatus.Pending));
            Assert.That(answer.Value.DocumentId, Is.Null);
            Assert.That(answer.Value.Ready, Is.False);
            Assert.That(answer.Value.MissingItems, Is.Empty);
            // The command stays open: the worker closes its receipt when the job ends.
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Pending));
            Assert.That(Receipts.Single().Operation, Is.EqualTo(CommandNames.GenerateContract));
            Assert.That(Outcomes.Single().Id, Is.EqualTo(command.OperationId));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false), (School, false), (School, true) }));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task The_same_request_again_returns_the_job_that_was_accepted()
    {
        var template = GivenTemplate(DocumentKind.TrainingContract);
        GivenTemplateVersion(template, TemplateVersionStatus.Active);
        var command = Contract(template);
        var first = await GenerationService.RequestContractAsync(command, Actor, default);

        var replay = await GenerationService.RequestContractAsync(command, Actor, default);

        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.Value.JobId, Is.EqualTo(first.Value.JobId));
        Assert.That(Jobs, Has.Count.EqualTo(1));
    }

    [TestCase("Cancelled")]
    [TestCase("Withdrawn")]
    [TestCase("no student")]
    public void A_contract_is_not_generated_for_an_enrollment_that_ended_or_has_no_student(string state)
    {
        var template = GivenTemplate(DocumentKind.TrainingContract);
        GivenTemplateVersion(template, TemplateVersionStatus.Active);
        GivenAuthority(reply =>
            state == "no student" ? reply with { StudentId = null } : reply with { EnrollmentStatus = state }
        );

        AssertThrows<UnprocessableEntityException>(
            () => GenerationService.RequestContractAsync(Contract(template), Actor, default),
            ErrorMessages.EnrollmentNotEligible
        );
        Assert.That(Jobs, Is.Empty);
    }

    [Test]
    public void A_contract_needs_an_active_template_of_its_kind()
    {
        var draftOnly = GivenTemplate(DocumentKind.TrainingContract);
        GivenTemplateVersion(draftOnly);
        var journal = GivenTemplate(DocumentKind.PracticalJournal);
        GivenTemplateVersion(journal, TemplateVersionStatus.Active);

        AssertThrows<UnprocessableEntityException>(
            () => GenerationService.RequestContractAsync(Contract(draftOnly), Actor, default),
            ErrorMessages.ActiveTemplateRequired
        );
        AssertThrows<UnprocessableEntityException>(
            () => GenerationService.RequestContractAsync(Contract(journal), Actor, default),
            ErrorMessages.ActiveTemplateRequired
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            GenerationService.RequestContractAsync(Contract(journal) with { TemplateId = Guid.Empty }, Actor, default)
        );
        Assert.That(Jobs, Is.Empty);
    }

    [Test]
    public async Task A_contract_may_replace_only_a_contract_of_the_same_enrollment()
    {
        var template = GivenTemplate(DocumentKind.TrainingContract);
        GivenTemplateVersion(template, TemplateVersionStatus.Active);
        var own = GivenContract();
        var foreign = GivenContract(enrollmentId: Guid.NewGuid());

        Assert.ThrowsAsync<NotFoundException>(() =>
            GenerationService.RequestContractAsync(
                Contract(template) with
                {
                    ReplacesContractId = foreign.ContractId,
                },
                Actor,
                default
            )
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            GenerationService.RequestContractAsync(
                Contract(template) with
                {
                    ReplacesContractId = Guid.NewGuid(),
                },
                Actor,
                default
            )
        );
        await GenerationService.RequestContractAsync(
            Contract(template) with
            {
                ReplacesContractId = own.ContractId,
            },
            Actor,
            default
        );

        Assert.That(Jobs.Single().ReplacesContractId, Is.EqualTo(own.ContractId));
    }

    [Test]
    public async Task A_journal_request_keeps_the_snapshot_and_what_the_evidence_still_lacks()
    {
        var template = GivenTemplate(DocumentKind.PracticalJournal);
        var active = GivenTemplateVersion(template, TemplateVersionStatus.Active);
        var evidence = GivenEvidence(
            DocumentKind.PracticalJournal,
            checks:
            [
                new("HOURS", "Minutes", EvidenceCheckOutcomes.Satisfied, "Enough hours."),
                new("JOURNAL", "Student", "Unsatisfied", "Pending student confirmation."),
            ]
        );
        var command = Document(DocumentKind.PracticalJournal, evidence);

        var answer = await GenerationService.RequestTrainingDocumentAsync(command, Actor, default);

        var job = Jobs.Single();
        Assert.Multiple(() =>
        {
            Assert.That(job.Kind, Is.EqualTo(DocumentKind.PracticalJournal));
            Assert.That(job.TemplateVersionId, Is.EqualTo(active.TemplateVersionId));
            Assert.That(job.SnapshotId, Is.EqualTo(evidence.SnapshotId));
            Assert.That(job.SourceSnapshotVersion, Is.EqualTo(evidence.SourceSnapshotVersion));
            Assert.That(job.MissingItemsJson, Is.EqualTo("""["JOURNAL/Student: Pending student confirmation."]"""));
            Assert.That(job.ReplacesContractId, Is.Null);
            Assert.That(
                answer.Value.MissingItems,
                Is.EqualTo(new[] { "JOURNAL/Student: Pending student confirmation." })
            );
            Assert.That(answer.Value.SourceSnapshotVersion, Is.EqualTo(evidence.SourceSnapshotVersion));
            Assert.That(Receipts.Single().Operation, Is.EqualTo("Generate:PracticalJournal"));
        });
    }

    [Test]
    public async Task Several_active_templates_of_a_kind_need_the_template_to_be_named()
    {
        var first = GivenTemplate(DocumentKind.CompletionReport, "Report A");
        var second = GivenTemplate(DocumentKind.CompletionReport, "Report B");
        GivenTemplateVersion(first, TemplateVersionStatus.Active);
        var chosen = GivenTemplateVersion(second, TemplateVersionStatus.Active);
        var evidence = GivenEvidence(DocumentKind.CompletionReport);

        AssertThrows<UnprocessableEntityException>(
            () =>
                GenerationService.RequestTrainingDocumentAsync(
                    Document(DocumentKind.CompletionReport, evidence),
                    Actor,
                    default
                ),
            ErrorMessages.TemplateSelectionRequired
        );
        await GenerationService.RequestTrainingDocumentAsync(
            Document(DocumentKind.CompletionReport, evidence) with
            {
                TemplateId = second.TemplateId,
            },
            Actor,
            default
        );

        Assert.That(Jobs.Single().TemplateVersionId, Is.EqualTo(chosen.TemplateVersionId));
    }

    [Test]
    public void A_document_request_needs_a_kind_of_document_a_snapshot_version_and_evidence_that_answers_it()
    {
        GivenTemplateVersion(GivenTemplate(DocumentKind.PracticalJournal), TemplateVersionStatus.Active);
        var evidence = GivenEvidence(DocumentKind.PracticalJournal);

        Assert.ThrowsAsync<BadRequestException>(() =>
            GenerationService.RequestTrainingDocumentAsync(
                Document(DocumentKind.TrainingContract, evidence),
                Actor,
                default
            )
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            GenerationService.RequestTrainingDocumentAsync(
                Document(DocumentKind.PracticalJournal, evidence) with
                {
                    SourceSnapshotVersion = " ",
                },
                Actor,
                default
            )
        );
        AssertThrows<ConflictException>(
            () =>
                GenerationService.RequestTrainingDocumentAsync(
                    Document(DocumentKind.CompletionReport, evidence),
                    Actor,
                    default
                ),
            ErrorMessages.EvidenceMismatch
        );
        EvidenceReply = evidence with { CurrentDependencyRevision = 4 };
        AssertThrows<ConflictException>(
            () =>
                GenerationService.RequestTrainingDocumentAsync(
                    Document(DocumentKind.PracticalJournal, evidence),
                    Actor,
                    default
                ),
            ErrorMessages.EvidenceStale
        );
        Assert.That(Jobs, Is.Empty);
    }

    [Test]
    public async Task A_job_shows_the_state_of_the_version_it_produced()
    {
        var template = GivenTemplate();
        var templateVersion = GivenTemplateVersion(template, TemplateVersionStatus.Active);
        var job = GivenJob(
            DocumentKind.PracticalJournal,
            templateVersion,
            GivenEvidence(DocumentKind.PracticalJournal)
        );
        var waiting = await GenerationService.GetJobAsync(School, job.Id, Actor, default);
        var document = GivenDocument();
        var version = GivenVersion(document, DocumentVersionState.PublishedReady);
        job.Claim(Guid.NewGuid(), Clock.GetUtcNow());
        job.Complete(document.DocumentId, version.DocumentVersionId);

        var done = await GenerationService.GetJobAsync(School, job.Id, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(waiting.Status, Is.EqualTo(JobStatus.Pending));
            Assert.That(waiting.DocumentState, Is.Null);
            Assert.That(waiting.Ready, Is.False);
            Assert.That(done.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(done.DocumentId, Is.EqualTo(document.DocumentId));
            Assert.That(done.DocumentState, Is.EqualTo(DocumentVersionState.PublishedReady));
            Assert.That(done.Ready, Is.True);
        });
    }

    [Test]
    public void A_job_is_shown_to_an_administrator_only()
    {
        var job = GivenJob(
            DocumentKind.TrainingContract,
            GivenTemplateVersion(GivenTemplate(DocumentKind.TrainingContract))
        );

        Assert.ThrowsAsync<NotFoundException>(() =>
            GenerationService.GetJobAsync(School, Guid.NewGuid(), Actor, default)
        );
        GivenStudentReader();
        Assert.ThrowsAsync<NotFoundException>(() => GenerationService.GetJobAsync(School, job.Id, Actor, default));
        Assert.ThrowsAsync<ForbiddenException>(() =>
            GenerationService.RequestContractAsync(Contract(GivenTemplate()), Actor, default)
        );
    }

    private GenerateContractCommand Contract(DocumentTemplate template)
    {
        return new()
        {
            SchoolId = School,
            OperationId = Guid.NewGuid(),
            EnrollmentId = Enrollment,
            TemplateId = template.TemplateId,
            ReplacesContractId = null,
        };
    }

    private GenerateTrainingDocumentCommand Document(DocumentKind kind, EvidencePayload evidence)
    {
        return new()
        {
            SchoolId = School,
            EnrollmentId = Enrollment,
            OperationId = Guid.NewGuid(),
            Kind = kind,
            SourceSnapshotVersion = evidence.SourceSnapshotVersion,
            TemplateId = null,
        };
    }
}
