namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>
/// Downloads: a short-lived link is given for exactly one file, and everything is checked again when it is followed.
/// </summary>
[TestFixture, Category("Unit")]
public sealed class DocumentDownloadServiceTests : BusinessTestBase
{
    [Test]
    public async Task A_link_to_the_current_version_of_a_document_lives_for_a_minute()
    {
        var (document, version) = GivenCurrentVersion(DocumentVersionState.PublishedReview);

        var link = await DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default);

        var grant = Grants.Single();
        Assert.Multiple(() =>
        {
            Assert.That(grant.ActorId, Is.EqualTo(Admin));
            Assert.That(grant.DocumentId, Is.EqualTo(document.DocumentId));
            Assert.That(grant.VersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(grant.FileId, Is.EqualTo(version.RenderedFileId));
            Assert.That(grant.SignedCopyId, Is.Null);
            Assert.That(grant.Historical, Is.False);
            Assert.That(grant.ExpiresAt, Is.EqualTo(Start.AddSeconds(60)));
            Assert.That(link.DocumentId, Is.EqualTo(document.DocumentId));
            Assert.That(link.ExpiresAt, Is.EqualTo(grant.ExpiresAt));
            Assert.That(
                link.DownloadUrl,
                Is.EqualTo($"{PublicOrigin}/api/v1/document-downloads/{grant.Id:D}?schoolId={School:D}")
            );
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false), (School, false), (School, true) }));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task The_docx_of_a_version_is_given_under_the_same_rules()
    {
        var (document, version) = GivenCurrentVersion(DocumentVersionState.PublishedReview);
        var docx = Artifacts.Single(x => x.DocumentVersionId == version.DocumentVersionId && x.Format == "docx");

        await DownloadService.RequestDownloadAsync(Request(document.DocumentId, format: "docx"), Actor, default);
        var content = await DownloadService.GetContentAsync(School, Grants.Single().Id, Actor, default);

        Assert.That(Grants.Single().FileId, Is.EqualTo(docx.FileId));
        Assert.That(content.MediaType, Is.EqualTo(MediaTypes.Docx));
        Assert.That(content.Name, Is.EqualTo($"{document.DocumentId:D}.docx"));
    }

    [Test]
    public void A_link_is_given_only_for_a_known_format_and_an_existing_document_or_contract()
    {
        var (document, _) = GivenCurrentVersion(DocumentVersionState.PublishedReview);

        AssertThrows<BadRequestException>(
            () => DownloadService.RequestDownloadAsync(Request(document.DocumentId, format: "txt"), Actor, default),
            ErrorMessages.DownloadFormatNotValid
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            DownloadService.RequestDownloadAsync(Request(Guid.NewGuid()), Actor, default)
        );
        Assert.That(Grants, Is.Empty);
    }

    [Test]
    public async Task Only_the_current_published_version_is_given_out_as_the_document_and_any_version_as_history()
    {
        var document = GivenDocument();
        var prepared = GivenVersion(document);
        var foreign = GivenVersion(GivenDocument(DocumentKind.CompletionReport), DocumentVersionState.PublishedReview);

        AssertThrows<UnprocessableEntityException>(
            () => DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default),
            ErrorMessages.NoCurrentDocument
        );
        AssertThrows<UnprocessableEntityException>(
            () =>
                DownloadService.RequestDownloadAsync(
                    Request(document.DocumentId, prepared.DocumentVersionId),
                    Actor,
                    default
                ),
            ErrorMessages.CurrentPublicationRequired
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            DownloadService.RequestDownloadAsync(
                Request(document.DocumentId, foreign.DocumentVersionId),
                Actor,
                default
            )
        );
        await DownloadService.RequestDownloadAsync(
            Request(document.DocumentId, prepared.DocumentVersionId, historical: true),
            Actor,
            default
        );

        Assert.That(Grants.Single().VersionId, Is.EqualTo(prepared.DocumentVersionId));
        Assert.That(Grants.Single().Historical, Is.True);
    }

    [Test]
    public void A_journal_or_a_report_is_not_given_to_the_student_or_the_teacher()
    {
        var (document, _) = GivenCurrentVersion(DocumentVersionState.PublishedReview);

        GivenStudentReader();
        Assert.ThrowsAsync<NotFoundException>(() =>
            DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default)
        );
        GivenTeacherReader();
        Assert.ThrowsAsync<NotFoundException>(() =>
            DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default)
        );
    }

    [Test]
    public async Task The_student_downloads_the_contract_and_a_teacher_does_not()
    {
        var contract = GivenContract();
        GivenStudentReader();

        await DownloadService.RequestDownloadAsync(Request(contract.ContractId), Actor, default);
        var content = await DownloadService.GetContentAsync(School, Grants.Single().Id, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(Grants.Single().FileId, Is.EqualTo(contract.GeneratedFileId));
            Assert.That(Grants.Single().VersionId, Is.Null);
            Assert.That(content.MediaType, Is.EqualTo(MediaTypes.Pdf));
            Assert.That(content.Name, Is.EqualTo($"{contract.ContractId:D}.pdf"));
            Assert.That(
                content.Bytes,
                Is.EqualTo(StoredFiles[Files.Single(file => file.FileId == contract.GeneratedFileId).StorageKey])
            );
        });
        GivenTeacherReader();
        Assert.ThrowsAsync<NotFoundException>(() =>
            DownloadService.RequestDownloadAsync(Request(contract.ContractId), Actor, default)
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            DownloadService.GetContentAsync(School, Grants.Single().Id, Actor, default)
        );
    }

    [Test]
    public async Task A_cancelled_contract_is_given_out_only_as_history()
    {
        var contract = GivenContract(ContractStatus.Cancelled);

        AssertThrows<UnprocessableEntityException>(
            () => DownloadService.RequestDownloadAsync(Request(contract.ContractId), Actor, default),
            ErrorMessages.ContractCancelled
        );
        await DownloadService.RequestDownloadAsync(Request(contract.ContractId, historical: true), Actor, default);
        var content = await DownloadService.GetContentAsync(School, Grants.Single().Id, Actor, default);

        Assert.That(content.Name, Is.EqualTo($"{contract.ContractId:D}-history.pdf"));
    }

    [Test]
    public async Task A_signed_copy_is_a_pdf_of_its_own_contract_and_an_earlier_copy_is_history()
    {
        var contract = GivenContract(ContractStatus.Signed);
        var earlier = GivenSignedCopy(contract, isCurrent: false);
        var current = GivenSignedCopy(contract);
        var foreign = GivenSignedCopy(GivenContract(ContractStatus.Signed));

        Assert.Multiple(() =>
        {
            Assert.ThrowsAsync<NotFoundException>(() =>
                DownloadService.RequestDownloadAsync(Request(contract.ContractId, earlier.SignedCopyId), Actor, default)
            );
            Assert.ThrowsAsync<NotFoundException>(() =>
                DownloadService.RequestDownloadAsync(Request(contract.ContractId, foreign.SignedCopyId), Actor, default)
            );
            Assert.ThrowsAsync<NotFoundException>(() =>
                DownloadService.RequestDownloadAsync(
                    Request(contract.ContractId, current.SignedCopyId, format: "docx"),
                    Actor,
                    default
                )
            );
            Assert.ThrowsAsync<NotFoundException>(() =>
                DownloadService.RequestDownloadAsync(Request(contract.ContractId, Guid.NewGuid()), Actor, default)
            );
        });
        await DownloadService.RequestDownloadAsync(Request(contract.ContractId, current.SignedCopyId), Actor, default);
        await DownloadService.RequestDownloadAsync(
            Request(contract.ContractId, earlier.SignedCopyId, historical: true),
            Actor,
            default
        );

        Assert.That(Grants[0].SignedCopyId, Is.EqualTo(current.SignedCopyId));
        Assert.That(Grants[0].FileId, Is.EqualTo(current.FileId));
        Assert.That(Grants[1].SignedCopyId, Is.EqualTo(earlier.SignedCopyId));
        Assert.That(Grants[1].Historical, Is.True);
    }

    [Test]
    public async Task The_content_is_given_to_the_user_of_the_link_until_it_expires()
    {
        var (document, version) = GivenCurrentVersion(DocumentVersionState.PublishedReview);
        await DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default);
        var grantId = Grants.Single().Id;
        var file = Files.Single(x => x.FileId == version.RenderedFileId);

        var content = await DownloadService.GetContentAsync(School, grantId, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(content.Bytes, Is.EqualTo(StoredFiles[file.StorageKey]));
            Assert.That(content.MediaType, Is.EqualTo(MediaTypes.Pdf));
            Assert.That(content.Name, Is.EqualTo($"{document.DocumentId:D}.pdf"));
            Assert.That(DecisionRequests, Is.Empty);
        });
        var stranger = Actor with { UserId = Guid.NewGuid() };
        Assert.ThrowsAsync<NotFoundException>(() =>
            DownloadService.GetContentAsync(School, grantId, stranger, default)
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            DownloadService.GetContentAsync(School, Guid.NewGuid(), Actor, default)
        );
        Clock.Advance(TimeSpan.FromSeconds(60));
        Assert.ThrowsAsync<NotFoundException>(() => DownloadService.GetContentAsync(School, grantId, Actor, default));
    }

    [Test]
    public async Task A_version_published_as_ready_is_given_out_only_while_its_evidence_is_current()
    {
        var (document, version) = GivenCurrentVersion(DocumentVersionState.PublishedReady);
        await DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default);

        await DownloadService.GetContentAsync(School, Grants.Single().Id, Actor, default);

        Assert.That(DecisionRequests.Single().Request.Purpose, Is.EqualTo(LearningDecisions.CurrentUsePurpose));
        Assert.That(DecisionRequests.Single().Request.DocumentVersionId, Is.EqualTo(version.DocumentVersionId));
        DecisionReply = (operationId, request) =>
            new(operationId, LearningDecisions.Rejected, request.ExpectedDependencyRevision, Clock.GetUtcNow(), "");
        AssertThrows<ConflictException>(
            () => DownloadService.GetContentAsync(School, Grants.Single().Id, Actor, default),
            ErrorMessages.EvidenceNotCurrent
        );
    }

    [Test]
    public async Task A_historical_link_gives_a_version_that_is_no_longer_current_under_a_name_of_its_own()
    {
        var (document, version) = GivenCurrentVersion(DocumentVersionState.PublishedReady);
        await DownloadService.RequestDownloadAsync(
            Request(document.DocumentId, version.DocumentVersionId, historical: true),
            Actor,
            default
        );
        version.MoveTo(DocumentVersionState.Stale);
        document.ClearCurrentVersion();

        var content = await DownloadService.GetContentAsync(School, Grants.Single().Id, Actor, default);

        Assert.That(content.Name, Is.EqualTo($"{document.DocumentId:D}-history.pdf"));
        Assert.That(DecisionRequests, Is.Empty);
    }

    [Test]
    public async Task A_link_stops_working_when_what_it_points_at_is_no_longer_what_was_asked_for()
    {
        var (document, version) = GivenCurrentVersion(DocumentVersionState.PublishedReview);
        await DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default);
        var contract = GivenContract(ContractStatus.Signed);
        var copy = GivenSignedCopy(contract);
        await DownloadService.RequestDownloadAsync(Request(contract.ContractId, copy.SignedCopyId), Actor, default);
        await DownloadService.RequestDownloadAsync(Request(contract.ContractId), Actor, default);

        document.ClearCurrentVersion();
        copy.Supersede();

        AssertThrows<UnprocessableEntityException>(
            () => DownloadService.GetContentAsync(School, Grants[0].Id, Actor, default),
            ErrorMessages.CurrentPublicationRequired
        );
        AssertThrows<ConflictException>(
            () => DownloadService.GetContentAsync(School, Grants[1].Id, Actor, default),
            ErrorMessages.SignedCopyChanged
        );
        contract.Cancel();
        AssertThrows<UnprocessableEntityException>(
            () => DownloadService.GetContentAsync(School, Grants[2].Id, Actor, default),
            ErrorMessages.ContractCancelled
        );
        Files.Single(file => file.FileId == version.RenderedFileId).RecordScan(ScanStatus.Rejected);
        AssertThrows<UnprocessableEntityException>(
            () => DownloadService.GetContentAsync(School, Grants[0].Id, Actor, default),
            ErrorMessages.CleanFileRequired
        );
    }

    [Test]
    public async Task What_changed_while_the_file_was_read_is_noticed_before_the_bytes_are_given_out()
    {
        var (document, _) = GivenCurrentVersion(DocumentVersionState.PublishedReview);
        await DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default);
        var contract = GivenContract();
        await DownloadService.RequestDownloadAsync(Request(contract.ContractId), Actor, default);
        var change = document.ClearCurrentVersion;
        Storage
            .Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Callback(() => change())
            .ReturnsAsync((string key, long _, CancellationToken _) => StoredFiles[key]);

        AssertThrows<ConflictException>(
            () => DownloadService.GetContentAsync(School, Grants[0].Id, Actor, default),
            ErrorMessages.DocumentChanged
        );
        change = contract.Cancel;
        AssertThrows<ConflictException>(
            () => DownloadService.GetContentAsync(School, Grants[1].Id, Actor, default),
            ErrorMessages.ContractChanged
        );
    }

    [Test]
    public async Task A_link_that_expires_while_the_file_is_read_gives_nothing()
    {
        var (document, _) = GivenCurrentVersion(DocumentVersionState.PublishedReview);
        await DownloadService.RequestDownloadAsync(Request(document.DocumentId), Actor, default);
        var patient = Actor with { ValidUntil = Start.AddHours(1) };
        Storage
            .Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Callback(() => Clock.Advance(TimeSpan.FromSeconds(60)))
            .ReturnsAsync((string key, long _, CancellationToken _) => StoredFiles[key]);

        AssertThrows<ServiceUnavailableException>(
            () => DownloadService.GetContentAsync(School, Grants.Single().Id, patient, default),
            ErrorMessages.AdmissionExpired
        );
    }

    private (TrainingDocument Document, DocumentVersion Version) GivenCurrentVersion(DocumentVersionState state)
    {
        var document = GivenDocument();
        var version = GivenVersion(document, state);
        document.SelectVersion(version.DocumentVersionId);
        return (document, version);
    }

    private RequestDownloadCommand Request(
        Guid documentId,
        Guid? versionId = null,
        bool historical = false,
        string format = "pdf"
    )
    {
        return new()
        {
            SchoolId = School,
            DocumentId = documentId,
            VersionId = versionId,
            Historical = historical,
            Format = format,
        };
    }
}
