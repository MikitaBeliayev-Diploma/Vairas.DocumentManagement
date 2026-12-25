namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>The question to Learning Tracking: is the evidence of this exact version still current.</summary>
[TestFixture, Category("Unit")]
public sealed class OwnerDecisionServiceTests : BusinessTestBase
{
    [Test]
    public async Task The_digest_of_a_version_covers_both_of_its_files_in_the_order_of_their_formats()
    {
        var version = GivenVersion(GivenDocument());
        var docx = FileOf(version, ArtifactFormats.Docx);
        var pdf = FileOf(version, ArtifactFormats.Pdf);

        var digest = await OwnerDecisions.ComputeArtifactDigestAsync(version, default);

        Assert.That(digest, Is.EqualTo(DocumentRules.Digest($"docx:{docx.Sha256};pdf:{pdf.Sha256}")));
    }

    [Test]
    public void A_version_without_both_files_has_no_digest()
    {
        var version = GivenVersion(GivenDocument());
        Artifacts.RemoveAll(artifact => artifact.Format == ArtifactFormats.Docx);

        AssertThrows<ServiceUnavailableException>(
            () => OwnerDecisions.ComputeArtifactDigestAsync(version, default),
            ErrorMessages.ArtifactsIncomplete
        );
    }

    [Test]
    public void A_version_whose_file_is_not_recorded_has_no_digest()
    {
        var version = GivenVersion(GivenDocument());
        Files.Clear();

        Assert.ThrowsAsync<NotFoundException>(() => OwnerDecisions.ComputeArtifactDigestAsync(version, default));
    }

    [Test]
    public async Task The_request_names_the_version_its_evidence_and_who_asks()
    {
        var document = GivenDocument(DocumentKind.CompletionReport);
        var version = GivenVersion(document, dependencyRevision: 9);
        var teacherId = Guid.NewGuid();

        var request = await OwnerDecisions.BuildRequestAsync(
            School,
            version,
            Actor with
            {
                TeacherId = teacherId,
            },
            LearningDecisions.PublicationPurpose,
            default
        );

        Assert.That(
            request,
            Is.EqualTo(
                new OwnerDecisionRequest(
                    School,
                    Enrollment,
                    version.EvidenceSnapshotId,
                    9,
                    version.DocumentVersionId,
                    Admin,
                    DocumentKind.CompletionReport,
                    await OwnerDecisions.ComputeArtifactDigestAsync(version, default),
                    LearningDecisions.PublicationPurpose,
                    teacherId
                )
            )
        );
    }

    [Test]
    public async Task A_version_in_use_is_confirmed_by_a_question_of_its_own()
    {
        var version = GivenVersion(GivenDocument(), DocumentVersionState.PublishedReady);

        await OwnerDecisions.RequireCurrentAsync(School, version, Actor, default);
        await OwnerDecisions.RequireCurrentAsync(School, version, Actor, default);

        Assert.Multiple(() =>
        {
            Assert.That(DecisionRequests, Has.Count.EqualTo(2));
            Assert.That(DecisionRequests[0].OperationId, Is.Not.EqualTo(DecisionRequests[1].OperationId));
            Assert.That(DecisionRequests[0].Request.Purpose, Is.EqualTo(LearningDecisions.CurrentUsePurpose));
            Assert.That(DecisionRequests[0].Request.DocumentVersionId, Is.EqualTo(version.DocumentVersionId));
        });
    }

    [TestCase(LearningDecisions.Rejected, 0)]
    [TestCase(LearningDecisions.Accepted, 1)]
    [TestCase("Unknown", 0)]
    public void A_refusal_or_a_decision_about_another_revision_means_the_evidence_is_not_current(
        string status,
        int revisionShift
    )
    {
        var version = GivenVersion(GivenDocument(), DocumentVersionState.PublishedReady);
        DecisionReply = (operationId, request) =>
            new(operationId, status, request.ExpectedDependencyRevision + revisionShift, Clock.GetUtcNow(), "");

        AssertThrows<ConflictException>(
            () => OwnerDecisions.RequireCurrentAsync(School, version, Actor, default),
            ErrorMessages.EvidenceNotCurrent
        );
    }

    private FileObject FileOf(DocumentVersion version, string format)
    {
        var artifact = Artifacts.Single(x => x.DocumentVersionId == version.DocumentVersionId && x.Format == format);
        return Files.Single(file => file.FileId == artifact.FileId);
    }
}
