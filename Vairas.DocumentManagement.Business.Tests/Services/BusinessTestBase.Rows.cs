namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>The rows a test starts with: each method adds what the repositories will find.</summary>
public abstract partial class BusinessTestBase
{
    /// <summary>A stored file with its bytes in the storage, clean unless the test says otherwise.</summary>
    protected FileObject GivenFile(
        FilePurpose purpose,
        ScanStatus scanStatus = ScanStatus.Clean,
        byte[]? content = null,
        string? mediaType = null
    )
    {
        var bytes = content ?? Guid.NewGuid().ToByteArray();
        var fileId = Guid.NewGuid();
        var file = new FileObject
        {
            FileId = fileId,
            SchoolId = School,
            StorageKey = $"{School:D}/{fileId:D}",
            Purpose = purpose,
            Sha256 = DocumentRules.Digest(bytes),
            ByteLength = bytes.LongLength,
            MediaType = mediaType ?? (purpose == FilePurpose.Template ? MediaTypes.Docx : MediaTypes.Pdf),
            ScanStatus = scanStatus,
            UploadedBy = Admin,
            UploadedAt = Clock.GetUtcNow(),
        };
        Files.Add(file);
        StoredFiles[file.StorageKey] = bytes;
        return file;
    }

    protected DocumentTemplate GivenTemplate(DocumentKind kind = DocumentKind.PracticalJournal, string name = "Journal")
    {
        var template = new DocumentTemplate
        {
            TemplateId = Guid.NewGuid(),
            SchoolId = School,
            Kind = kind,
            Name = name,
        };
        Templates.Add(template);
        return template;
    }

