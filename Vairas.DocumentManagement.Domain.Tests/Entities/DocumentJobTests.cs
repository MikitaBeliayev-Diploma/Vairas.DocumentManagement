namespace Vairas.DocumentManagement.Domain.Tests.Entities;

/// <summary>A generation job: who may take it, for how long, and what a failure does to it.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void A_new_job_can_be_claimed_once_its_time_has_come()
    {
        Assert.That(NewJob(nextAttemptAt: Now).CanBeClaimed(Now), Is.True);
        Assert.That(NewJob(nextAttemptAt: Now.AddSeconds(1)).CanBeClaimed(Now), Is.False);
    }

    [Test]
    public void Claiming_takes_a_five_minute_lease_and_counts_the_attempt()
    {
        var job = NewJob();
        var leaseId = Guid.NewGuid();

        job.Claim(leaseId, Now);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Generating));
            Assert.That(job.Attempts, Is.EqualTo(1));
            Assert.That(job.LeaseId, Is.EqualTo(leaseId));
            Assert.That(job.LeaseUntil, Is.EqualTo(Now.AddMinutes(5)));
            Assert.That(job.IsHeldBy(leaseId), Is.True);
            Assert.That(job.IsHeldBy(Guid.NewGuid()), Is.False);
        });
    }

    [Test]
    public void A_leased_job_can_be_taken_over_only_when_the_lease_has_run_out()
    {
        var job = NewJob();
        job.Claim(Guid.NewGuid(), Now);

        Assert.Multiple(() =>
        {
            Assert.That(job.CanBeClaimed(Now.AddMinutes(5).AddSeconds(-1)), Is.False);
            Assert.That(job.LeaseHasExpired(Now.AddMinutes(5).AddSeconds(-1)), Is.False);
            Assert.That(job.CanBeClaimed(Now.AddMinutes(5)), Is.True);
            Assert.That(job.LeaseHasExpired(Now.AddMinutes(5)), Is.True);
        });
    }

    [Test]
    public void Completing_records_the_result_and_releases_the_lease()
    {
        var job = NewJob();
        var (leaseId, documentId, versionId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        job.Claim(leaseId, Now);

        job.Complete(documentId, versionId);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
            Assert.That(job.DocumentId, Is.EqualTo(documentId));
            Assert.That(job.ResultVersionId, Is.EqualTo(versionId));
            Assert.That(job.LeaseId, Is.Null);
            Assert.That(job.LeaseUntil, Is.Null);
            Assert.That(job.IsFinished, Is.True);
            Assert.That(job.IsHeldBy(leaseId), Is.False);
            Assert.That(job.CanBeClaimed(Now.AddDays(1)), Is.False);
        });
    }

    [TestCase(1, 10)]
    [TestCase(2, 20)]
    [TestCase(3, 40)]
    [TestCase(4, 80)]
    public void A_failure_that_may_pass_returns_the_job_to_the_queue_with_a_doubling_delay(
        int attempts,
        int delaySeconds
    )
    {
        var job = NewJob();
        job.Attempts = attempts - 1;
        job.Claim(Guid.NewGuid(), Now);

        job.RecordFailure("DEPENDENCY_UNAVAILABLE", mayPass: true, Now);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(JobStatus.Pending));
            Assert.That(job.Attempts, Is.EqualTo(attempts));
            Assert.That(job.NextAttemptAt, Is.EqualTo(Now.AddSeconds(delaySeconds)));
            Assert.That(job.ErrorCode, Is.EqualTo("DEPENDENCY_UNAVAILABLE"));
            Assert.That(job.LeaseId, Is.Null);
            Assert.That(job.LeaseUntil, Is.Null);
            Assert.That(job.CanBeClaimed(Now.AddSeconds(delaySeconds - 1)), Is.False);
            Assert.That(job.CanBeClaimed(Now.AddSeconds(delaySeconds)), Is.True);
        });
    }

    [Test]
    public void The_fifth_failed_attempt_gives_the_job_up()
    {
        var job = NewJob();
        job.Attempts = DocumentJob.MaxAttempts - 1;
        job.Claim(Guid.NewGuid(), Now);

        job.RecordFailure("DEPENDENCY_UNAVAILABLE", mayPass: true, Now);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
        Assert.That(job.IsFinished, Is.True);
        Assert.That(job.CanBeClaimed(Now.AddDays(1)), Is.False);
    }

    [Test]
    public void A_failure_that_cannot_pass_gives_the_job_up_at_once()
    {
        var job = NewJob();
        job.Claim(Guid.NewGuid(), Now);

        job.RecordFailure("BUSINESS_RULE_REJECTED", mayPass: false, Now);

        Assert.That(job.Status, Is.EqualTo(JobStatus.Failed));
        Assert.That(job.Attempts, Is.EqualTo(1));
        Assert.That(job.ErrorCode, Is.EqualTo("BUSINESS_RULE_REJECTED"));
    }

    [Test]
    public void The_delay_before_the_next_attempt_never_exceeds_five_minutes()
    {
        var job = NewJob();
        job.Attempts = 9;

        job.RecordFailure("DEPENDENCY_UNAVAILABLE", mayPass: true, Now);

        Assert.That(job.NextAttemptAt, Is.EqualTo(Now.AddMinutes(5)));
    }

    private static DocumentJob NewJob(DateTimeOffset? nextAttemptAt = null)
    {
        return new()
        {
            Id = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            EnrollmentId = Guid.NewGuid(),
            ActorId = Guid.NewGuid(),
            IdentityId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
            TemplateVersionId = Guid.NewGuid(),
            Kind = DocumentKind.PracticalJournal,
            CreatedAt = Now,
            NextAttemptAt = nextAttemptAt ?? Now,
        };
    }
}
