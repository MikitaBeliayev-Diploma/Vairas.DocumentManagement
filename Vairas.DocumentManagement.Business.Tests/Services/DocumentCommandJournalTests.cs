namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>The journal of commands: one receipt per idempotency key and one saved answer per receipt.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentCommandJournalTests : BusinessTestBase
{
    private static readonly FileDto Answer = new(Guid.NewGuid(), ScanStatus.Clean, "abc", 3);

    [Test]
    public async Task A_new_operation_has_no_saved_answer()
    {
        Assert.That(await Journal.FindSavedAnswerAsync<FileDto>(await ContextAsync(), default), Is.Null);
    }

    [Test]
    public async Task A_completed_operation_replays_its_answer()
    {
        var context = await ContextAsync();
        var receipt = await Journal.OpenAsync(context, default);
        await Journal.CompleteAsync(Transaction.Object, receipt, Answer, default);

        var saved = await Journal.FindSavedAnswerAsync<FileDto>(context, default);

        Assert.That(saved, Is.EqualTo(new CommandAnswer<FileDto>(Answer, Replayed: true)));
    }

    [Test]
    public async Task The_key_of_another_request_or_another_user_conflicts()
    {
        var context = await ContextAsync();
        await Journal.OpenAsync(context, default);

        AssertThrows<ConflictException>(
            () => Journal.FindSavedAnswerAsync<FileDto>(context with { Fingerprint = "other" }, default),
            ErrorMessages.IdempotencyKeyReused
        );
        var stranger = Actor with { UserId = Guid.NewGuid() };
        AssertThrows<ConflictException>(
            () => Journal.FindSavedAnswerAsync<FileDto>(context with { Actor = stranger }, default),
            ErrorMessages.IdempotencyKeyReused
        );
    }

    [Test]
    public async Task An_operation_that_is_still_open_has_no_answer_and_cannot_be_opened_again()
    {
        var context = await ContextAsync();
        await Journal.OpenAsync(context, default);

        Assert.That(await Journal.FindSavedAnswerAsync<FileDto>(context, default), Is.Null);
        AssertThrows<ConflictException>(() => Journal.OpenAsync(context, default), ErrorMessages.OperationPending);
    }

    [Test]
    public async Task Opening_records_who_asked_for_what()
    {
        var context = await ContextAsync();

        var receipt = await Journal.OpenAsync(context, default);

        Assert.Multiple(() =>
        {
            Assert.That(Receipts.Single(), Is.SameAs(receipt));
            Assert.That(receipt.CommandId, Is.EqualTo(context.OperationId));
            Assert.That(receipt.SchoolId, Is.EqualTo(School));
            Assert.That(receipt.ActorId, Is.EqualTo(Admin));
            Assert.That(receipt.Operation, Is.EqualTo(CommandNames.UploadFile));
            Assert.That(receipt.RequestDigest, Is.EqualTo("fingerprint"));
            Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Pending));
            Assert.That(receipt.CreatedAt, Is.EqualTo(Start));
        });
        UnitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
    }

    [Test]
    public async Task Completing_saves_the_answer_closes_the_receipt_and_commits()
    {
        var receipt = await Journal.OpenAsync(await ContextAsync(), default);

        var answer = await Journal.CompleteAsync(Transaction.Object, receipt, Answer, default);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo(new CommandAnswer<FileDto>(Answer, Replayed: false)));
            Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Succeeded));
            Assert.That(receipt.OutcomeCode, Is.EqualTo(OutcomeCodes.Applied));
            Assert.That(receipt.CompletedAt, Is.EqualTo(Start));
            Assert.That(Outcomes.Single().Id, Is.EqualTo(receipt.CommandId));
            Assert.That(Outcomes.Single().ResponseJson, Is.EqualTo(StoredJson.Serialize(Answer)));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Accepting_saves_the_answer_and_leaves_the_receipt_open_for_the_worker()
    {
        var receipt = await Journal.OpenAsync(await ContextAsync(), default);

        var answer = await Journal.AcceptAsync(Transaction.Object, receipt, Answer, default);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Replayed, Is.False);
            Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Pending));
            Assert.That(receipt.CompletedAt, Is.Null);
            Assert.That(Outcomes.Single().Id, Is.EqualTo(receipt.CommandId));
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task The_work_of_the_service_itself_gets_a_receipt_without_a_user()
    {
        var receipt = await Journal.OpenSystemReceiptAsync(School, CommandNames.ReconcileEvidence, default);

        Assert.Multiple(() =>
        {
            Assert.That(Receipts.Single(), Is.SameAs(receipt));
            Assert.That(receipt.ActorId, Is.EqualTo(Guid.Empty));
            Assert.That(receipt.CommandId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(receipt.Operation, Is.EqualTo(CommandNames.ReconcileEvidence));
            Assert.That(
                receipt.RequestDigest,
                Is.EqualTo(CommandFingerprint.ComputeForSystem(CommandNames.ReconcileEvidence, receipt.CommandId))
            );
        });
    }

    [Test]
    public async Task A_command_without_a_key_or_with_an_authority_that_ran_out_is_not_looked_up()
    {
        var context = await ContextAsync();

        Assert.ThrowsAsync<BadRequestException>(() =>
            Journal.FindSavedAnswerAsync<FileDto>(context with { OperationId = Guid.Empty }, default)
        );

        Clock.Advance(TimeSpan.FromMinutes(1));
        AssertThrows<ServiceUnavailableException>(
            () => Journal.FindSavedAnswerAsync<FileDto>(context with { Actor = Actor }, default),
            ErrorMessages.AuthorityExpired
        );
    }

    [Test]
    public async Task A_saved_answer_that_cannot_be_read_is_reported_as_unavailable()
    {
        var context = await ContextAsync();
        await Journal.OpenAsync(context, default);
        Outcomes.Add(
            new OperationOutcome
            {
                Id = context.OperationId,
                SchoolId = School,
                ResponseJson = "null",
            }
        );

        AssertThrows<ServiceUnavailableException>(
            () => Journal.FindSavedAnswerAsync<FileDto>(context, default),
            ErrorMessages.StoredAnswerNotValid
        );
    }

    private async Task<DocumentCommandContext> ContextAsync()
    {
        var authority = await Authorization.AuthorizeAsync(School, null, Actor, administratorRequired: true, default);
        return new(School, Guid.NewGuid(), CommandNames.UploadFile, "fingerprint", Actor, authority);
    }
}
