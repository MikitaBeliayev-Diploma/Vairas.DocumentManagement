namespace Vairas.DocumentManagement.Domain.Tests.Entities;

/// <summary>The records of an operation: its receipt, a waiting publication, a download link and a checkpoint.</summary>
[TestFixture, Category("Unit")]
public sealed class OperationRecordsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void A_receipt_succeeds_with_its_outcome_and_time()
    {
        var receipt = NewReceipt();
        Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Pending));

        receipt.Succeed("APPLIED", Now);

        Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Succeeded));
        Assert.That(receipt.OutcomeCode, Is.EqualTo("APPLIED"));
        Assert.That(receipt.CompletedAt, Is.EqualTo(Now));
    }

    [Test]
    public void A_receipt_is_rejected_with_its_outcome_and_time()
    {
        var receipt = NewReceipt();

        receipt.Reject("PUBLICATION_REJECTED", Now);

        Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Rejected));
        Assert.That(receipt.OutcomeCode, Is.EqualTo("PUBLICATION_REJECTED"));
        Assert.That(receipt.CompletedAt, Is.EqualTo(Now));
    }

    [Test]
    public void A_receipt_that_awaits_a_decision_stays_open()
    {
        var receipt = NewReceipt();

        receipt.AwaitDecision();

        Assert.That(receipt.Status, Is.EqualTo(ReceiptStatus.Indeterminate));
        Assert.That(receipt.OutcomeCode, Is.Null);
        Assert.That(receipt.CompletedAt, Is.Null);
    }

    [Test]
    public void A_publication_is_closed_with_the_decision_or_abandoned()
    {
        var closed = NewPublication();
        Assert.That(closed.IsPending, Is.True);

        closed.Close(PublicationStatus.Accepted, Now);

        Assert.That(closed.Status, Is.EqualTo(PublicationStatus.Accepted));
        Assert.That(closed.DecidedAt, Is.EqualTo(Now));
        Assert.That(closed.IsPending, Is.False);

        var abandoned = NewPublication();
        abandoned.Abandon();

        Assert.That(abandoned.Status, Is.EqualTo(PublicationStatus.Stale));
        Assert.That(abandoned.DecidedAt, Is.Null);
        Assert.That(abandoned.IsPending, Is.False);
    }

    [Test]
    public void A_download_link_lives_for_a_minute_and_serves_only_the_user_it_was_given_to()
    {
        var userId = Guid.NewGuid();
        var grant = new DownloadGrant
        {
            Id = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            ActorId = userId,
            DocumentId = Guid.NewGuid(),
            FileId = Guid.NewGuid(),
            ExpiresAt = Now.Add(DownloadGrant.Lifetime),
        };

        Assert.Multiple(() =>
        {
            Assert.That(DownloadGrant.Lifetime, Is.EqualTo(TimeSpan.FromSeconds(60)));
            Assert.That(grant.IsUsableBy(userId, Now.AddSeconds(59)), Is.True);
            Assert.That(grant.IsUsableBy(Guid.NewGuid(), Now.AddSeconds(59)), Is.False);
            Assert.That(grant.HasExpired(Now.AddSeconds(59)), Is.False);
            Assert.That(grant.HasExpired(Now.AddSeconds(60)), Is.True);
            Assert.That(grant.IsUsableBy(userId, Now.AddSeconds(60)), Is.False);
        });
    }

    [Test]
    public void A_checkpoint_advances_to_the_revision_and_the_change_that_brought_it()
    {
        var checkpoint = new EvidenceCheckpoint
        {
            SchoolId = Guid.NewGuid(),
            EnrollmentId = Guid.NewGuid(),
            DependencyRevision = 2,
        };
        var changeId = Guid.NewGuid();

        checkpoint.Advance(5, changeId, Now);

        Assert.That(checkpoint.DependencyRevision, Is.EqualTo(5));
        Assert.That(checkpoint.LastChangeId, Is.EqualTo(changeId));
        Assert.That(checkpoint.ObservedAt, Is.EqualTo(Now));
    }

    private static OperationReceipt NewReceipt()
    {
        return new()
        {
            CommandId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            ActorId = Guid.NewGuid(),
        };
    }

    private static PublicationDecision NewPublication()
    {
        return new()
        {
            Id = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            DocumentVersionId = Guid.NewGuid(),
            ActorId = Guid.NewGuid(),
            IdentityId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
        };
    }
}
