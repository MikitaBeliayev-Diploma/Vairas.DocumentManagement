namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>
/// The worker that renders a job: it acts for the administrator who asked, records the result only when nothing it
/// was rendered from has changed, and writes a failure down with the reason.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class GenerationJobProcessorTests : BusinessTestBase
{
    [Test]
    public async Task A_contract_job_renders_the_contract_and_records_it_with_its_files()
    {
        var (job, templateVersion) = GivenContractJob();

        await JobProcessor.ProcessAsync(School, job.Id, default);

        var contract = Contracts.Single();
        var basis = RenderedBases.Single();
        var basisFile = Files.Single(file => file.Purpose == FilePurpose.SourceBasis);
        var pdf = Files.Single(file => file.Purpose == FilePurpose.Rendered && file.MediaType == MediaTypes.Pdf);
        var docx = Files.Single(file => file.Purpose == FilePurpose.Rendered && file.MediaType == MediaTypes.Docx);
        var receipt = Receipts.Single();
        Assert.Multiple(() =>
        {
            Assert.That(contract.EnrollmentId, Is.EqualTo(Enrollment));
            Assert.That(contract.StudentId, Is.EqualTo(Student));
            Assert.That(contract.TemplateVersionId, Is.EqualTo(templateVersion.TemplateVersionId));
            Assert.That(contract.GeneratedFileId, Is.EqualTo(pdf.FileId));
            Assert.That(contract.BasisFileId, Is.EqualTo(basisFile.FileId));
            Assert.That(contract.BasisSchemaVersion, Is.EqualTo(RenderBasisSchema.Version));
            Assert.That(contract.Status, Is.EqualTo(ContractStatus.Generated));
            Assert.That(contract.GeneratedBy, Is.EqualTo(Admin));
            Assert.That(
                Artifacts.Select(artifact => (artifact.ContractId, artifact.Format, artifact.FileId)),
                Is.EqualTo(
                    new[]
                    {
                        ((Guid?)contract.ContractId, ArtifactFormats.Pdf, pdf.FileId),
                        ((Guid?)contract.ContractId, ArtifactFormats.Docx, docx.FileId),
                    }
                )
            );
            Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(job.DocumentId, Is.EqualTo(contract.ContractId));
            Assert.That(job.ResultVersionId, Is.Null);
            Assert.That(job.Attempts, Is.EqualTo(1));
            Assert.That(job.LeaseId, Is.Null);
            Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Succeeded));
            Assert.That(receipt.OutcomeCode, Is.EqualTo(OutcomeCodes.Generated));
            Assert.That(receipt.ContractId, Is.EqualTo(contract.ContractId));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.Generated));
            Assert.That(Events.Single().FromState, Is.Null);
            Assert.That(Events.Single().ToState, Is.EqualTo("Generated"));
            Assert.That(Events.Single().Reason, Is.EqualTo(AuditReasons.ContractGenerated));
            Assert.That(basis.SchemaVersion, Is.EqualTo("document-basis-v1"));
            Assert.That(basis.Kind, Is.EqualTo(DocumentKind.TrainingContract));
            Assert.That(basis.StudentId, Is.EqualTo(Student));
            Assert.That(basis.StudentName, Is.EqualTo("Ona Onaitė"));
            Assert.That(basis.SchoolName, Is.EqualTo(SchoolName));
            Assert.That(basis.Category, Is.EqualTo(LicenceCategory));
            Assert.That(basis.SchoolRevision, Is.EqualTo(11));
            Assert.That(basis.EnrollmentRevision, Is.EqualTo(5));
            Assert.That(basis.ProfileRevision, Is.EqualTo(7));
            Assert.That(basis.TemplateVersionId, Is.EqualTo(templateVersion.TemplateVersionId));
            Assert.That(basis.GeneratedAt, Is.EqualTo(job.CreatedAt));
            Assert.That(basis.GenerationId, Is.EqualTo(job.Id));
            Assert.That(basis.Evidence, Is.Null);
            Assert.That(basis.PreparedByName, Is.Null);
            // What the document was rendered from is frozen next to it, exactly as the renderer received it.
            Assert.That(
                StoredJson.Deserialize<RenderBasis>(Encoding.UTF8.GetString(StoredFiles[basisFile.StorageKey])),
                Is.EqualTo(basis)
            );
            Assert.That(basisFile.MediaType, Is.EqualTo(MediaTypes.Json));
            Assert.That(AdmissionRequests[0].CorrelationId, Is.EqualTo(job.Id.ToString("D")));
        });
    }

    [Test]
    public async Task A_document_job_prepares_the_first_version_and_remembers_the_revision_of_its_evidence()
    {
        var (job, templateVersion, evidence) = GivenDocumentJob(DocumentKind.PracticalJournal);

        await JobProcessor.ProcessAsync(School, job.Id, default);

        var document = Documents.Single();
        var version = Versions.Single();
        Assert.Multiple(() =>
        {
            Assert.That(document.Kind, Is.EqualTo(DocumentKind.PracticalJournal));
            Assert.That(document.EnrollmentId, Is.EqualTo(Enrollment));
            Assert.That(document.CurrentVersionId, Is.Null);
            Assert.That(document.Revision, Is.EqualTo(1));
            Assert.That(version.DocumentId, Is.EqualTo(document.DocumentId));
            Assert.That(version.VersionNo, Is.EqualTo(1));
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Prepared));
            Assert.That(version.TemplateVersionId, Is.EqualTo(templateVersion.TemplateVersionId));
            Assert.That(version.EvidenceSnapshotId, Is.EqualTo(evidence.SnapshotId));
            Assert.That(version.DependencyRevision, Is.EqualTo(3));
            Assert.That(version.EvidenceStatus, Is.EqualTo(EvidenceStatus.Ready));
            Assert.That(version.RendererVersion, Is.EqualTo(UnitRendererVersion));
            Assert.That(version.BasisSchemaVersion, Is.EqualTo(RenderBasisSchema.Version));
            Assert.That(
                Artifacts.Select(artifact => artifact.DocumentVersionId),
                Is.All.EqualTo(version.DocumentVersionId)
            );
            Assert.That(Artifacts, Has.Count.EqualTo(2));
            Assert.That(Checkpoints.Single().DependencyRevision, Is.EqualTo(3));
            Assert.That(Checkpoints.Single().LastChangeId, Is.EqualTo(job.Id));
            Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(job.DocumentId, Is.EqualTo(document.DocumentId));
            Assert.That(job.ResultVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(Receipts.Single().DocumentId, Is.EqualTo(document.DocumentId));
            Assert.That(Receipts.Single().OutcomeCode, Is.EqualTo(OutcomeCodes.Generated));
            Assert.That(
                Events.Select(line => (line.Action, line.Reason)),
                Is.EqualTo(
                    new[]
                    {
                        (AuditActions.DocumentCreated, AuditReasons.VersionPrepared),
                        (AuditActions.Prepared, AuditReasons.VersionRendered),
                    }
                )
            );
            Assert.That(RenderedBases.Single().Evidence, Is.SameAs(evidence));
        });
    }

    [Test]
    public async Task A_newer_snapshot_makes_the_earlier_versions_stale_before_the_new_version_is_added()
    {
        var document = GivenDocument();
        var earlier = GivenVersion(document, DocumentVersionState.PublishedReview, dependencyRevision: 2);
        document.SelectVersion(earlier.DocumentVersionId);
        GivenCheckpoint(2);
        var (job, _, _) = GivenDocumentJob(DocumentKind.PracticalJournal);

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.Multiple(() =>
        {
            Assert.That(earlier.State, Is.EqualTo(DocumentVersionState.Stale));
            Assert.That(document.CurrentVersionId, Is.Null);
            Assert.That(Checkpoints.Single().DependencyRevision, Is.EqualTo(3));
            Assert.That(Versions, Has.Count.EqualTo(2));
            Assert.That(Versions[1].VersionNo, Is.EqualTo(2));
            Assert.That(Versions[1].State, Is.EqualTo(DocumentVersionState.Prepared));
            Assert.That(Documents, Has.Count.EqualTo(1));
            Assert.That(
                Events.Select(line => line.Action),
                Is.EqualTo(
                    new[]
                    {
                        AuditActions.EvidenceInvalidated,
                        AuditActions.CurrentVersionCleared,
                        AuditActions.DocumentChanged,
                        AuditActions.Prepared,
                    }
                )
            );
        });
    }

    [Test]
    public async Task The_name_of_who_prepared_the_evidence_is_added_when_it_can_be_found()
    {
        var preparedBy = Guid.NewGuid();
        var (job, _, _) = GivenDocumentJob(DocumentKind.CompletionReport, preparedBy);
        Profiles
            .Setup(x => x.FindUserNameAsync(preparedBy, It.IsAny<CancellationToken>()))
            .ReturnsAsync("Petras Petraitis");

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(RenderedBases.Single().PreparedByName, Is.EqualTo("Petras Petraitis"));
        Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
    }

    [Test]
    public async Task A_document_is_rendered_without_the_name_of_the_preparer_when_it_cannot_be_read()
    {
        var preparedBy = Guid.NewGuid();
        var (job, _, _) = GivenDocumentJob(DocumentKind.CompletionReport, preparedBy);
        Profiles
            .Setup(x => x.FindUserNameAsync(preparedBy, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceUnavailableException());

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(RenderedBases.Single().PreparedByName, Is.Null);
        Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
    }

    [Test]
    public async Task A_job_that_is_finished_or_held_by_another_worker_is_left_alone()
    {
        var (held, _) = GivenContractJob();
        held.Claim(Guid.NewGuid(), Clock.GetUtcNow());
        var (finished, _) = GivenContractJob();
        finished.Claim(Guid.NewGuid(), Clock.GetUtcNow());
        finished.Complete(Guid.NewGuid(), null);

        await JobProcessor.ProcessAsync(School, held.Id, default);
        await JobProcessor.ProcessAsync(School, finished.Id, default);

        Assert.That(AdmissionRequests, Is.Empty);
        Assert.That(held.Attempts, Is.EqualTo(1));
        Assert.That(Contracts, Is.Empty);
        VerifyCommitted(Times.Never());
        Assert.ThrowsAsync<NotFoundException>(() => JobProcessor.ProcessAsync(School, Guid.NewGuid(), default));
    }

    [Test]
    public async Task A_job_whose_lease_ran_out_is_taken_over()
    {
        var (job, _) = GivenContractJob();
        job.Claim(Guid.NewGuid(), Clock.GetUtcNow());
        Clock.Advance(TimeSpan.FromMinutes(5));

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
        Assert.That(job.Attempts, Is.EqualTo(2));
    }

    [Test]
    public async Task A_failure_that_will_not_pass_gives_the_job_up_and_rejects_the_command_with_the_same_reason()
    {
        var (job, templateVersion) = GivenContractJob();
        templateVersion.Archive();

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
            Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.BusinessRuleRejected));
            Assert.That(job.LeaseId, Is.Null);
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Rejected));
            Assert.That(Receipts.Single().OutcomeCode, Is.EqualTo(GenerationFailureCodes.BusinessRuleRejected));
            Assert.That(Receipts.Single().CompletedAt, Is.EqualTo(Start));
            Assert.That(Contracts, Is.Empty);
            Assert.That(RenderedBases, Is.Empty);
        });
    }

    [Test]
    public async Task A_failure_that_may_pass_returns_the_job_to_the_queue_and_keeps_the_command_open()
    {
        var (job, _) = GivenContractJob();
        Profiles
            .Setup(x => x.GetStudentProfileAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceUnavailableException());

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Pending));
            Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.DependencyUnavailable));
            Assert.That(job.Attempts, Is.EqualTo(1));
            Assert.That(job.NextAttemptAt, Is.EqualTo(Start.AddSeconds(10)));
            Assert.That(job.LeaseId, Is.Null);
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Pending));
        });
    }

    [Test]
    public async Task The_fifth_failure_gives_the_job_up_even_if_it_might_have_passed()
    {
        var (job, _) = GivenContractJob();
        job.Attempts = DocumentJob.MaxAttempts - 1;
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("The renderer crashed."));

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
            Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.GenerationUnavailable));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Rejected));
            Assert.That(Receipts.Single().OutcomeCode, Is.EqualTo(GenerationFailureCodes.GenerationUnavailable));
        });
    }

    [Test]
    public async Task An_unexpected_failure_of_the_renderer_is_retried()
    {
        var (job, _) = GivenContractJob();
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("The renderer crashed."));

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Pending));
        Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.GenerationUnavailable));
        Assert.That(Files.Count(file => file.Purpose != FilePurpose.Template), Is.Zero);
    }

    [TestCase("profile")]
    [TestCase("school")]
    [TestCase("enrollment")]
    [TestCase("student")]
    public async Task A_document_is_not_recorded_when_what_it_was_rendered_from_changed_meanwhile(string change)
    {
        var (job, _) = GivenContractJob();
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .Callback(() =>
            {
                switch (change)
                {
                    case "profile":
                        ProfileRevision++;
                        break;
                    case "school":
                        GivenAuthority(reply => reply with { SchoolRevision = 12 });
                        break;
                    case "enrollment":
                        GivenAuthority(reply => reply with { EnrollmentRevision = 6 });
                        break;
                    default:
                        GivenAuthority(reply => reply with { StudentId = Guid.NewGuid() });
                        break;
                }
            })
            .ReturnsAsync(new RenderOutput([1], "%PDF-1"u8.ToArray(), UnitRendererVersion));

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
            Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.ResourceConflict));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Rejected));
            Assert.That(Contracts, Is.Empty);
        });
    }

    [Test]
    public async Task A_document_is_not_recorded_when_its_evidence_moved_while_it_was_rendered()
    {
        var (job, _, _) = GivenDocumentJob(DocumentKind.PracticalJournal);
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .Callback(() => EvidenceRevision = 4)
            .ReturnsAsync(new RenderOutput([1], "%PDF-1"u8.ToArray(), UnitRendererVersion));

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
        Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.ResourceConflict));
        Assert.That(Versions, Is.Empty);
        Assert.That(Documents, Is.Empty);
    }

    [Test]
    public async Task A_template_archived_while_the_document_was_rendered_stops_the_job()
    {
        var (job, templateVersion) = GivenContractJob();
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .Callback(templateVersion.Archive)
            .ReturnsAsync(new RenderOutput([1], "%PDF-1"u8.ToArray(), UnitRendererVersion));

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
        Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.ResourceConflict));
        Assert.That(Contracts, Is.Empty);
    }

    [Test]
    public async Task An_enrollment_without_a_student_or_a_user_who_is_no_longer_an_administrator_fails_the_job()
    {
        var (unbound, _) = GivenContractJob();
        GivenAuthority(reply => reply with { StudentId = null });
        await JobProcessor.ProcessAsync(School, unbound.Id, default);

        var (denied, _) = GivenContractJob();
        GivenAuthority(reply => reply with { Administrator = false });
        await JobProcessor.ProcessAsync(School, denied.Id, default);

        Assert.That(unbound.ErrorCode, Is.EqualTo(GenerationFailureCodes.BusinessRuleRejected));
        Assert.That(unbound.Status, Is.EqualTo(JobStatus.Failed));
        Assert.That(denied.ErrorCode, Is.EqualTo(GenerationFailureCodes.AccessDenied));
        Assert.That(denied.Status, Is.EqualTo(JobStatus.Failed));
    }

    [Test]
    public async Task A_file_that_the_scan_rejected_is_not_used_for_a_document()
    {
        var (job, _) = GivenContractJob();
        ScanVerdict = ScanStatus.Rejected;

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
        Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.BusinessRuleRejected));
        Assert.That(Contracts, Is.Empty);
    }

    [Test]
    public async Task A_scanner_that_does_not_answer_returns_the_job_to_the_queue()
    {
        var (job, _) = GivenContractJob();
        ScanVerdict = ScanStatus.Pending;

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Pending));
            Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.DependencyUnavailable));
            Assert.That(job.Attempts, Is.EqualTo(1));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Pending));
            Assert.That(Contracts, Is.Empty);
        });
    }

    [Test]
    public async Task A_job_another_worker_took_over_during_rendering_is_not_touched()
    {
        var (job, _) = GivenContractJob();
        var otherLease = Guid.NewGuid();
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .Callback(() => job.Claim(otherLease, Clock.GetUtcNow()))
            .ReturnsAsync(new RenderOutput([1], "%PDF-1"u8.ToArray(), UnitRendererVersion));

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Generating));
            Assert.That(job.LeaseId, Is.EqualTo(otherLease));
            Assert.That(job.ErrorCode, Is.Null);
            Assert.That(Contracts, Is.Empty);
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Pending));
        });
    }

    [Test]
    public async Task A_failure_is_not_written_into_a_job_another_worker_holds()
    {
        var (job, _) = GivenContractJob();
        var otherLease = Guid.NewGuid();
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .Callback(() => job.Claim(otherLease, Clock.GetUtcNow()))
            .ThrowsAsync(new InvalidOperationException("The renderer crashed."));

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Generating));
        Assert.That(job.LeaseId, Is.EqualTo(otherLease));
        Assert.That(job.ErrorCode, Is.Null);
    }

    [Test]
    public void A_stop_of_the_service_is_not_recorded_as_a_failure_of_the_job()
    {
        var (job, _) = GivenContractJob();
        using var stopping = new CancellationTokenSource();
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .Callback(() => stopping.Cancel())
            .ThrowsAsync(new OperationCanceledException(stopping.Token));

        Assert.ThrowsAsync<OperationCanceledException>(() => JobProcessor.ProcessAsync(School, job.Id, stopping.Token));

        Assert.That(job.Status, Is.EqualTo(JobStatus.Generating));
        Assert.That(job.ErrorCode, Is.Null);
        Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Pending));
    }

    [Test]
    public async Task Evidence_that_is_behind_what_this_service_has_seen_is_not_rendered_into_a_version()
    {
        GivenCheckpoint(5);
        var (job, _, _) = GivenDocumentJob(DocumentKind.PracticalJournal);

        await JobProcessor.ProcessAsync(School, job.Id, default);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
        Assert.That(job.ErrorCode, Is.EqualTo(GenerationFailureCodes.ResourceConflict));
        Assert.That(Versions, Is.Empty);
    }

    private (DocumentJob Job, TemplateVersion TemplateVersion) GivenContractJob()
    {
        var templateVersion = GivenTemplateVersion(
            GivenTemplate(DocumentKind.TrainingContract),
            TemplateVersionStatus.Active
        );
        return (GivenJob(DocumentKind.TrainingContract, templateVersion), templateVersion);
    }

    private (DocumentJob Job, TemplateVersion TemplateVersion, EvidencePayload Evidence) GivenDocumentJob(
        DocumentKind kind,
        Guid? preparedBy = null
    )
    {
        var templateVersion = GivenTemplateVersion(GivenTemplate(kind), TemplateVersionStatus.Active);
        var evidence = GivenEvidence(kind, preparedBy: preparedBy);
        return (GivenJob(kind, templateVersion, evidence), templateVersion, evidence);
    }
}
