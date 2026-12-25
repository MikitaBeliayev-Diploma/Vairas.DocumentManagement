namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>The evidence must be the one that was asked for, and it must still be current.</summary>
[TestFixture, Category("Unit")]
public sealed class TrainingEvidenceValidatorTests : BusinessTestBase
{
    [Test]
    public void Evidence_that_answers_the_request_is_accepted()
    {
        var evidence = GivenEvidence(DocumentKind.PracticalJournal);

        Assert.DoesNotThrow(() => Require(evidence));
    }

    [TestCase("school")]
    [TestCase("enrollment")]
    [TestCase("kind")]
    [TestCase("snapshot")]
    [TestCase("negative revision")]
    [TestCase("version")]
    [TestCase("version of another snapshot")]
    public void Evidence_of_another_request_is_a_mismatch(string difference)
    {
        var evidence = GivenEvidence(DocumentKind.PracticalJournal);
        var other = DocumentRules.SourceVersion(Guid.NewGuid(), 3);
        var (changed, requested) = difference switch
        {
            "school" => (evidence with { SchoolId = Guid.NewGuid() }, evidence.SourceSnapshotVersion),
            "enrollment" => (evidence with { EnrollmentId = Guid.NewGuid() }, evidence.SourceSnapshotVersion),
            "kind" => (evidence with { Kind = "CompletionReport" }, evidence.SourceSnapshotVersion),
            "snapshot" => (evidence with { SnapshotId = Guid.Empty }, evidence.SourceSnapshotVersion),
            "negative revision" => (evidence with { DependencyRevision = -1 }, evidence.SourceSnapshotVersion),
            "version" => (evidence, other),
            _ => (evidence with { SourceSnapshotVersion = other }, other),
        };

        var exception = Assert.Throws<ConflictException>(() => Require(changed, requested));
        Assert.That(exception!.Message, Is.EqualTo(ErrorMessages.EvidenceMismatch));
    }

    [Test]
    public void Evidence_that_is_unverified_or_behind_the_current_revision_is_stale()
    {
        var evidence = GivenEvidence(DocumentKind.PracticalJournal);

        var unverified = Assert.Throws<ConflictException>(() => Require(evidence with { SourcesVerified = false }));
        var behind = Assert.Throws<ConflictException>(() => Require(evidence with { CurrentDependencyRevision = 4 }));

        Assert.That(unverified!.Message, Is.EqualTo(ErrorMessages.EvidenceStale));
        Assert.That(behind!.Message, Is.EqualTo(ErrorMessages.EvidenceStale));
    }

    [Test]
    public void The_status_of_the_evidence_is_read_from_its_exact_name()
    {
        var evidence = GivenEvidence(DocumentKind.PracticalJournal);

        Assert.That(TrainingEvidenceValidator.ParseStatus(evidence), Is.EqualTo(EvidenceStatus.Ready));
        Assert.That(
            TrainingEvidenceValidator.ParseStatus(evidence with { Status = "Incomplete" }),
            Is.EqualTo(EvidenceStatus.Incomplete)
        );
        Assert.Throws<ServiceUnavailableException>(() =>
            TrainingEvidenceValidator.ParseStatus(evidence with { Status = "ready" })
        );
    }

    private void Require(EvidencePayload evidence, string? sourceSnapshotVersion = null)
    {
        TrainingEvidenceValidator.Require(
            evidence,
            School,
            Enrollment,
            DocumentKind.PracticalJournal,
            sourceSnapshotVersion ?? evidence.SourceSnapshotVersion
        );
    }
}
