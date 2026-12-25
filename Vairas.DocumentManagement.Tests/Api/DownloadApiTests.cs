namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>Download links: short-lived, bound to the user and checked again when the bytes are asked for.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class DownloadApiTests : IntegrationTestBase
{
    [Test]
    public async Task Download_rechecks_owner_and_retains_explicit_history_after_correction()
    {
        var document = await PublishAsync(await ReviewAsync(await PreparedDocumentAsync()));
        var link = await Read<DocumentDownloadResponse>(RequestDownload(document.DocumentId));
        using (var content = await FollowDownload(link))
        {
            Assert.That(content.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(content.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/pdf"));
        }

        Env.Dependencies.DependencyRevision = 2;
        await Expect(HttpStatusCode.Conflict, FollowDownload(link));

        await ReconcileAsync();
        var history = await Read<DocumentDownloadResponse>(
            RequestDownload(document.DocumentId, document.Versions[0].DocumentVersionId, true, "docx")
        );
        using (var content = await FollowDownload(history))
        {
            Assert.That(content.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(content.Content.Headers.ContentDisposition!.FileName, Does.Contain("history"));
        }

        await Expect(HttpStatusCode.BadRequest, RequestDownload(document.DocumentId, historical: true, format: "html"));
        await Expect(HttpStatusCode.NotFound, FollowDownload(link, Env.TokenOfAnotherUser()));
    }

    [Test]
    public async Task Private_file_corruption_and_expired_grants_are_not_delivered()
    {
        var document = await PublishAsync(await ReviewAsync(await PreparedDocumentAsync()));
        var link = await Read<DocumentDownloadResponse>(RequestDownload(document.DocumentId));
        foreach (var key in Env.StoredFiles.Keys.ToArray())
        {
            Env.StoredFiles[key] = [1];
        }

        Assert.That(
            await ProblemCode(HttpStatusCode.ServiceUnavailable, FollowDownload(link)),
            Is.EqualTo("DEPENDENCY_UNAVAILABLE")
        );

        Env.Advance(TimeSpan.FromMinutes(2));
        await Expect(HttpStatusCode.NotFound, FollowDownload(link));
    }
}
