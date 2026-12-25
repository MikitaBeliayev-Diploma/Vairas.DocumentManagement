namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>Contracts of an enrollment: who reads them, how a signed copy is attached and how one is cancelled.</summary>
[TestFixture, Category("Unit")]
public sealed class TrainingContractServiceTests : BusinessTestBase
{
    [Test]
    public async Task Contracts_are_listed_in_the_order_they_were_generated()
    {
        var later = GivenContract(generatedAt: Start.AddHours(1));
        var earlier = GivenContract(ContractStatus.Cancelled, generatedAt: Start);
        GivenContract(enrollmentId: Guid.NewGuid());
        var copy = GivenSignedCopy(later);

        var list = await ContractService.ListContractsAsync(School, Enrollment, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(
                list.Select(contract => contract.ContractId),
                Is.EqualTo(new[] { earlier.ContractId, later.ContractId })
            );
            Assert.That(list[0].Status, Is.EqualTo(ContractStatus.Cancelled));
            Assert.That(list[0].SignedCopies, Is.Empty);
            Assert.That(list[1].SignedCopies.Single().SignedCopyId, Is.EqualTo(copy.SignedCopyId));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
        });
    }

    [Test]
    public async Task The_student_reads_the_contracts_of_the_enrollment()
    {
        GivenStudentReader();
        var contract = GivenContract();

        var list = await ContractService.ListContractsAsync(School, Enrollment, Actor, default);
        var one = await ContractService.GetContractAsync(School, contract.ContractId, Actor, default);

        Assert.That(list.Single().ContractId, Is.EqualTo(contract.ContractId));
        Assert.That(one.ContractId, Is.EqualTo(contract.ContractId));
        Assert.That(one.StudentId, Is.EqualTo(Student));
    }

    [Test]
    public void A_teacher_who_is_only_assigned_does_not_see_contracts()
    {
        GivenTeacherReader();
        var contract = GivenContract();

        Assert.ThrowsAsync<NotFoundException>(() =>
            ContractService.ListContractsAsync(School, Enrollment, Actor, default)
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            ContractService.GetContractAsync(School, contract.ContractId, Actor, default)
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            ContractService.GetHistoryAsync(School, contract.ContractId, Actor, default)
        );
    }

    [Test]
    public async Task The_right_to_read_a_contract_is_asked_for_its_own_enrollment()
    {
        var contract = GivenContract(enrollmentId: Guid.NewGuid());

        await ContractService.GetContractAsync(School, contract.ContractId, Actor, default);

        Schools.Verify(
            x => x.GetAuthorityAsync(School, null, It.IsAny<DocumentActor>(), It.IsAny<CancellationToken>()),
            Times.Once()
        );
        Schools.Verify(
            x =>
                x.GetAuthorityAsync(
                    School,
                    contract.EnrollmentId,
                    It.IsAny<DocumentActor>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once()
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            ContractService.GetContractAsync(School, Guid.NewGuid(), Actor, default)
        );
    }

    [Test]
    public async Task The_history_of_a_contract_is_returned_in_the_order_of_time()
    {
        var contract = GivenContract();
        var command = Attach(contract);
        await ContractService.AttachSignedCopyAsync(command, Actor, default);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await ContractService.CancelContractAsync(Cancel(contract), Actor, default);

        var history = await ContractService.GetHistoryAsync(School, contract.ContractId, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(
                history.Select(entry => entry.Action),
                Is.EqualTo(new[] { AuditActions.SignedCopyAttached, AuditActions.Cancelled })
            );
            Assert.That(history[0].FromState, Is.EqualTo("Generated"));
            Assert.That(history[0].ToState, Is.EqualTo("Signed"));
            Assert.That(history[0].Reason, Is.EqualTo(command.Basis));
            Assert.That(history[1].FromState, Is.EqualTo("Signed"));
            Assert.That(history[1].ToState, Is.EqualTo("Cancelled"));
            Assert.That(history[1].SequenceNo, Is.EqualTo(3));
            Assert.That(history[1].OccurredAt, Is.EqualTo(Start.AddMinutes(1)));
        });
    }

    [Test]
    public async Task The_first_signed_copy_makes_the_contract_signed()
    {
        var contract = GivenContract();
        var command = Attach(contract);

        var answer = await ContractService.AttachSignedCopyAsync(command, Actor, default);

        var copy = SignedCopies.Single();
        Assert.Multiple(() =>
        {
            Assert.That(contract.Status, Is.EqualTo(ContractStatus.Signed));
            Assert.That(contract.Revision, Is.EqualTo(2));
            Assert.That(copy.CopyNo, Is.EqualTo(1));
            Assert.That(copy.IsCurrent, Is.True);
            Assert.That(copy.FileId, Is.EqualTo(command.FileId));
            Assert.That(copy.RecordedBy, Is.EqualTo(Admin));
            Assert.That(copy.RecordedAt, Is.EqualTo(Start));
            Assert.That(copy.Basis, Is.EqualTo(command.Basis));
            // The declared time is stored in UTC, whatever offset the client sent it with.
            Assert.That(copy.DeclaredSignedAt, Is.EqualTo(command.DeclaredSignedAt));
            Assert.That(copy.DeclaredSignedAt.Offset, Is.EqualTo(TimeSpan.Zero));
            Assert.That(answer.Value.Status, Is.EqualTo(ContractStatus.Signed));
            Assert.That(answer.Value.SignedCopies.Single().SignedCopyId, Is.EqualTo(copy.SignedCopyId));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.SignedCopyAttached));
            Assert.That(Events.Single().SignedCopyId, Is.EqualTo(copy.SignedCopyId));
            Assert.That(Receipts.Single().ContractId, Is.EqualTo(contract.ContractId));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Succeeded));
        });
    }

    [Test]
    public async Task A_new_signed_copy_replaces_the_current_one()
    {
        var contract = GivenContract(ContractStatus.Signed);
        var first = GivenSignedCopy(contract);
        var supersededBeforeTheNewCopy = false;
        UnitOfWork
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => supersededBeforeTheNewCopy |= !first.IsCurrent && SignedCopies.Count == 1);

        var answer = await ContractService.AttachSignedCopyAsync(Attach(contract), Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(first.IsCurrent, Is.False);
            Assert.That(SignedCopies[1].CopyNo, Is.EqualTo(2));
            Assert.That(SignedCopies[1].IsCurrent, Is.True);
            // One current copy at most: the earlier one stops being current in the database first.
            Assert.That(supersededBeforeTheNewCopy, Is.True);
            Assert.That(answer.Value.SignedCopies.Select(copy => copy.IsCurrent), Is.EqualTo(new[] { false, true }));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.SignedCopyReplaced));
            Assert.That(Events.Single().FromState, Is.EqualTo("Signed"));
            Assert.That(Events.Single().ToState, Is.EqualTo("Signed"));
        });
    }

    [Test]
    public void A_signed_copy_needs_a_basis_a_date_that_has_passed_and_a_clean_pdf()
    {
        var contract = GivenContract();
        var template = GivenFile(FilePurpose.Template);
        var pending = GivenFile(FilePurpose.SignedCopy, ScanStatus.Pending);

        Assert.ThrowsAsync<BadRequestException>(() =>
            ContractService.AttachSignedCopyAsync(Attach(contract) with { Basis = "" }, Actor, default)
        );
        AssertThrows<BadRequestException>(
            () =>
                ContractService.AttachSignedCopyAsync(
                    Attach(contract) with
                    {
                        DeclaredSignedAt = Start.AddSeconds(1),
                    },
                    Actor,
                    default
                ),
            ErrorMessages.SigningDateInFuture
        );
        AssertThrows<UnprocessableEntityException>(
            () =>
                ContractService.AttachSignedCopyAsync(
                    Attach(contract) with
                    {
                        FileId = template.FileId,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.CleanFileRequired
        );
        AssertThrows<UnprocessableEntityException>(
            () =>
                ContractService.AttachSignedCopyAsync(
                    Attach(contract) with
                    {
                        FileId = pending.FileId,
                    },
                    Actor,
                    default
                ),
            ErrorMessages.CleanFileRequired
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            ContractService.AttachSignedCopyAsync(Attach(contract) with { FileId = Guid.NewGuid() }, Actor, default)
        );
        Assert.That(SignedCopies, Is.Empty);
        Assert.That(contract.Status, Is.EqualTo(ContractStatus.Generated));
    }

    [Test]
    public void A_contract_that_changed_meanwhile_was_cancelled_or_does_not_exist_takes_no_signed_copy()
    {
        var contract = GivenContract();
        var cancelled = GivenContract(ContractStatus.Cancelled);

        AssertThrows<ConflictException>(
            () => ContractService.AttachSignedCopyAsync(Attach(contract) with { ExpectedRevision = 4 }, Actor, default),
            ErrorMessages.RevisionConflict
        );
        AssertThrows<UnprocessableEntityException>(
            () => ContractService.AttachSignedCopyAsync(Attach(cancelled), Actor, default),
            ErrorMessages.ContractCancelled
        );
        Assert.ThrowsAsync<NotFoundException>(() =>
            ContractService.AttachSignedCopyAsync(Attach(contract) with { ContractId = Guid.NewGuid() }, Actor, default)
        );
        Assert.That(SignedCopies, Is.Empty);
    }

    [Test]
    public async Task Cancelling_is_recorded_with_its_reason_and_cannot_be_repeated()
    {
        var contract = GivenContract(ContractStatus.Signed);
        var command = Cancel(contract);

        var answer = await ContractService.CancelContractAsync(command, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(contract.Status, Is.EqualTo(ContractStatus.Cancelled));
            Assert.That(contract.Revision, Is.EqualTo(2));
            Assert.That(answer.Value.Status, Is.EqualTo(ContractStatus.Cancelled));
            Assert.That(Events.Single().Action, Is.EqualTo(AuditActions.Cancelled));
            Assert.That(Events.Single().FromState, Is.EqualTo("Signed"));
            Assert.That(Events.Single().Reason, Is.EqualTo(Reason));
            Assert.That(Receipts.Single().Operation, Is.EqualTo(CommandNames.CancelContract));
            Assert.That(Receipts.Single().ContractId, Is.EqualTo(contract.ContractId));
        });
        Assert.That((await ContractService.CancelContractAsync(command, Actor, default)).Replayed, Is.True);
        AssertThrows<UnprocessableEntityException>(
            () => ContractService.CancelContractAsync(Cancel(contract), Actor, default),
            ErrorMessages.ContractCancelled
        );
    }

    [Test]
    public void Cancelling_needs_an_administrator_a_reason_and_the_expected_revision()
    {
        var contract = GivenContract();

        Assert.ThrowsAsync<BadRequestException>(() =>
            ContractService.CancelContractAsync(Cancel(contract) with { Reason = "" }, Actor, default)
        );
        AssertThrows<ConflictException>(
            () => ContractService.CancelContractAsync(Cancel(contract) with { ExpectedRevision = 2 }, Actor, default),
            ErrorMessages.RevisionConflict
        );
        GivenStudentReader();
        Assert.ThrowsAsync<ForbiddenException>(() =>
            ContractService.CancelContractAsync(Cancel(contract), Actor, default)
        );
        Assert.ThrowsAsync<ForbiddenException>(() =>
            ContractService.AttachSignedCopyAsync(Attach(contract), Actor, default)
        );
        Assert.That(contract.Status, Is.EqualTo(ContractStatus.Generated));
    }

    private AttachSignedCopyCommand Attach(TrainingContract contract)
    {
        return new()
        {
            SchoolId = School,
            ContractId = contract.ContractId,
            OperationId = Guid.NewGuid(),
            FileId = GivenFile(FilePurpose.SignedCopy).FileId,
            ExpectedRevision = contract.Revision,
            DeclaredSignedAt = new DateTimeOffset(2026, 11, 30, 14, 0, 0, TimeSpan.FromHours(2)),
            Basis = "Signed at the office in the presence of the administrator.",
        };
    }

    private CancelContractCommand Cancel(TrainingContract contract)
    {
        return new()
        {
            SchoolId = School,
            ContractId = contract.ContractId,
            OperationId = Guid.NewGuid(),
            ExpectedRevision = contract.Revision,
            Reason = Reason,
        };
    }
}
