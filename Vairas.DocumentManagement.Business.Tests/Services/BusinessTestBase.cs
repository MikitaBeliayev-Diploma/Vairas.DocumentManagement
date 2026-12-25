namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>
/// Builds the business services with their real authorization rules, command journal, history and file checks over
/// mocked repositories, unit of work and outgoing clients. Nothing here opens a connection. The rows a repository
/// finds are kept in lists; a service adds to them through the mock, as it would add to the database.
/// </summary>
public abstract partial class BusinessTestBase
{
    protected static readonly DateTimeOffset Start = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    protected const string SchoolName = "Synthetic School";
    protected const string LicenceCategory = "B";
    protected const string UnitRendererVersion = "unit-renderer-v1";
    protected const string Reason = "Checked against the paper journal.";
    protected const string PublicOrigin = "https://documents.test";

    protected FakeTimeProvider Clock = null!;
    protected DocumentOptions DocumentSettings = null!;

    protected Guid School;
    protected Guid Enrollment;
    protected Guid Admin;
    protected Guid Student;
    protected Guid Identity;
    protected Guid Session;

    protected Mock<IUnitOfWork> UnitOfWork = null!;
    protected Mock<IUnitOfWorkTransaction> Transaction = null!;
    protected Mock<IDocumentTemplateRepository> TemplateRepository = null!;
    protected Mock<IFileObjectRepository> FileRepository = null!;
    protected Mock<ITrainingContractRepository> ContractRepository = null!;
    protected Mock<ITrainingDocumentRepository> DocumentRepository = null!;
    protected Mock<IRenderedArtifactRepository> ArtifactRepository = null!;
    protected Mock<IDocumentJobRepository> JobRepository = null!;
    protected Mock<IPublicationDecisionRepository> PublicationRepository = null!;
    protected Mock<IDownloadGrantRepository> GrantRepository = null!;
    protected Mock<IEvidenceCheckpointRepository> CheckpointRepository = null!;
    protected Mock<IOperationReceiptRepository> ReceiptRepository = null!;
    protected Mock<IStateEventRepository> EventRepository = null!;
    protected Mock<IInboxMessageRepository> InboxRepository = null!;
    protected Mock<ISchoolAuthorityClient> Schools = null!;
    protected Mock<IActorAdmissionClient> Admissions = null!;
    protected Mock<IUserProfileClient> Profiles = null!;
    protected Mock<ILearningEvidenceClient> Learning = null!;
    protected Mock<IFileStorage> Storage = null!;
    protected Mock<IFileScanner> Scanner = null!;
    protected Mock<IDocumentRenderer> Renderer = null!;

    protected DocumentAuthorizationService Authorization = null!;
    protected DocumentCommandJournal Journal = null!;
    protected DocumentAuditService Audit = null!;
    protected FileContentService Content = null!;
    protected OwnerDecisionService OwnerDecisions = null!;
    protected EvidenceInvalidationService Invalidation = null!;
    protected GeneratedDocumentRecorder Recorder = null!;
    protected DocumentTemplateService TemplateService = null!;
    protected DocumentFileService FileService = null!;
    protected TrainingContractService ContractService = null!;
    protected DocumentGenerationService GenerationService = null!;
    protected GenerationJobProcessor JobProcessor = null!;
    protected TrainingDocumentService DocumentService = null!;
    protected DocumentPublicationService PublicationService = null!;
    protected DocumentDownloadService DownloadService = null!;

    // The rows the repositories find. A service adds to them through the mocks.
    protected List<DocumentTemplate> Templates = null!;
    protected List<TemplateVersion> TemplateVersions = null!;
    protected List<FileObject> Files = null!;
    protected List<TrainingContract> Contracts = null!;
    protected List<ContractSignedCopy> SignedCopies = null!;
    protected List<TrainingDocument> Documents = null!;
    protected List<DocumentVersion> Versions = null!;
    protected List<DocumentReview> Reviews = null!;
    protected List<RenderedArtifact> Artifacts = null!;
    protected List<DocumentJob> Jobs = null!;
    protected List<PublicationDecision> Publications = null!;
    protected List<DownloadGrant> Grants = null!;
    protected List<EvidenceCheckpoint> Checkpoints = null!;
    protected List<OperationReceipt> Receipts = null!;
    protected List<OperationOutcome> Outcomes = null!;
    protected List<StateEvent> Events = null!;
    protected List<InboxMessage> Inbox = null!;

