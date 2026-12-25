namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>Who may read training documents, and how messages about changed evidence are handled.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class TrainingDocumentApiTests : IntegrationTestBase
{
    [Test]
    public async Task Students_and_assigned_teachers_cannot_see_unpublished_versions_or_admin_commands()
    {
        var document = await PreparedDocumentAsync();
        Env.Dependencies.Administrator = false;
        Env.Dependencies.Self = true;
        Assert.That(await DocumentsAsync(), Is.Empty);
        await Expect(HttpStatusCode.NotFound, GetDocument(document.DocumentId));
        await Expect(
            HttpStatusCode.Forbidden,
            ChangeVersion(
                "review",
                document.DocumentId,
                document.Versions[0].DocumentVersionId,
                new(document.Revision, 1, "Not admin.")
            )
        );

        Env.Dependencies.Administrator = true;
        document = await PublishAsync(await ReviewAsync(document));
        Env.Dependencies.Administrator = false;
        Env.Dependencies.Self = false;
        Env.Dependencies.AssignedTeacher = true;

        // AC-039/042: a published journal or report stays an administrative document; neither the assigned
        // teacher nor the learner reads it.
        Assert.That(await DocumentsAsync(), Is.Empty);
        await Expect(HttpStatusCode.NotFound, GetDocument(document.DocumentId));

        Env.Dependencies.AssignedTeacher = false;
        Env.Dependencies.Self = true;
        Assert.That(await DocumentsAsync(), Is.Empty);

        Env.Dependencies.Self = false;
        await Expect(HttpStatusCode.NotFound, GetDocument(document.DocumentId));
    }

    [Test]
    public async Task Inbox_duplicates_and_old_revision_hints_do_not_rewind_or_duplicate_audit()
    {
        var document = await PublishAsync(await ReviewAsync(await PreparedDocumentAsync()));
        Env.Dependencies.DependencyRevision = 3;
        var message = new SourceEvent(
            Guid.NewGuid(),
            "learning",
            "TrainingEvidenceInvalidated",
            1,
            Env.School,
            Env.Enrollment,
            Env.Enrollment,
            3,
            "{}",
            "event-correlation",
            Env.Now
        );

        await ConsumeAsync(message);
        await ConsumeAsync(message);

        var current = await DocumentAsync(document.DocumentId);
        Assert.That(current.CurrentVersionId, Is.Null);
        Assert.ThrowsAsync<ConflictException>(() => ConsumeAsync(message with { Payload = "changed" }));

        await ConsumeAsync(message with { EventId = Guid.NewGuid(), AggregateVersion = 1 });
        Assert.That((await DocumentAsync(document.DocumentId)).Revision, Is.EqualTo(current.Revision));
        Assert.ThrowsAsync<BadRequestException>(() => ConsumeAsync(message with { Producer = "unknown" }));
    }

    [Test]
    public async Task Foreign_school_cannot_read_document_or_files()
    {
        var document = await PreparedDocumentAsync();

        await Expect(HttpStatusCode.NotFound, GetDocument(document.DocumentId, Guid.NewGuid()));
        await Expect(HttpStatusCode.NotFound, RequestDownload(document.DocumentId, school: Guid.NewGuid()));
    }

    [Test]
    public async Task Training_documents_for_an_unknown_enrollment_are_empty_and_downloads_need_a_current_grant()
    {
        var enrollment = Guid.NewGuid();
        var list = await Read<DocumentResponse[]>(
            Send(HttpMethod.Get, $"/api/v1/enrollments/{enrollment}/documents{Scope}")
        );
        Assert.That(list, Is.Empty);

        await Expect(HttpStatusCode.OK, Send(HttpMethod.Get, $"/api/v1/enrollments/{enrollment}/contracts{Scope}"));
        await Expect(HttpStatusCode.NotFound, RequestDownload(Guid.NewGuid()));
        await Expect(
            HttpStatusCode.NotFound,
            Send(HttpMethod.Get, $"/api/v1/document-downloads/{Guid.NewGuid()}{Scope}")
        );
        await Expect(HttpStatusCode.NotFound, Send(HttpMethod.Get, $"/api/v1/document-jobs/{Guid.NewGuid()}{Scope}"));
    }
}
