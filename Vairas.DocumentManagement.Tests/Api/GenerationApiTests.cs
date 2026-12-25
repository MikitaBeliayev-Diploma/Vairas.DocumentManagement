namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>Generation of journals and reports: the accepted job, its attempts and what it is bound to.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class GenerationApiTests : IntegrationTestBase
{
    [Test]
    public async Task Generation_replay_and_scope_version_mismatches_are_explicit()
    {
        var template = await ActiveTemplateAsync();
        var key = Guid.NewGuid();
        var request = new GenerateTrainingDocumentRequest(Env.Dependencies.Evidence.SourceSnapshotVersion);
        var accepted = await ReadText(Generate("PracticalJournal", request, key), HttpStatusCode.Accepted);
        var job = JsonSerializer.Deserialize<DocumentJobResponse>(accepted, Json)!;

        // Generation always answers 202, so a replay is recognised by the stored answer and by the single job.
        Assert.That(
            await ReadText(Generate("PracticalJournal", request, key), HttpStatusCode.Accepted),
            Is.EqualTo(accepted)
        );
        Assert.That(await ScalarAsync("SELECT count(*) FROM document_job"), Is.EqualTo("1"));

        Env.Dependencies.Evidence = Env.Dependencies.Evidence with { EnrollmentId = Guid.NewGuid() };
        await Expect(HttpStatusCode.Conflict, Generate("PracticalJournal", request));

        // The stored answer is still returned for the first key, although a new request is refused now.
        Assert.That(
            await ReadText(Generate("PracticalJournal", request, key), HttpStatusCode.Accepted),
            Is.EqualTo(accepted)
        );
        Assert.That((await JobAsync(job.JobId)).Status, Is.EqualTo(JobStatus.Pending));
        Assert.That(template.TemplateId, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public async Task Renderer_failure_retries_same_job_then_completes_without_duplicate_root()
    {
        await ActiveTemplateAsync();
        var job = await Read<DocumentJobResponse>(
            Generate("PracticalJournal", new(Env.Dependencies.Evidence.SourceSnapshotVersion)),
            HttpStatusCode.Accepted
        );

        Env.RendererFails = true;
        await ProcessJobAsync(job.JobId);
        Assert.That((await JobAsync(job.JobId)).Status, Is.EqualTo(JobStatus.Pending));

        // The next attempt is not due yet.
        await ProcessJobAsync(job.JobId);

        Env.RendererFails = false;
        Env.Advance(TimeSpan.FromMinutes(1));
        await ProcessJobAsync(job.JobId);
        await ProcessJobAsync(job.JobId);

        Assert.That((await JobAsync(job.JobId)).Status, Is.EqualTo(JobStatus.Completed));
        Assert.That(await DocumentsAsync(), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task Unknown_template_and_stale_evidence_prevent_generation()
    {
        var request = new GenerateTrainingDocumentRequest(Env.Dependencies.Evidence.SourceSnapshotVersion);
        await Expect(HttpStatusCode.UnprocessableEntity, Generate("PracticalJournal", request));

        await ActiveTemplateAsync();
        await ActiveTemplateAsync();
        await Expect(HttpStatusCode.UnprocessableEntity, Generate("PracticalJournal", request));

        Env.Dependencies.Evidence = Env.Dependencies.Evidence with { SourcesVerified = false };
        await Expect(HttpStatusCode.Conflict, Generate("PracticalJournal", request));
    }

    [Test]
    public async Task Every_job_remains_bound_to_its_own_version_and_incomplete_deficits()
    {
        var template = await ActiveTemplateAsync();
        Env.Dependencies.Evidence = Env.Dependencies.Evidence with
        {
            Status = "Incomplete",
            Checks = [new("JOURNAL", "Student", "Unsatisfied", "Pending student confirmation.")],
        };
        var first = await Read<DocumentJobResponse>(
            Generate("PracticalJournal", new(Env.Dependencies.Evidence.SourceSnapshotVersion, template.TemplateId)),
            HttpStatusCode.Accepted
        );
        Assert.That(first.MissingItems, Has.Length.EqualTo(1));

        await ProcessJobAsync(first.JobId);
        var document = await DocumentAsync((await JobAsync(first.JobId)).DocumentId!.Value);
        await PublishAsync(await ReviewAsync(document), "Review");
        await PreparedDocumentAsync(template: template.TemplateId);

        Assert.That((await JobAsync(first.JobId)).DocumentState, Is.EqualTo(DocumentVersionState.PublishedReview));
    }
}
