namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>The history: every change of a template, a contract, a version and a document leaves one line.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentAuditServiceTests : BusinessTestBase
{
    [Test]
    public async Task A_line_of_a_template_says_whether_it_has_an_active_version()
    {
        var template = GivenTemplate();
        var receipt = GivenReceipt(Guid.NewGuid(), CommandNames.CreateTemplate);

        await Audit.RecordTemplateAsync(template, AuditActions.Created, null, receipt, "Created.", default);
        var version = GivenTemplateVersion(template, TemplateVersionStatus.Active);
        Clock.Advance(TimeSpan.FromSeconds(5));
        await Audit.RecordTemplateAsync(
            template,
            AuditActions.VersionActivated,
            version.TemplateVersionId,
            receipt,
            Reason,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(Events[0].Action, Is.EqualTo(AuditActions.Created));
            Assert.That(Events[0].FromState, Is.Null);
            Assert.That(Events[0].ToState, Is.EqualTo(TemplateStates.NoActiveVersion));
            Assert.That(Events[0].TemplateId, Is.EqualTo(template.TemplateId));
            Assert.That(Events[0].TemplateVersionId, Is.Null);
            Assert.That(Events[0].SequenceNo, Is.EqualTo(template.Revision));
            Assert.That(Events[0].ActorId, Is.EqualTo(Admin));
            Assert.That(Events[0].CommandId, Is.EqualTo(receipt.CommandId));
            Assert.That(Events[0].OccurredAt, Is.EqualTo(Start));
            Assert.That(Events[0].Reason, Is.EqualTo("Created."));
            Assert.That(Events[1].ToState, Is.EqualTo(TemplateStates.Active));
            Assert.That(Events[1].TemplateVersionId, Is.EqualTo(version.TemplateVersionId));
            Assert.That(Events[1].OccurredAt, Is.EqualTo(Start.AddSeconds(5)));
            Assert.That(Events[1].EventId, Is.Not.EqualTo(Events[0].EventId));
        });
    }

    [Test]
    public async Task A_line_of_a_contract_names_the_status_before_and_after()
    {
        var contract = GivenContract();
        var receipt = GivenReceipt(Guid.NewGuid(), CommandNames.AttachSignedCopy);
        var signedCopyId = Guid.NewGuid();

        await Audit.RecordContractAsync(
            contract,
            AuditActions.Generated,
            previousStatus: null,
            signedCopyId: null,
            receipt,
            AuditReasons.ContractGenerated,
            default
        );
        contract.RecordSignedCopy();
        await Audit.RecordContractAsync(
            contract,
            AuditActions.SignedCopyAttached,
            ContractStatus.Generated,
            signedCopyId,
            receipt,
            Reason,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(Events[0].FromState, Is.Null);
            Assert.That(Events[0].ToState, Is.EqualTo("Generated"));
            Assert.That(Events[0].ContractId, Is.EqualTo(contract.ContractId));
            Assert.That(Events[0].SequenceNo, Is.EqualTo(1));
            Assert.That(Events[1].FromState, Is.EqualTo("Generated"));
            Assert.That(Events[1].ToState, Is.EqualTo("Signed"));
            Assert.That(Events[1].SignedCopyId, Is.EqualTo(signedCopyId));
            Assert.That(Events[1].SequenceNo, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task A_line_of_a_version_names_the_state_before_and_after()
    {
        var version = GivenVersion(GivenDocument());
        var receipt = GivenReceipt(Guid.NewGuid(), CommandNames.WithdrawVersion);
        version.MoveTo(DocumentVersionState.Withdrawn);

        await Audit.RecordVersionAsync(
            version,
            AuditActions.Withdrawn,
            DocumentVersionState.Prepared,
            receipt,
            Reason,
            default
        );

        var line = Events.Single();
        Assert.Multiple(() =>
        {
            Assert.That(line.Action, Is.EqualTo(AuditActions.Withdrawn));
            Assert.That(line.FromState, Is.EqualTo("Prepared"));
            Assert.That(line.ToState, Is.EqualTo("Withdrawn"));
            Assert.That(line.DocumentVersionId, Is.EqualTo(version.DocumentVersionId));
            Assert.That(line.DocumentId, Is.Null);
            Assert.That(line.SequenceNo, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task A_line_of_a_document_is_named_after_what_happened_to_its_selection()
    {
        var document = GivenDocument();
        var receipt = GivenReceipt(Guid.NewGuid(), CommandNames.SelectVersion);
        var versionId = Guid.NewGuid();

        await Audit.RecordDocumentAsync(document, null, created: true, receipt, "Created.", default);
        await Audit.RecordDocumentAsync(document, null, created: false, receipt, "Changed.", default);
        document.SelectVersion(versionId);
        await Audit.RecordDocumentAsync(document, null, created: false, receipt, "Selected.", default);
        document.ClearCurrentVersion();
        await Audit.RecordDocumentAsync(document, versionId, created: false, receipt, "Cleared.", default);

        Assert.Multiple(() =>
        {
            Assert.That(
                Events.Select(line => line.Action),
                Is.EqualTo(
                    new[]
                    {
                        AuditActions.DocumentCreated,
                        AuditActions.DocumentChanged,
                        AuditActions.CurrentVersionSelected,
                        AuditActions.CurrentVersionCleared,
                    }
                )
            );
            Assert.That(Events[0].FromState, Is.Null);
            Assert.That(Events[0].ToState, Is.EqualTo("Unselected"));
            Assert.That(Events[1].FromState, Is.EqualTo("Unselected"));
            Assert.That(Events[2].FromState, Is.EqualTo("Unselected"));
            Assert.That(Events[2].ToState, Is.EqualTo(versionId.ToString("D")));
            Assert.That(Events[3].FromState, Is.EqualTo(versionId.ToString("D")));
            Assert.That(Events[3].ToState, Is.EqualTo("Unselected"));
            Assert.That(Events[3].SequenceNo, Is.EqualTo(3));
            Assert.That(Events.Select(line => line.DocumentId), Is.All.EqualTo(document.DocumentId));
        });
    }

    [Test]
    public async Task What_was_changed_is_saved_before_the_line_and_the_line_after_it()
    {
        var calls = new List<string>();
        UnitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).Callback(() => calls.Add("save"));
        EventRepository.Setup(x => x.Add(It.IsAny<StateEvent>())).Callback(() => calls.Add("line"));

        await Audit.RecordTemplateAsync(
            GivenTemplate(),
            AuditActions.Created,
            null,
            GivenReceipt(Guid.NewGuid(), CommandNames.CreateTemplate),
            "Created.",
            default
        );

        Assert.That(calls, Is.EqualTo(new[] { "save", "line", "save" }));
    }
}
