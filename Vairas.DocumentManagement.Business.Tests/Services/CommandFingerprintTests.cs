namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>The fingerprint of a command: the same intent gives the same value, any other intent another one.</summary>
[TestFixture, Category("Unit")]
public sealed class CommandFingerprintTests
{
    private static readonly Guid School = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid Target = Guid.NewGuid();
    private static readonly Guid Version = Guid.NewGuid();

    [Test]
    public void The_key_and_the_school_are_not_part_of_the_intent()
    {
        var command = Create();

        var again = CommandFingerprint.Compute(
            command with
            {
                OperationId = Guid.NewGuid(),
                SchoolId = Guid.NewGuid(),
            },
            User
        );

        Assert.That(again, Is.EqualTo(CommandFingerprint.Compute(command, User)));
        Assert.That(again, Has.Length.EqualTo(64));
    }

    [Test]
    public void Another_user_or_another_field_gives_another_fingerprint()
    {
        var command = Create();
        var fingerprint = CommandFingerprint.Compute(command, User);

        Assert.Multiple(() =>
        {
            Assert.That(CommandFingerprint.Compute(command, Guid.NewGuid()), Is.Not.EqualTo(fingerprint));
            Assert.That(CommandFingerprint.Compute(command with { Name = "Other" }, User), Is.Not.EqualTo(fingerprint));
            Assert.That(
                CommandFingerprint.Compute(command with { Kind = "CompletionReport" }, User),
                Is.Not.EqualTo(fingerprint)
            );
        });
    }

    [Test]
    public void Every_command_has_a_fingerprint_of_its_own()
    {
        var rename = new RenameTemplateCommand
        {
            SchoolId = School,
            TemplateId = Target,
            OperationId = Guid.NewGuid(),
            Name = "Journal",
            ExpectedRevision = 1,
        };
        var addVersion = new AddTemplateVersionCommand
        {
            SchoolId = School,
            TemplateId = Target,
            OperationId = Guid.NewGuid(),
            FileId = Version,
            ExpectedRevision = 1,
        };
        var changeTemplate = new ChangeTemplateVersionCommand
        {
            SchoolId = School,
            TemplateId = Target,
            VersionId = Version,
            OperationId = Guid.NewGuid(),
            ExpectedRevision = 1,
            Reason = "Reason",
        };
        var upload = new UploadFileCommand
        {
            SchoolId = School,
            OperationId = Guid.NewGuid(),
            Purpose = "Template",
            Content = [1, 2, 3],
        };
        var contract = new GenerateContractCommand
        {
            SchoolId = School,
            OperationId = Guid.NewGuid(),
            EnrollmentId = Target,
            TemplateId = Version,
            ReplacesContractId = null,
        };
        var document = new GenerateTrainingDocumentCommand
        {
            SchoolId = School,
            EnrollmentId = Target,
            OperationId = Guid.NewGuid(),
            Kind = DocumentKind.PracticalJournal,
            SourceSnapshotVersion = "evidence-1",
            TemplateId = null,
        };
        var attach = new AttachSignedCopyCommand
        {
            SchoolId = School,
            ContractId = Target,
            OperationId = Guid.NewGuid(),
            FileId = Version,
            ExpectedRevision = 1,
            DeclaredSignedAt = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero),
            Basis = "Basis",
        };
        var cancel = new CancelContractCommand
        {
            SchoolId = School,
            ContractId = Target,
            OperationId = Guid.NewGuid(),
            ExpectedRevision = 1,
            Reason = "Reason",
        };
        var changeDocument = new ChangeDocumentVersionCommand
        {
            SchoolId = School,
            DocumentId = Target,
            VersionId = Version,
            OperationId = Guid.NewGuid(),
            ExpectedRevision = 1,
            ExpectedVersionRevision = 1,
            Reason = "Reason",
        };
        var publish = new PublishVersionCommand
        {
            SchoolId = School,
            DocumentId = Target,
            VersionId = Version,
            OperationId = Guid.NewGuid(),
            ExpectedRevision = 1,
            ExpectedVersionRevision = 1,
            Mode = PublicationModes.Ready,
            Reason = "Reason",
        };

