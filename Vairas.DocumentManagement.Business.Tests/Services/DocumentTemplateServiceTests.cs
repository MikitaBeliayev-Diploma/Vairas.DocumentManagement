namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>Templates of a school: an administrator creates them, adds versions and chooses the active one.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentTemplateServiceTests : BusinessTestBase
{
    [Test]
    public async Task Creating_adds_a_template_without_versions_and_writes_the_first_line_of_its_history()
    {
        var command = Create();

        var answer = await TemplateService.CreateTemplateAsync(command, Actor, default);

        var template = Templates.Single();
        var line = Events.Single();
        var receipt = Receipts.Single();
        Assert.Multiple(() =>
        {
            Assert.That(answer.Replayed, Is.False);
            Assert.That(answer.Value.TemplateId, Is.EqualTo(template.TemplateId));
            Assert.That(answer.Value.SchoolId, Is.EqualTo(School));
            Assert.That(answer.Value.Kind, Is.EqualTo(DocumentKind.PracticalJournal));
            Assert.That(answer.Value.Name, Is.EqualTo("Journal"));
            Assert.That(answer.Value.ActiveVersionId, Is.Null);
            Assert.That(answer.Value.Revision, Is.EqualTo(1));
            Assert.That(answer.Value.Versions, Is.Empty);
            Assert.That(line.Action, Is.EqualTo(AuditActions.Created));
            Assert.That(line.TemplateId, Is.EqualTo(template.TemplateId));
            Assert.That(line.FromState, Is.Null);
            Assert.That(line.ToState, Is.EqualTo(TemplateStates.NoActiveVersion));
            Assert.That(line.Reason, Is.EqualTo(AuditReasons.TemplateCreated));
            Assert.That(line.ActorId, Is.EqualTo(Admin));
            Assert.That(line.CommandId, Is.EqualTo(command.OperationId));
            Assert.That(receipt.Operation, Is.EqualTo(CommandNames.CreateTemplate));
            Assert.That(receipt.TemplateId, Is.EqualTo(template.TemplateId));
            Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Succeeded));
            Assert.That(receipt.OutcomeCode, Is.EqualTo(OutcomeCodes.Applied));
            // The template, its line of history, the receipt and the saved answer go into one transaction.
            Assert.That(Transactions, Is.EqualTo(new[] { (School, true) }));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task The_same_command_again_returns_the_saved_answer_and_changes_nothing()
    {
        var command = Create();
        await TemplateService.CreateTemplateAsync(command, Actor, default);
        Templates.Single().Rename("Later name");

        var replay = await TemplateService.CreateTemplateAsync(command, Actor, default);

        Assert.That(replay.Replayed, Is.True);
        Assert.That(replay.Value.Name, Is.EqualTo("Journal"));
        Assert.That(Templates, Has.Count.EqualTo(1));
        Assert.That(Events, Has.Count.EqualTo(1));
        AssertThrows<ConflictException>(
            () => TemplateService.CreateTemplateAsync(command with { Name = "Other" }, Actor, default),
            ErrorMessages.IdempotencyKeyReused
        );
    }

    [TestCase("", "Journal")]
    [TestCase("Certificate", "Journal")]
    [TestCase("practicalJournal", "Journal")]
    [TestCase("PracticalJournal", "")]
    [TestCase("PracticalJournal", "   ")]
    public void A_template_needs_a_known_kind_and_a_name(string kind, string name)
    {
        Assert.ThrowsAsync<BadRequestException>(() =>
            TemplateService.CreateTemplateAsync(Create(kind, name), Actor, default)
        );
        Assert.That(Templates, Is.Empty);
    }

    [Test]
    public async Task A_name_may_be_as_long_as_its_column_and_no_longer()
    {
        var longest = new string('n', DocumentTemplateMetadata.NameMaxLength);

        Assert.ThrowsAsync<BadRequestException>(() =>
            TemplateService.CreateTemplateAsync(Create(name: longest + "n"), Actor, default)
        );
        var answer = await TemplateService.CreateTemplateAsync(Create(name: longest), Actor, default);

        Assert.That(answer.Value.Name, Is.EqualTo(longest));
    }

    [Test]
    public void Only_an_administrator_manages_templates()
    {
        GivenTeacherReader();
        var template = GivenTemplate();

        Assert.Multiple(() =>
        {
            Assert.ThrowsAsync<ForbiddenException>(() => TemplateService.ListTemplatesAsync(School, Actor, default));
            Assert.ThrowsAsync<ForbiddenException>(() =>
                TemplateService.GetTemplateAsync(School, template.TemplateId, Actor, default)
            );
            Assert.ThrowsAsync<ForbiddenException>(() => TemplateService.CreateTemplateAsync(Create(), Actor, default));
            Assert.ThrowsAsync<ForbiddenException>(() =>
                TemplateService.RenameTemplateAsync(Rename(template, "Other"), Actor, default)
            );
            Assert.That(Transactions, Is.Empty);
        });
    }

    [Test]
    public async Task Templates_are_listed_by_name_with_their_versions_by_number()
    {
        var second = GivenTemplate(name: "Report");
        var first = GivenTemplate(name: "Journal");
        var draft = GivenTemplateVersion(first);
        var active = GivenTemplateVersion(first, TemplateVersionStatus.Active);

        var list = await TemplateService.ListTemplatesAsync(School, Actor, default);
        var one = await TemplateService.GetTemplateAsync(School, first.TemplateId, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(
                list.Select(template => template.TemplateId),
                Is.EqualTo(new[] { first.TemplateId, second.TemplateId })
            );
            Assert.That(
                list[0].Versions.Select(version => version.TemplateVersionId),
                Is.EqualTo(new[] { draft.TemplateVersionId, active.TemplateVersionId })
            );
            Assert.That(list[1].Versions, Is.Empty);
            Assert.That(one.ActiveVersionId, Is.EqualTo(active.TemplateVersionId));
            Assert.That(one.Versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(Transactions, Is.All.EqualTo((School, false)));
        });
        Assert.ThrowsAsync<NotFoundException>(() =>
            TemplateService.GetTemplateAsync(School, Guid.NewGuid(), Actor, default)
        );
    }

    [Test]
    public async Task Renaming_changes_the_name_and_raises_the_revision()
    {
        var template = GivenTemplate();

        var answer = await TemplateService.RenameTemplateAsync(Rename(template, "Journal 2027"), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(template.Name, Is.EqualTo("Journal 2027"));
            Assert.That(template.Revision, Is.EqualTo(2));
            Assert.That(answer.Value.Name, Is.EqualTo("Journal 2027"));
            Assert.That(answer.Value.Revision, Is.EqualTo(2));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.Renamed));
            Assert.That(Events.Single().Reason, Is.EqualTo(AuditReasons.TemplateRenamed));
            Assert.That(Events.Single().SequenceNo, Is.EqualTo(2));
            Assert.That(Receipts.Single().TemplateId, Is.EqualTo(template.TemplateId));
        });
    }

    [Test]
    public void A_rename_of_a_template_that_changed_meanwhile_or_does_not_exist_is_refused()
    {
        var template = GivenTemplate();
        template.RecordNewVersion();

        AssertThrows<ConflictException>(
            () =>
                TemplateService.RenameTemplateAsync(
                    Rename(template, "Other") with
                    {
                        ExpectedRevision = 1,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.RevisionConflict
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            TemplateService.RenameTemplateAsync(
                Rename(template, "Other") with
                {
                    TemplateId = Guid.NewGuid(),
                },
                Actor,
                default
            )
        );
        Assert.That(template.Name, Is.EqualTo("Journal"));
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task A_new_version_is_checked_against_the_kind_of_the_template_and_numbered_after_the_last_one()
    {
        var template = GivenTemplate(DocumentKind.CompletionReport);
        GivenTemplateVersion(template);
        var file = GivenFile(FilePurpose.Template);

        var answer = await TemplateService.AddVersionAsync(AddVersion(template, file), Actor, default);

        var version = TemplateVersions.Last();
        Assert.Multiple(() =>
        {
            Assert.That(version.VersionNo, Is.EqualTo(2));
            Assert.That(version.Status, Is.EqualTo(TemplateVersionStatus.Draft));
            Assert.That(version.TemplateId, Is.EqualTo(template.TemplateId));
            Assert.That(version.FileId, Is.EqualTo(file.FileId));
            Assert.That(version.CreatedBy, Is.EqualTo(Admin));
            Assert.That(version.CreatedAt, Is.EqualTo(Start));
            Assert.That(template.Revision, Is.EqualTo(2));
            Assert.That(template.ActiveVersionId, Is.Null);
            Assert.That(answer.Value.Versions, Has.Length.EqualTo(2));
            Assert.That(answer.Value.Versions[1].TemplateVersionId, Is.EqualTo(version.TemplateVersionId));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.VersionAdded));
            Assert.That(Events.Single().TemplateVersionId, Is.EqualTo(version.TemplateVersionId));
            Assert.That(Events.Single().Reason, Is.EqualTo(AuditReasons.TemplateVersionUploaded));
            Assert.That(Receipts.Single().TemplateVersionId, Is.EqualTo(version.TemplateVersionId));
            // The file is read and checked before the writing transaction is opened.
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false), (School, true) }));
        });
        Renderer.Verify(
            x => x.ValidateTemplate(StoredFiles[file.StorageKey], DocumentKind.CompletionReport),
            Times.Once()
        );
    }

    [TestCase(ScanStatus.Pending, FilePurpose.Template)]
    [TestCase(ScanStatus.Rejected, FilePurpose.Template)]
    [TestCase(ScanStatus.Clean, FilePurpose.SignedCopy)]
    public void A_version_needs_a_clean_template_file(ScanStatus scanStatus, FilePurpose purpose)
    {
        var template = GivenTemplate();
        var file = GivenFile(purpose, scanStatus);

        AssertThrows<UnprocessableEntityException>(
            () => TemplateService.AddVersionAsync(AddVersion(template, file), Actor, default),
            ErrorMessages.CleanFileRequired
        );
        Assert.That(TemplateVersions, Is.Empty);
        Renderer.VerifyNoOtherCalls();
    }

    [Test]
    public void A_file_the_renderer_refuses_for_this_kind_does_not_become_a_version()
    {
        var template = GivenTemplate();
        var file = GivenFile(FilePurpose.Template);
        Renderer
            .Setup(x => x.ValidateTemplate(It.IsAny<byte[]>(), DocumentKind.PracticalJournal))
            .Throws(new BadRequestException(ErrorMessages.TemplateFieldUnknown));

        AssertThrows<BadRequestException>(
            () => TemplateService.AddVersionAsync(AddVersion(template, file), Actor, default),
            ErrorMessages.TemplateFieldUnknown
        );
        Assert.That(TemplateVersions, Is.Empty);
        Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
    }

    [Test]
    public void A_version_cannot_be_added_to_a_template_that_changed_meanwhile_or_from_a_missing_file()
    {
        var template = GivenTemplate();
        var file = GivenFile(FilePurpose.Template);

        AssertThrows<ConflictException>(
            () =>
                TemplateService.AddVersionAsync(
                    AddVersion(template, file) with
                    {
                        ExpectedRevision = 7,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.RevisionConflict
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            TemplateService.AddVersionAsync(AddVersion(template, file) with { FileId = Guid.NewGuid() }, Actor, default)
        );
        Assert.That(TemplateVersions, Is.Empty);
    }

    [Test]
    public async Task Activating_a_draft_archives_the_version_that_was_active_before_it()
    {
        var template = GivenTemplate();
        var previous = GivenTemplateVersion(template, TemplateVersionStatus.Active);
        var draft = GivenTemplateVersion(template);
        var savedBeforeActivation = false;
        UnitOfWork
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => savedBeforeActivation |= previous.IsArchived && !draft.IsActive);

        var answer = await TemplateService.ActivateVersionAsync(Change(template, draft), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(previous.Status, Is.EqualTo(TemplateVersionStatus.Archived));
            Assert.That(draft.Status, Is.EqualTo(TemplateVersionStatus.Active));
            Assert.That(template.ActiveVersionId, Is.EqualTo(draft.TemplateVersionId));
            Assert.That(template.Revision, Is.EqualTo(2));
            Assert.That(answer.Value.ActiveVersionId, Is.EqualTo(draft.TemplateVersionId));
            // One active version at most: the earlier one is archived in the database before the new one is active.
            Assert.That(savedBeforeActivation, Is.True);
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.VersionActivated));
            Assert.That(Events.Single().ToState, Is.EqualTo(TemplateStates.Active));
            Assert.That(Events.Single().TemplateVersionId, Is.EqualTo(draft.TemplateVersionId));
            Assert.That(Events.Single().Reason, Is.EqualTo(Reason));
            Assert.That(Receipts.Single().Operation, Is.EqualTo(CommandNames.ActivateTemplateVersion));
            Assert.That(Receipts.Single().TemplateVersionId, Is.EqualTo(draft.TemplateVersionId));
        });
    }

    [TestCase(TemplateVersionStatus.Active)]
    [TestCase(TemplateVersionStatus.Archived)]
    public void Only_a_draft_can_be_activated(TemplateVersionStatus status)
    {
        var template = GivenTemplate();
        var version = GivenTemplateVersion(template, status);

        AssertThrows<UnprocessableEntityException>(
            () => TemplateService.ActivateVersionAsync(Change(template, version), Actor, default),
            ErrorMessages.TemplateTransitionNotAllowed
        );
        Assert.That(version.Status, Is.EqualTo(status));
    }

    [Test]
    public async Task Archiving_the_active_version_leaves_the_template_without_one()
    {
        var template = GivenTemplate();
        var active = GivenTemplateVersion(template, TemplateVersionStatus.Active);

        var answer = await TemplateService.ArchiveVersionAsync(Change(template, active), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(active.Status, Is.EqualTo(TemplateVersionStatus.Archived));
            Assert.That(template.ActiveVersionId, Is.Null);
            Assert.That(template.Revision, Is.EqualTo(2));
            Assert.That(answer.Value.ActiveVersionId, Is.Null);
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.VersionArchived));
            Assert.That(Events.Single().ToState, Is.EqualTo(TemplateStates.NoActiveVersion));
            Assert.That(Receipts.Single().Operation, Is.EqualTo(CommandNames.ArchiveTemplateVersion));
        });
    }

    [Test]
    public async Task Archiving_a_draft_keeps_the_active_version_and_an_archived_one_cannot_be_archived_again()
    {
        var template = GivenTemplate();
        var active = GivenTemplateVersion(template, TemplateVersionStatus.Active);
        var draft = GivenTemplateVersion(template);

        await TemplateService.ArchiveVersionAsync(Change(template, draft), Actor, default);

        Assert.That(draft.Status, Is.EqualTo(TemplateVersionStatus.Archived));
        Assert.That(template.ActiveVersionId, Is.EqualTo(active.TemplateVersionId));
        Assert.That(Events.Single().ToState, Is.EqualTo(TemplateStates.Active));
        AssertThrows<UnprocessableEntityException>(
            () => TemplateService.ArchiveVersionAsync(Change(template, draft), Actor, default),
            ErrorMessages.TemplateTransitionNotAllowed
        );
    }

    [Test]
    public void A_version_is_changed_only_within_its_own_template_at_the_expected_revision_and_with_a_reason()
    {
        var template = GivenTemplate();
        var version = GivenTemplateVersion(template);
        var foreign = GivenTemplateVersion(GivenTemplate(name: "Other"));

        Assert.ThrowsAsync<NotFoundException>(() =>
            TemplateService.ActivateVersionAsync(Change(template, foreign), Actor, default)
        );
        AssertThrows<ConflictException>(
            () =>
                TemplateService.ActivateVersionAsync(
                    Change(template, version) with
                    {
                        ExpectedRevision = 9,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.RevisionConflict
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            TemplateService.ActivateVersionAsync(Change(template, version) with { Reason = " " }, Actor, default)
        );
        Assert.That(version.Status, Is.EqualTo(TemplateVersionStatus.Draft));
        Assert.That(template.ActiveVersionId, Is.Null);
    }

    private CreateTemplateCommand Create(string kind = "PracticalJournal", string name = "Journal")
    {
        return new()
        {
            SchoolId = School,
            OperationId = Guid.NewGuid(),
            Kind = kind,
            Name = name,
        };
    }

    private RenameTemplateCommand Rename(DocumentTemplate template, string name)
    {
        return new()
        {
            SchoolId = School,
            TemplateId = template.TemplateId,
            OperationId = Guid.NewGuid(),
            Name = name,
            ExpectedRevision = template.Revision,
        };
    }

    private AddTemplateVersionCommand AddVersion(DocumentTemplate template, FileObject file)
    {
        return new()
        {
            SchoolId = School,
            TemplateId = template.TemplateId,
            OperationId = Guid.NewGuid(),
            FileId = file.FileId,
            ExpectedRevision = template.Revision,
        };
    }

    private ChangeTemplateVersionCommand Change(DocumentTemplate template, TemplateVersion version)
    {
        return new()
        {
            SchoolId = School,
            TemplateId = template.TemplateId,
            VersionId = version.TemplateVersionId,
            OperationId = Guid.NewGuid(),
            ExpectedRevision = template.Revision,
            Reason = Reason,
        };
    }
}
