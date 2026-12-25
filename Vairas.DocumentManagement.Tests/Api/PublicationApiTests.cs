namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>
/// Review, publication, withdrawal and selection of document versions, and what happens to them when the training
/// evidence changes.
/// </summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class PublicationApiTests : IntegrationTestBase
{
    [Test]
    public async Task Prepared_document_needs_review_and_ready_publication_is_separate()
    {
        var document = await PreparedDocumentAsync();
        Assert.That(document.Versions[0].State, Is.EqualTo(DocumentVersionState.Prepared));
        Assert.That(document.CurrentVersionId, Is.Null);
        await Expect(
            HttpStatusCode.UnprocessableEntity,
            Publish(
                document.DocumentId,
                document.Versions[0].DocumentVersionId,
                new(document.Revision, 1, "Ready", "Not reviewed.")
            )
        );

        document = await PublishAsync(await ReviewAsync(document));

        Assert.That(document.Versions[0].State, Is.EqualTo(DocumentVersionState.PublishedReady));
        Assert.That(document.CurrentVersionId, Is.EqualTo(document.Versions[0].DocumentVersionId));
        Assert.That(Env.Dependencies.Decisions, Has.Count.EqualTo(1));
        Assert.That(await DocumentsAsync(), Has.Length.EqualTo(1));
        Assert.That((await HistoryAsync(document.DocumentId)).Select(x => x.Action), Does.Contain("PublishedReady"));
    }

    [Test]
    public async Task Incomplete_evidence_can_only_publish_review_with_retained_deficits()
    {
        Env.Dependencies.Evidence = Env.Dependencies.Evidence with
        {
            Status = "Incomplete",
            IsCurrent = false,
            Checks = [new("CONFIRMATION", "Student", "Unsatisfied", "Student confirmation is pending.")],
        };
        var document = await ReviewAsync(await PreparedDocumentAsync());
        await Expect(
            HttpStatusCode.UnprocessableEntity,
            Publish(
                document.DocumentId,
                document.Versions[0].DocumentVersionId,
                new(document.Revision, 1, "Ready", "Ready requested.")
            )
        );

        document = await PublishAsync(document, "Review");

        Assert.That(document.Versions[0].State, Is.EqualTo(DocumentVersionState.PublishedReview));
        Assert.That(Env.Dependencies.Decisions, Is.Empty);
    }

    [Test]
    public async Task Ready_decision_timeout_recovers_original_owner_outcome_without_new_publication()
    {
        var document = await ReviewAsync(await PreparedDocumentAsync());
        var operation = Guid.NewGuid();
        var request = new PublishRequest(document.Revision, 1, "Ready", "Checked.");
        var accepted = await ReadText(
            Publish(document.DocumentId, document.Versions[0].DocumentVersionId, request, operation),
            HttpStatusCode.Accepted
        );

        Env.Dependencies.LosesNextDecisionAnswer = true;
        Assert.ThrowsAsync<ServiceUnavailableException>(() => ProcessPublicationAsync(operation));
        Assert.That(
            (await DocumentAsync(document.DocumentId)).Versions[0].State,
            Is.EqualTo(DocumentVersionState.Indeterminate)
        );

        await ProcessPublicationAsync(operation);
        await ProcessPublicationAsync(operation);

        Assert.That(Env.Dependencies.Decisions, Has.Count.EqualTo(1));
        Assert.That(
            (await DocumentAsync(document.DocumentId)).Versions[0].State,
            Is.EqualTo(DocumentVersionState.PublishedReady)
        );

        // A Ready publication always answers 202. The repeated command returns the stored answer of the first
        // request, in which the version is still waiting for the decision.
        Assert.That(
            await ReadText(
                Publish(document.DocumentId, document.Versions[0].DocumentVersionId, request, operation),
                HttpStatusCode.Accepted
            ),
            Is.EqualTo(accepted)
        );
        Assert.That(
            JsonSerializer.Deserialize<DocumentResponse>(accepted, Json)!.Versions[0].State,
            Is.EqualTo(DocumentVersionState.Indeterminate)
        );
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Correction_wins_before_or_after_owner_decision_and_clears_selection(bool beforeDecision)
    {
        var document = await ReviewAsync(await PreparedDocumentAsync());
        var operation = Guid.NewGuid();
        await Expect(
            HttpStatusCode.Accepted,
            Publish(
                document.DocumentId,
                document.Versions[0].DocumentVersionId,
                new(document.Revision, 1, "Ready", "Publish."),
                operation
            )
        );
        if (!beforeDecision)
        {
            await ProcessPublicationAsync(operation);
        }

        Env.Dependencies.DependencyRevision = 2;
        await ReconcileAsync();
        if (beforeDecision)
        {
            await ProcessPublicationAsync(operation);
        }

        document = await DocumentAsync(document.DocumentId);
        Assert.That(document.CurrentVersionId, Is.Null);
        Assert.That(document.Versions[0].State, Is.EqualTo(DocumentVersionState.Stale));

        await ReconcileAsync();
        Assert.That((await DocumentAsync(document.DocumentId)).Revision, Is.EqualTo(document.Revision));
    }

    [Test]
    public async Task Withdrawal_and_selection_use_parent_and_version_CAS_without_fallback()
    {
        var document = await PublishAsync(await ReviewAsync(await PreparedDocumentAsync()));
        var version = document.Versions[0];

        document = await Read<DocumentResponse>(
            ChangeVersion(
                "clear",
                document.DocumentId,
                version.DocumentVersionId,
                new(document.Revision, version.Revision, "Clear.")
            )
        );
        Assert.That(document.CurrentVersionId, Is.Null);

        document = await Read<DocumentResponse>(
            ChangeVersion(
                "select",
                document.DocumentId,
                version.DocumentVersionId,
                new(document.Revision, version.Revision, "Select explicitly.")
            )
        );
        await Expect(
            HttpStatusCode.Conflict,
            ChangeVersion(
                "withdraw",
                document.DocumentId,
                version.DocumentVersionId,
                new(1, version.Revision, "Stale caller.")
            )
        );

        document = await Read<DocumentResponse>(
            ChangeVersion(
                "withdraw",
                document.DocumentId,
                version.DocumentVersionId,
                new(document.Revision, version.Revision, "Withdraw.")
            )
        );
        Assert.That(document.CurrentVersionId, Is.Null);
        Assert.That(document.Versions[0].State, Is.EqualTo(DocumentVersionState.Withdrawn));
        await Expect(
            HttpStatusCode.UnprocessableEntity,
            ChangeVersion(
                "select",
                document.DocumentId,
                version.DocumentVersionId,
                new(document.Revision, document.Versions[0].Revision, "No resurrection.")
            )
        );
    }

    [Test]
    public async Task Full_generation_review_publication_and_invalidation_commit_under_runtime_role()
    {
        var document = await PreparedDocumentAsync();
        document = await ReviewAsync(document);
        document = await PublishAsync(document);
        Assert.That(document.Versions[0].State, Is.EqualTo(DocumentVersionState.PublishedReady));

        Env.Dependencies.DependencyRevision = 2;
        await ReconcileAsync();

        document = await DocumentAsync(document.DocumentId);
        Assert.That(document.Versions[0].State, Is.EqualTo(DocumentVersionState.Stale));
        Assert.That(document.CurrentVersionId, Is.Null);
    }

    [Test]
    public async Task Prepared_document_HTTP_review_publication_history_and_download_use_real_persistence()
    {
        var document = await PreparedDocumentAsync();
        Assert.That(document.Versions, Has.Length.EqualTo(1));
        var version = document.Versions[0];

        document = await Read<DocumentResponse>(
            ChangeVersion(
                "review",
                document.DocumentId,
                version.DocumentVersionId,
                new(document.Revision, version.Revision, "HTTP administrator review")
            )
        );
        Assert.That(document.Versions, Has.Length.EqualTo(1));
        version = document.Versions[0];
        Assert.That(version.Reviewed, Is.True);

        document = await Read<DocumentResponse>(
            Publish(
                document.DocumentId,
                version.DocumentVersionId,
                new(document.Revision, version.Revision, "Review", "HTTP review-only publication")
            )
        );
        Assert.That(document.Versions, Has.Length.EqualTo(1));
        Assert.That(document.Versions[0].State, Is.EqualTo(DocumentVersionState.PublishedReview));

        var listed = await DocumentsAsync();
        Assert.That(listed, Has.Length.EqualTo(1));
        Assert.That(listed[0].DocumentId, Is.EqualTo(document.DocumentId));
        Assert.That(await HistoryAsync(document.DocumentId), Has.Length.GreaterThanOrEqualTo(3));

        var download = await Read<DocumentDownloadResponse>(RequestDownload(document.DocumentId));
        using (var content = await FollowDownload(download))
        {
            Assert.That(content.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(content.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/pdf"));
            Assert.That(content.Headers.GetValues("X-Content-Type-Options"), Is.EqualTo(new[] { "nosniff" }));
            Assert.That(await content.Content.ReadAsStringAsync(), Does.StartWith("%PDF"));
        }

        await Expect(HttpStatusCode.NotFound, GetDocument(document.DocumentId, Guid.NewGuid()));
        await Expect(
            HttpStatusCode.Unauthorized,
            SendAnonymous(HttpMethod.Get, $"/api/v1/documents/{document.DocumentId}{Scope}")
        );
    }
}