        string[] fingerprints =
        [
            CommandFingerprint.Compute(Create(), User),
            CommandFingerprint.Compute(rename, User),
            CommandFingerprint.Compute(rename with { ExpectedRevision = 2 }, User),
            CommandFingerprint.Compute(addVersion, User),
            CommandFingerprint.Compute(addVersion with { FileId = Guid.NewGuid() }, User),
            CommandFingerprint.Compute(CommandNames.ActivateTemplateVersion, changeTemplate, User),
            CommandFingerprint.Compute(CommandNames.ArchiveTemplateVersion, changeTemplate, User),
            CommandFingerprint.Compute(
                CommandNames.ArchiveTemplateVersion,
                changeTemplate with
                {
                    Reason = "Other",
                },
                User
            ),
            CommandFingerprint.Compute(upload, User),
            CommandFingerprint.Compute(upload with { Purpose = "SignedCopy" }, User),
            CommandFingerprint.Compute(upload with { Content = [1, 2, 4] }, User),
            CommandFingerprint.Compute(contract, User),
            CommandFingerprint.Compute(contract with { ReplacesContractId = Guid.NewGuid() }, User),
            CommandFingerprint.Compute(document, User),
            CommandFingerprint.Compute(document with { Kind = DocumentKind.CompletionReport }, User),
            CommandFingerprint.Compute(document with { SourceSnapshotVersion = "evidence-2" }, User),
            CommandFingerprint.Compute(document with { TemplateId = Guid.NewGuid() }, User),
            CommandFingerprint.Compute(attach, User),
            CommandFingerprint.Compute(attach with { DeclaredSignedAt = attach.DeclaredSignedAt.AddDays(1) }, User),
            CommandFingerprint.Compute(attach with { Basis = "Other" }, User),
            CommandFingerprint.Compute(cancel, User),
            CommandFingerprint.Compute(cancel with { Reason = "Other" }, User),
            CommandFingerprint.Compute(CommandNames.ReviewVersion, changeDocument, User),
            CommandFingerprint.Compute(CommandNames.WithdrawVersion, changeDocument, User),
            CommandFingerprint.Compute(CommandNames.SelectVersion, changeDocument, User),
            CommandFingerprint.Compute(CommandNames.ClearCurrentVersion, changeDocument, User),
            CommandFingerprint.Compute(
                CommandNames.ClearCurrentVersion,
                changeDocument with
                {
                    ExpectedVersionRevision = 2,
                },
                User
            ),
            CommandFingerprint.Compute(publish, User),
            CommandFingerprint.Compute(publish with { Mode = PublicationModes.Review }, User),
            CommandFingerprint.ComputeForSystem(CommandNames.ReconcileEvidence, Target),
            CommandFingerprint.ComputeForSystem(CommandNames.ReconcileEvent, Target),
        ];

        Assert.That(fingerprints, Is.Unique);
        Assert.That(fingerprints, Has.All.Length.EqualTo(64));
    }

    [Test]
    public void The_fingerprint_of_an_upload_is_made_of_the_digest_of_the_file_and_not_of_its_bytes()
    {
        var upload = new UploadFileCommand
        {
            SchoolId = School,
            OperationId = Guid.NewGuid(),
            Purpose = "Template",
            Content = [1, 2, 3],
        };

        Assert.That(
            CommandFingerprint.Compute(upload with { Content = [1, 2, 3] }, User),
            Is.EqualTo(CommandFingerprint.Compute(upload, User))
        );
    }

    private static CreateTemplateCommand Create()
    {
        return new()
        {
            SchoolId = School,
            OperationId = Guid.NewGuid(),
            Kind = "PracticalJournal",
            Name = "Journal",
        };
    }
}