    /// <summary>A version of the template over a clean template file; an active one is the active version of it.</summary>
    protected TemplateVersion GivenTemplateVersion(
        DocumentTemplate template,
        TemplateVersionStatus status = TemplateVersionStatus.Draft
    )
    {
        var version = new TemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(),
            SchoolId = School,
            TemplateId = template.TemplateId,
            VersionNo = TemplateVersions.Count(x => x.TemplateId == template.TemplateId) + 1,
            Status = status,
            FileId = GivenFile(FilePurpose.Template).FileId,
            CreatedBy = Admin,
            CreatedAt = Clock.GetUtcNow(),
        };
        TemplateVersions.Add(version);
        if (status == TemplateVersionStatus.Active)
        {
            template.ActiveVersionId = version.TemplateVersionId;
        }
        return version;
    }

    /// <summary>A contract of the enrollment with its rendered PDF and DOCX files.</summary>
    protected TrainingContract GivenContract(
        ContractStatus status = ContractStatus.Generated,
        DateTimeOffset? generatedAt = null,
        Guid? enrollmentId = null
    )
    {
        var pdf = GivenFile(FilePurpose.Rendered);
        var docx = GivenFile(FilePurpose.Rendered, mediaType: MediaTypes.Docx);
        var contract = new TrainingContract
        {
            ContractId = Guid.NewGuid(),
            SchoolId = School,
            EnrollmentId = enrollmentId ?? Enrollment,
            StudentId = Student,
            TemplateVersionId = Guid.NewGuid(),
            GeneratedFileId = pdf.FileId,
            BasisFileId = Guid.NewGuid(),
            BasisSchemaVersion = RenderBasisSchema.Version,
            Status = status,
            GeneratedBy = Admin,
            GeneratedAt = generatedAt ?? Clock.GetUtcNow(),
        };
        Contracts.Add(contract);
        Artifacts.Add(NewArtifact(ArtifactFormats.Pdf, pdf, contractId: contract.ContractId));
        Artifacts.Add(NewArtifact(ArtifactFormats.Docx, docx, contractId: contract.ContractId));
        return contract;
    }

    protected ContractSignedCopy GivenSignedCopy(TrainingContract contract, bool isCurrent = true)
    {
        var copy = new ContractSignedCopy
        {
            SignedCopyId = Guid.NewGuid(),
            SchoolId = School,
            ContractId = contract.ContractId,
            CopyNo = SignedCopies.Count(x => x.ContractId == contract.ContractId) + 1,
            FileId = GivenFile(FilePurpose.SignedCopy).FileId,
            IsCurrent = isCurrent,
            DeclaredSignedAt = Start.AddDays(-1),
            RecordedAt = Clock.GetUtcNow(),
            RecordedBy = Admin,
            Basis = "Signed at the office.",
        };
        SignedCopies.Add(copy);
        return copy;
    }

    protected TrainingDocument GivenDocument(DocumentKind kind = DocumentKind.PracticalJournal)
    {
        var document = new TrainingDocument
        {
            DocumentId = Guid.NewGuid(),
            SchoolId = School,
            EnrollmentId = Enrollment,
            Kind = kind,
        };
        Documents.Add(document);
        return document;
    }

    /// <summary>A version of the document with its rendered PDF and DOCX files.</summary>
    protected DocumentVersion GivenVersion(
        TrainingDocument document,
        DocumentVersionState state = DocumentVersionState.Prepared,
        long dependencyRevision = 3,
        EvidenceStatus evidenceStatus = EvidenceStatus.Ready,
        bool reviewed = false
    )
    {
        var pdf = GivenFile(FilePurpose.Rendered);
        var docx = GivenFile(FilePurpose.Rendered, mediaType: MediaTypes.Docx);
        var version = new DocumentVersion
        {
            DocumentVersionId = Guid.NewGuid(),
            SchoolId = School,
            DocumentId = document.DocumentId,
            EnrollmentId = document.EnrollmentId,
            VersionNo = Versions.Count(x => x.DocumentId == document.DocumentId) + 1,
            TemplateVersionId = Guid.NewGuid(),
            EvidenceSnapshotId = Guid.NewGuid(),
            DependencyRevision = dependencyRevision,
            EvidenceStatus = evidenceStatus,
            RenderedFileId = pdf.FileId,
            BasisFileId = Guid.NewGuid(),
            BasisSchemaVersion = RenderBasisSchema.Version,
            RendererVersion = UnitRendererVersion,
            State = state,
            GeneratedBy = Admin,
            GeneratedAt = Clock.GetUtcNow(),
        };
        Versions.Add(version);
        Artifacts.Add(NewArtifact(ArtifactFormats.Pdf, pdf, versionId: version.DocumentVersionId));
        Artifacts.Add(NewArtifact(ArtifactFormats.Docx, docx, versionId: version.DocumentVersionId));
        if (reviewed)
        {
            Reviews.Add(
                new DocumentReview
                {
                    Id = Guid.NewGuid(),
                    SchoolId = School,
                    DocumentVersionId = version.DocumentVersionId,
                    ActorId = Admin,
                    ReviewedAt = Clock.GetUtcNow(),
                    Reason = Reason,
                }
            );
        }
        return version;
    }

    /// <summary>The dependency revision this service has seen for the enrollment.</summary>
    protected EvidenceCheckpoint GivenCheckpoint(long revision)
    {
        var checkpoint = new EvidenceCheckpoint
        {
            SchoolId = School,
            EnrollmentId = Enrollment,
            DependencyRevision = revision,
            LastChangeId = Guid.NewGuid(),
            ObservedAt = Clock.GetUtcNow(),
        };
        Checkpoints.Add(checkpoint);
        return checkpoint;
    }

    /// <summary>A waiting job with the receipt of the command that asked for it.</summary>
    protected DocumentJob GivenJob(DocumentKind kind, TemplateVersion templateVersion, EvidencePayload? evidence = null)
    {
        var job = new DocumentJob
        {
            Id = Guid.NewGuid(),
            SchoolId = School,
            EnrollmentId = Enrollment,
            ActorId = Admin,
            IdentityId = Identity,
            SessionId = Session,
            TemplateVersionId = templateVersion.TemplateVersionId,
            SnapshotId = evidence?.SnapshotId,
            SourceSnapshotVersion = evidence?.SourceSnapshotVersion ?? "",
            Kind = kind,
            CreatedAt = Clock.GetUtcNow(),
            NextAttemptAt = Clock.GetUtcNow(),
        };
        Jobs.Add(job);
        GivenReceipt(
            job.Id,
            kind == DocumentKind.TrainingContract ? CommandNames.GenerateContract : CommandNames.GenerateDocument(kind)
        );
        return job;
    }

    protected OperationReceipt GivenReceipt(Guid operationId, string commandName)
    {
        var receipt = new OperationReceipt
        {
            CommandId = operationId,
            SchoolId = School,
            ActorId = Admin,
            Operation = commandName,
            RequestDigest = DocumentRules.Digest(commandName + operationId),
            CreatedAt = Clock.GetUtcNow(),
        };
        Receipts.Add(receipt);
        return receipt;
    }

    /// <summary>What Learning Tracking returns as the evidence of the enrollment at the given revision.</summary>
    protected EvidencePayload GivenEvidence(
        DocumentKind kind,
        long revision = 3,
        EvidenceCheck[]? checks = null,
        Guid? preparedBy = null
    )
    {
        var snapshotId = Guid.NewGuid();
        var evidence = new EvidencePayload(
            School,
            Enrollment,
            snapshotId,
            kind.ToString(),
            revision,
            revision,
            nameof(EvidenceStatus.Ready),
            IsCurrent: true,
            SourcesVerified: true,
            DocumentRules.SourceVersion(snapshotId, revision),
            "evidence-v1",
            Clock.GetUtcNow(),
            Rows: [],
            Checks: checks ?? [],
            PreparedBy: preparedBy
        );
        (EvidenceReply, EvidenceRevision) = (evidence, revision);
        return evidence;
    }

    private RenderedArtifact NewArtifact(
        string format,
        FileObject file,
        Guid? contractId = null,
        Guid? versionId = null
    )
    {
        return new()
        {
            Id = Guid.NewGuid(),
            SchoolId = School,
            ContractId = contractId,
            DocumentVersionId = versionId,
            Format = format,
            FileId = file.FileId,
        };
    }
}
