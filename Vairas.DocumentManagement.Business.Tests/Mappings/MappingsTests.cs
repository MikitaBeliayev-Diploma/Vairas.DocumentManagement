namespace Vairas.DocumentManagement.Business.Tests.Mappings;

/// <summary>What the services return is built from the stored rows field by field, in a fixed order.</summary>
[TestFixture, Category("Unit")]
public sealed class MappingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid School = Guid.NewGuid();

    [Test]
    public void A_template_lists_its_versions_by_number()
    {
        var template = new DocumentTemplate
        {
            TemplateId = Guid.NewGuid(),
            SchoolId = School,
            Kind = DocumentKind.CompletionReport,
            Name = "Report",
            Revision = 4,
        };
        var second = Version(template, 2, TemplateVersionStatus.Active);
        var first = Version(template, 1, TemplateVersionStatus.Archived);
        template.ActiveVersionId = second.TemplateVersionId;

        var dto = template.ToDto([second, first]);

        Assert.Multiple(() =>
        {
            Assert.That(dto.TemplateId, Is.EqualTo(template.TemplateId));
            Assert.That(dto.SchoolId, Is.EqualTo(School));
            Assert.That(dto.Kind, Is.EqualTo(DocumentKind.CompletionReport));
            Assert.That(dto.Name, Is.EqualTo("Report"));
            Assert.That(dto.ActiveVersionId, Is.EqualTo(second.TemplateVersionId));
            Assert.That(dto.Revision, Is.EqualTo(4));
            Assert.That(
                dto.Versions,
                Is.EqualTo(
                    new[]
                    {
                        new TemplateVersionDto(
                            first.TemplateVersionId,
                            1,
                            TemplateVersionStatus.Archived,
                            first.FileId
                        ),
                        new TemplateVersionDto(
                            second.TemplateVersionId,
                            2,
                            TemplateVersionStatus.Active,
                            second.FileId
                        ),
                    }
                )
            );
        });
    }

    [Test]
    public void A_contract_lists_its_signed_copies_by_number()
    {
        var contract = new TrainingContract
        {
            ContractId = Guid.NewGuid(),
            SchoolId = School,
            EnrollmentId = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            TemplateVersionId = Guid.NewGuid(),
            GeneratedFileId = Guid.NewGuid(),
            BasisFileId = Guid.NewGuid(),
            GeneratedBy = Guid.NewGuid(),
            ReplacesContractId = Guid.NewGuid(),
            Status = ContractStatus.Signed,
            Revision = 3,
        };
        var second = Copy(contract, 2, isCurrent: true);
        var first = Copy(contract, 1, isCurrent: false);

        var dto = contract.ToDto([second, first]);

        Assert.Multiple(() =>
        {
            Assert.That(dto.ContractId, Is.EqualTo(contract.ContractId));
            Assert.That(dto.EnrollmentId, Is.EqualTo(contract.EnrollmentId));
            Assert.That(dto.StudentId, Is.EqualTo(contract.StudentId));
            Assert.That(dto.TemplateVersionId, Is.EqualTo(contract.TemplateVersionId));
            Assert.That(dto.Status, Is.EqualTo(ContractStatus.Signed));
            Assert.That(dto.Revision, Is.EqualTo(3));
            Assert.That(dto.ReplacesContractId, Is.EqualTo(contract.ReplacesContractId));
            Assert.That(
                dto.SignedCopies,
                Is.EqualTo(
                    new[]
                    {
                        new SignedCopyDto(first.SignedCopyId, 1, first.FileId, false, Now.AddDays(-1), Now, "Basis 1"),
                        new SignedCopyDto(second.SignedCopyId, 2, second.FileId, true, Now.AddDays(-1), Now, "Basis 2"),
                    }
                )
            );
        });
    }

    [Test]
    public void A_job_reports_readiness_only_for_a_version_published_as_ready()
    {
        var job = new DocumentJob
        {
            Id = Guid.NewGuid(),
            SchoolId = School,
            EnrollmentId = Guid.NewGuid(),
            ActorId = Guid.NewGuid(),
            IdentityId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
            TemplateVersionId = Guid.NewGuid(),
            Status = JobStatus.Completed,
            DocumentId = Guid.NewGuid(),
            SourceSnapshotVersion = "evidence-1",
            MissingItemsJson = """["JOURNAL/Student: Pending."]""",
            ErrorCode = "NOT_FOUND",
        };
        var version = NewDocumentVersion(DocumentVersionState.PublishedReview);

        var waiting = job.ToDto(version: null);
        var review = job.ToDto(version);
        version.MoveTo(DocumentVersionState.PublishedReady);
        var ready = job.ToDto(version);

        Assert.Multiple(() =>
        {
            Assert.That(waiting.JobId, Is.EqualTo(job.Id));
            Assert.That(waiting.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(waiting.DocumentId, Is.EqualTo(job.DocumentId));
            Assert.That(waiting.Ready, Is.False);
            Assert.That(waiting.MissingItems, Is.EqualTo(new[] { "JOURNAL/Student: Pending." }));
            Assert.That(waiting.SourceSnapshotVersion, Is.EqualTo("evidence-1"));
            Assert.That(waiting.DocumentState, Is.Null);
            Assert.That(waiting.ErrorCode, Is.EqualTo("NOT_FOUND"));
            Assert.That(review.Ready, Is.False);
            Assert.That(review.DocumentState, Is.EqualTo(DocumentVersionState.PublishedReview));
            Assert.That(ready.Ready, Is.True);
            Assert.That(ready.DocumentState, Is.EqualTo(DocumentVersionState.PublishedReady));
        });
    }

    [Test]
    public void A_document_and_its_version_keep_their_fields()
    {
        var version = NewDocumentVersion(DocumentVersionState.Stale);
        var document = new TrainingDocument
        {
            DocumentId = version.DocumentId,
            SchoolId = School,
            EnrollmentId = version.EnrollmentId,
            Kind = DocumentKind.PracticalJournal,
            Revision = 6,
            CurrentVersionId = version.DocumentVersionId,
        };

        var versionDto = version.ToDto(reviewed: true);
        var dto = document.ToDto([versionDto]);

        Assert.Multiple(() =>
        {
            Assert.That(
                versionDto,
                Is.EqualTo(
                    new DocumentVersionDto(
                        version.DocumentVersionId,
                        3,
                        DocumentVersionState.Stale,
                        1,
                        version.EvidenceSnapshotId,
                        8,
                        EvidenceStatus.Incomplete,
                        version.TemplateVersionId,
                        true
                    )
                )
            );
            Assert.That(dto.DocumentId, Is.EqualTo(document.DocumentId));
            Assert.That(dto.EnrollmentId, Is.EqualTo(document.EnrollmentId));
            Assert.That(dto.Kind, Is.EqualTo(DocumentKind.PracticalJournal));
            Assert.That(dto.Revision, Is.EqualTo(6));
            Assert.That(dto.CurrentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(dto.Versions, Is.EqualTo(new[] { versionDto }));
        });
    }

    [Test]
    public void The_history_is_ordered_by_time_and_then_by_the_id_of_the_line()
    {
        var late = Line(Now.AddSeconds(1), Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var second = Line(Now, Guid.Parse("00000000-0000-0000-0000-000000000003"));
        var first = Line(Now, Guid.Parse("00000000-0000-0000-0000-000000000002"));

        var history = new[] { late, second, first }.ToHistory();

        Assert.That(
            history.Select(entry => entry.EventId),
            Is.EqualTo(new[] { first.EventId, second.EventId, late.EventId })
        );
        Assert.That(
            history[0],
            Is.EqualTo(
                new HistoryEntryDto(
                    first.EventId,
                    "Withdrawn",
                    4,
                    "Prepared",
                    "Withdrawn",
                    first.ActorId,
                    Now,
                    "Reason"
                )
            )
        );
    }

    [Test]
    public void A_file_is_shown_by_its_scan_status_checksum_and_size()
    {
        var file = new FileObject
        {
            FileId = Guid.NewGuid(),
            SchoolId = School,
            UploadedBy = Guid.NewGuid(),
            ScanStatus = ScanStatus.Rejected,
            Sha256 = "abc",
            ByteLength = 12,
        };

        Assert.That(file.ToDto(), Is.EqualTo(new FileDto(file.FileId, ScanStatus.Rejected, "abc", 12)));
    }

    private static TemplateVersion Version(DocumentTemplate template, int versionNo, TemplateVersionStatus status)
    {
        return new()
        {
            TemplateVersionId = Guid.NewGuid(),
            SchoolId = School,
            TemplateId = template.TemplateId,
            VersionNo = versionNo,
            Status = status,
            FileId = Guid.NewGuid(),
            CreatedBy = Guid.NewGuid(),
        };
    }

    private static ContractSignedCopy Copy(TrainingContract contract, int copyNo, bool isCurrent)
    {
        return new()
        {
            SignedCopyId = Guid.NewGuid(),
            SchoolId = School,
            ContractId = contract.ContractId,
            CopyNo = copyNo,
            FileId = Guid.NewGuid(),
            IsCurrent = isCurrent,
            DeclaredSignedAt = Now.AddDays(-1),
            RecordedAt = Now,
            RecordedBy = Guid.NewGuid(),
            Basis = $"Basis {copyNo}",
        };
    }

    private static DocumentVersion NewDocumentVersion(DocumentVersionState state)
    {
        return new()
        {
            DocumentVersionId = Guid.NewGuid(),
            SchoolId = School,
            DocumentId = Guid.NewGuid(),
            EnrollmentId = Guid.NewGuid(),
            VersionNo = 3,
            TemplateVersionId = Guid.NewGuid(),
            EvidenceSnapshotId = Guid.NewGuid(),
            DependencyRevision = 8,
            EvidenceStatus = EvidenceStatus.Incomplete,
            RenderedFileId = Guid.NewGuid(),
            BasisFileId = Guid.NewGuid(),
            State = state,
            GeneratedBy = Guid.NewGuid(),
        };
    }

    private static StateEvent Line(DateTimeOffset occurredAt, Guid eventId)
    {
        return new()
        {
            EventId = eventId,
            SchoolId = School,
            Action = "Withdrawn",
            SequenceNo = 4,
            FromState = "Prepared",
            ToState = "Withdrawn",
            ActorId = Guid.NewGuid(),
            CommandId = Guid.NewGuid(),
            OccurredAt = occurredAt,
            Reason = "Reason",
        };
    }
}