    /// <summary>The bytes the file storage holds, by storage key.</summary>
    protected Dictionary<string, byte[]> StoredFiles = null!;

    // What the services asked the unit of work and the other services, in call order.
    protected List<(Guid SchoolId, bool Write)> Transactions = null!;
    protected List<DocumentActor> AdmissionRequests = null!;
    protected List<(Guid OperationId, OwnerDecisionRequest Request)> DecisionRequests = null!;
    protected List<RenderBasis> RenderedBases = null!;
    protected List<(IReadOnlyCollection<Guid> VersionIds, bool EveryDocumentEvent)> HistoryQueries = null!;

    /// <summary>Changes what School Management answers; by default the user is an administrator of the school.</summary>
    protected Func<DocumentAuthority, DocumentAuthority> AuthorityReply = null!;

    /// <summary>What Learning Tracking decides about a version; by default it accepts the revision it was asked about.</summary>
    protected Func<Guid, OwnerDecisionRequest, OwnerDecision> DecisionReply = null!;

    /// <summary>The evidence Learning Tracking returns and the dependency revision it reports as current.</summary>
    protected EvidencePayload? EvidenceReply;
    protected long EvidenceRevision;
    protected long ProfileRevision;
    protected ScanStatus ScanVerdict;

    /// <summary>The administrator with a session that is trusted for one more minute.</summary>
    protected DocumentActor Actor =>
        new(Identity, Session, Admin, null, null, Clock.GetUtcNow().AddMinutes(1), "unit-correlation");

    [SetUp]
    public void CreateServices()
    {
        Clock = new FakeTimeProvider(Start);
        DocumentSettings = new DocumentOptions { PublicOrigin = PublicOrigin + "/" };
        (School, Enrollment, Admin, Student) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        (Identity, Session) = (Guid.NewGuid(), Guid.NewGuid());
        (Templates, TemplateVersions, Files, Contracts, SignedCopies) = ([], [], [], [], []);
        (Documents, Versions, Reviews, Artifacts, Jobs, Publications) = ([], [], [], [], [], []);
        (Grants, Checkpoints, Receipts, Outcomes, Events, Inbox) = ([], [], [], [], [], []);
        (StoredFiles, Transactions, AdmissionRequests, DecisionRequests) = ([], [], [], []);
        (RenderedBases, HistoryQueries) = ([], []);
        AuthorityReply = reply => reply;
        DecisionReply = (operationId, request) =>
            new(
                operationId,
                LearningDecisions.Accepted,
                request.ExpectedDependencyRevision,
                Clock.GetUtcNow(),
                "Evidence is current."
            );
        (EvidenceReply, EvidenceRevision, ProfileRevision, ScanVerdict) = (null, 3, 7, ScanStatus.Clean);

        SetupUnitOfWork();
        SetupTemplateRows();
        SetupFileRows();
        SetupContractRows();
        SetupDocumentRows();
        SetupArtifactRows();
        SetupOperationRows();
        SetupHistoryRows();
        SetupOtherServices();
        SetupFileHandling();
        CreateBusinessServices();
    }

    protected void GivenAuthority(Func<DocumentAuthority, DocumentAuthority> reply)
    {
        AuthorityReply = reply;
    }

    /// <summary>The user is the student of the enrollment and not an administrator.</summary>
    protected void GivenStudentReader()
    {
        GivenAuthority(reply => reply with { Administrator = false, Self = true });
    }

    /// <summary>The user is the teacher assigned to the enrollment and not an administrator.</summary>
    protected void GivenTeacherReader()
    {
        GivenAuthority(reply => reply with { Administrator = false, AssignedTeacher = true });
    }

    protected void VerifyCommitted(Times times)
    {
        Transaction.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), times);
    }

    protected static void AssertThrows<TException>(AsyncTestDelegate action, string message)
        where TException : Exception
    {
        var exception = Assert.ThrowsAsync<TException>(action);
        Assert.That(exception!.Message, Is.EqualTo(message));
    }

    private void SetupUnitOfWork()
    {
        Transaction = new();
        UnitOfWork = new();
        UnitOfWork
            .Setup(x => x.BeginTransactionAsync(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback((Guid schoolId, bool write, CancellationToken _) => Transactions.Add((schoolId, write)))
            .ReturnsAsync(Transaction.Object);
    }

    private void SetupTemplateRows()
    {
        TemplateRepository = new();
        TemplateRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid templateId, CancellationToken _) =>
                    Templates.SingleOrDefault(x => x.SchoolId == schoolId && x.TemplateId == templateId)
            );
        TemplateRepository
            .Setup(x => x.ListAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, CancellationToken _) => Templates.Where(x => x.SchoolId == schoolId).ToArray()
            );
        TemplateRepository
            .Setup(x =>
                x.ListActiveAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<DocumentKind>(),
                    It.IsAny<Guid?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (Guid schoolId, DocumentKind kind, Guid? templateId, CancellationToken _) =>
                    Templates
                        .Where(x =>
                            x.SchoolId == schoolId
                            && x.Kind == kind
                            && x.ActiveVersionId != null
                            && (templateId == null || x.TemplateId == templateId)
                        )
                        .ToArray()
            );
        TemplateRepository
            .Setup(x => x.FindVersionAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid versionId, CancellationToken _) =>
                    TemplateVersions.SingleOrDefault(x => x.SchoolId == schoolId && x.TemplateVersionId == versionId)
            );
        TemplateRepository
            .Setup(x => x.ListVersionsAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid templateId, CancellationToken _) =>
                    TemplateVersions.Where(x => x.SchoolId == schoolId && x.TemplateId == templateId).ToArray()
            );
        TemplateRepository.Setup(x => x.Add(Capture.In(Templates)));
        TemplateRepository.Setup(x => x.AddVersion(Capture.In(TemplateVersions)));
    }

    private void SetupFileRows()
    {
        FileRepository = new();
        FileRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid fileId, CancellationToken _) =>
                    Files.SingleOrDefault(x => x.SchoolId == schoolId && x.FileId == fileId)
            );
        FileRepository.Setup(x => x.Add(Capture.In(Files)));
    }

    private void SetupContractRows()
    {
        ContractRepository = new();
        ContractRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid contractId, CancellationToken _) =>
                    Contracts.SingleOrDefault(x => x.SchoolId == schoolId && x.ContractId == contractId)
            );
        ContractRepository
            .Setup(x => x.ListByEnrollmentAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid enrollmentId, CancellationToken _) =>
                    Contracts.Where(x => x.SchoolId == schoolId && x.EnrollmentId == enrollmentId).ToArray()
            );
        ContractRepository
            .Setup(x => x.FindSignedCopyAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid signedCopyId, CancellationToken _) =>
                    SignedCopies.SingleOrDefault(x => x.SchoolId == schoolId && x.SignedCopyId == signedCopyId)
            );
        ContractRepository
            .Setup(x => x.ListSignedCopiesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid contractId, CancellationToken _) =>
                    SignedCopies.Where(x => x.SchoolId == schoolId && x.ContractId == contractId).ToArray()
            );
        ContractRepository.Setup(x => x.Add(Capture.In(Contracts)));
        ContractRepository.Setup(x => x.AddSignedCopy(Capture.In(SignedCopies)));
    }

    private void SetupDocumentRows()
    {
        DocumentRepository = new();
        DocumentRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid documentId, CancellationToken _) =>
                    Documents.SingleOrDefault(x => x.SchoolId == schoolId && x.DocumentId == documentId)
            );
        DocumentRepository
            .Setup(x =>
                x.FindByKindAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<DocumentKind>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (Guid schoolId, Guid enrollmentId, DocumentKind kind, CancellationToken _) =>
                    Documents.SingleOrDefault(x =>
                        x.SchoolId == schoolId && x.EnrollmentId == enrollmentId && x.Kind == kind
                    )
            );
        DocumentRepository
            .Setup(x => x.ListByEnrollmentAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid enrollmentId, CancellationToken _) =>
                    Documents.Where(x => x.SchoolId == schoolId && x.EnrollmentId == enrollmentId).ToArray()
            );
        DocumentRepository
            .Setup(x => x.FindVersionAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid versionId, CancellationToken _) =>
                    Versions.SingleOrDefault(x => x.SchoolId == schoolId && x.DocumentVersionId == versionId)
            );
        DocumentRepository
            .Setup(x => x.ListVersionsAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid documentId, CancellationToken _) =>
                    Versions.Where(x => x.SchoolId == schoolId && x.DocumentId == documentId).ToArray()
            );
        DocumentRepository
            .Setup(x =>
                x.ListVersionsBeforeRevisionAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<long>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (Guid schoolId, Guid documentId, long revision, CancellationToken _) =>
                    Versions
                        .Where(x =>
                            x.SchoolId == schoolId && x.DocumentId == documentId && x.DependencyRevision < revision
                        )
                        .ToArray()
            );
        DocumentRepository
            .Setup(x => x.IsReviewedAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid versionId, CancellationToken _) =>
                    Reviews.Any(x => x.SchoolId == schoolId && x.DocumentVersionId == versionId)
            );
        DocumentRepository.Setup(x => x.Add(Capture.In(Documents)));
        DocumentRepository.Setup(x => x.AddVersion(Capture.In(Versions)));
        DocumentRepository.Setup(x => x.AddReview(Capture.In(Reviews)));
    }

    private void SetupArtifactRows()
    {
        ArtifactRepository = new();
        ArtifactRepository
            .Setup(x => x.ListByVersionAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid versionId, CancellationToken _) =>
                    Artifacts.Where(x => x.SchoolId == schoolId && x.DocumentVersionId == versionId).ToArray()
            );
        ArtifactRepository
            .Setup(x =>
                x.FindByVersionAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (Guid schoolId, Guid versionId, string format, CancellationToken _) =>
                    Artifacts.SingleOrDefault(x =>
                        x.SchoolId == schoolId && x.DocumentVersionId == versionId && x.Format == format
                    )
            );
        ArtifactRepository
            .Setup(x =>
                x.FindByContractAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (Guid schoolId, Guid contractId, string format, CancellationToken _) =>
                    Artifacts.SingleOrDefault(x =>
                        x.SchoolId == schoolId && x.ContractId == contractId && x.Format == format
                    )
            );
        ArtifactRepository.Setup(x => x.Add(Capture.In(Artifacts)));
    }

    private void SetupOperationRows()
    {
        JobRepository = new();
        JobRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid jobId, CancellationToken _) =>
                    Jobs.SingleOrDefault(x => x.SchoolId == schoolId && x.Id == jobId)
            );
        JobRepository.Setup(x => x.Add(Capture.In(Jobs)));

        PublicationRepository = new();
        PublicationRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid operationId, CancellationToken _) =>
                    Publications.SingleOrDefault(x => x.SchoolId == schoolId && x.Id == operationId)
            );
        PublicationRepository.Setup(x => x.Add(Capture.In(Publications)));

        GrantRepository = new();
        GrantRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid grantId, CancellationToken _) =>
                    Grants.SingleOrDefault(x => x.SchoolId == schoolId && x.Id == grantId)
            );
        GrantRepository.Setup(x => x.Add(Capture.In(Grants)));

        CheckpointRepository = new();
        CheckpointRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid enrollmentId, CancellationToken _) =>
                    Checkpoints.SingleOrDefault(x => x.SchoolId == schoolId && x.EnrollmentId == enrollmentId)
            );
        CheckpointRepository.Setup(x => x.Add(Capture.In(Checkpoints)));

        ReceiptRepository = new();
        ReceiptRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid operationId, CancellationToken _) =>
                    Receipts.SingleOrDefault(x => x.SchoolId == schoolId && x.CommandId == operationId)
            );
        ReceiptRepository
            .Setup(x => x.FindOutcomeAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid operationId, CancellationToken _) =>
                    Outcomes.SingleOrDefault(x => x.SchoolId == schoolId && x.Id == operationId)
            );
        ReceiptRepository.Setup(x => x.Add(Capture.In(Receipts)));
        ReceiptRepository.Setup(x => x.AddOutcome(Capture.In(Outcomes)));

        InboxRepository = new();
        InboxRepository
            .Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid eventId, CancellationToken _) =>
                    Inbox.SingleOrDefault(x => x.SchoolId == schoolId && x.Id == eventId)
            );
        InboxRepository.Setup(x => x.Add(Capture.In(Inbox)));
    }

    private void SetupHistoryRows()
    {
        EventRepository = new();
        EventRepository
            .Setup(x => x.ListByContractAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid schoolId, Guid contractId, CancellationToken _) =>
                    Events.Where(x => x.SchoolId == schoolId && x.ContractId == contractId).ToArray()
            );
        EventRepository
            .Setup(x =>
                x.ListByDocumentAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<IReadOnlyCollection<Guid>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (
                    Guid schoolId,
                    Guid documentId,
                    IReadOnlyCollection<Guid> versionIds,
                    bool everyDocumentEvent,
                    CancellationToken _
                ) =>
                {
                    HistoryQueries.Add((versionIds, everyDocumentEvent));
                    return Events
                        .Where(x =>
                            x.SchoolId == schoolId
                            && (
                                x.DocumentId == documentId
                                || x.DocumentVersionId is Guid versionId && versionIds.Contains(versionId)
                            )
                        )
                        .ToArray();
                }
            );
        EventRepository.Setup(x => x.Add(Capture.In(Events)));
    }

    private void SetupOtherServices()
    {
        Schools = new();
        Schools
            .Setup(x =>
                x.GetAuthorityAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid?>(),
                    It.IsAny<DocumentActor>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (Guid schoolId, Guid? enrollmentId, DocumentActor actor, CancellationToken _) =>
                    AuthorityReply(
                        new DocumentAuthority(
                            schoolId,
                            actor.UserId,
                            enrollmentId,
                            enrollmentId is null ? null : Student,
                            SchoolName,
                            LicenceCategory,
                            "Active",
                            SchoolRevision: 11,
                            EnrollmentRevision: 5,
                            Administrator: true,
                            Self: false,
                            AssignedTeacher: false,
                            Clock.GetUtcNow().AddMinutes(1)
                        )
                    )
            );

        Admissions = new();
        Admissions
            .Setup(x => x.ReadmitAsync(It.IsAny<DocumentActor>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (DocumentActor actor, CancellationToken _) =>
                {
                    AdmissionRequests.Add(actor);
                    return actor with { ValidUntil = Clock.GetUtcNow().AddMinutes(1) };
                }
            );

        Profiles = new();
        Profiles
            .Setup(x => x.GetStudentProfileAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (Guid studentId, CancellationToken _) =>
                    new DocumentProfile(studentId, "Ona", "Onaitė", ProfileRevision)
            );

        Learning = new();
        Learning
            .Setup(x =>
                x.GetEvidenceAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<DocumentActor>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(() => EvidenceReply ?? throw new NotFoundException());
        Learning
            .Setup(x => x.GetRevisionAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => EvidenceRevision);
        Learning
            .Setup(x =>
                x.DecideAsync(It.IsAny<Guid>(), It.IsAny<OwnerDecisionRequest>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                (Guid operationId, OwnerDecisionRequest request, CancellationToken _) =>
                {
                    DecisionRequests.Add((operationId, request));
                    return DecisionReply(operationId, request);
                }
            );
    }

    private void SetupFileHandling()
    {
        Storage = new();
        Storage
            .Setup(x =>
                x.PutAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Callback((string key, byte[] bytes, string _, CancellationToken _) => StoredFiles[key] = bytes)
            .Returns(Task.CompletedTask);
        Storage
            .Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, long _, CancellationToken _) => StoredFiles[key]);

        Scanner = new();
        Scanner
            .Setup(x => x.ScanAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ScanVerdict);

        Renderer = new();
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                (byte[] _, RenderBasis basis, CancellationToken _) =>
                {
                    RenderedBases.Add(basis);
                    return new RenderOutput(
                        "rendered-docx"u8.ToArray(),
                        "%PDF-rendered"u8.ToArray(),
                        UnitRendererVersion
                    );
                }
            );
    }

    private void CreateBusinessServices()
    {
        Authorization = new(Schools.Object, Admissions.Object, Clock);
        Journal = new(UnitOfWork.Object, ReceiptRepository.Object, Authorization, Clock);
        Audit = new(UnitOfWork.Object, EventRepository.Object, Clock);
        Content = new(UnitOfWork.Object, FileRepository.Object, Storage.Object, Scanner.Object, Clock);
        OwnerDecisions = new(
            UnitOfWork.Object,
            DocumentRepository.Object,
            ArtifactRepository.Object,
            FileRepository.Object,
            Learning.Object
        );
        Invalidation = new(
            UnitOfWork.Object,
            CheckpointRepository.Object,
            DocumentRepository.Object,
            InboxRepository.Object,
            Journal,
            Audit,
            Learning.Object,
            Clock
        );
        Recorder = new(
            UnitOfWork.Object,
            ContractRepository.Object,
            DocumentRepository.Object,
            ArtifactRepository.Object,
            CheckpointRepository.Object,
            Invalidation,
            Audit,
            Clock
        );
        TemplateService = new(
            UnitOfWork.Object,
            TemplateRepository.Object,
            FileRepository.Object,
            Authorization,
            Journal,
            Audit,
            Content,
            Renderer.Object,
            Clock
        );
        FileService = new(
            UnitOfWork.Object,
            FileRepository.Object,
            Authorization,
            Journal,
            Content,
            Renderer.Object,
            DocumentSettings
        );
        ContractService = new(
            UnitOfWork.Object,
            ContractRepository.Object,
            FileRepository.Object,
            EventRepository.Object,
            Authorization,
            Journal,
            Audit,
            Clock
        );
        GenerationService = new(
            UnitOfWork.Object,
            TemplateRepository.Object,
            ContractRepository.Object,
            DocumentRepository.Object,
            JobRepository.Object,
            Authorization,
            Journal,
            Learning.Object,
            Clock
        );
        JobProcessor = new(
            UnitOfWork.Object,
            JobRepository.Object,
            TemplateRepository.Object,
            FileRepository.Object,
            ReceiptRepository.Object,
            Authorization,
            Profiles.Object,
            Learning.Object,
            Content,
            Renderer.Object,
            Recorder,
            Clock
        );
        DocumentService = new(
            UnitOfWork.Object,
            DocumentRepository.Object,
            CheckpointRepository.Object,
            EventRepository.Object,
            Authorization,
            Journal,
            Audit,
            OwnerDecisions,
            Clock
        );
        PublicationService = new(
            UnitOfWork.Object,
            DocumentRepository.Object,
            PublicationRepository.Object,
            ReceiptRepository.Object,
            CheckpointRepository.Object,
            Authorization,
            Journal,
            Audit,
            OwnerDecisions,
            Learning.Object,
            Clock
        );
        DownloadService = new(
            UnitOfWork.Object,
            DocumentRepository.Object,
            ContractRepository.Object,
            ArtifactRepository.Object,
            GrantRepository.Object,
            FileRepository.Object,
            Authorization,
            OwnerDecisions,
            Content,
            DocumentSettings,
            Clock
        );
    }
}
