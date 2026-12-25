namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>Document templates of a school: the catalogue, immutable versions, activation and idempotent commands.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class TemplateApiTests : IntegrationTestBase
{
    [Test]
    public async Task Template_commands_replay_original_outcome_after_later_changes()
    {
        var key = Guid.NewGuid();
        var first = await Read<TemplateResponse>(
            CreateTemplate("PracticalJournal", "Original", key),
            HttpStatusCode.Created
        );
        var renamed = await Read<TemplateResponse>(RenameTemplate(first.TemplateId, "Changed", 1));

        // A repeated command is answered 200 with the stored answer of the first request, not 201.
        var replay = await Read<TemplateResponse>(CreateTemplate("PracticalJournal", "Original", key));

        Assert.That(replay.Name, Is.EqualTo("Original"));
        Assert.That(renamed.Revision, Is.EqualTo(2));
        await Expect(HttpStatusCode.Conflict, CreateTemplate("PracticalJournal", "Other", key));
        await Expect(
            HttpStatusCode.Conflict,
            CreateTemplate("PracticalJournal", "Original", key, Env.TokenOfAnotherUser())
        );
        Assert.That(await TemplatesAsync(), Has.Length.EqualTo(1));
        Assert.That((await TemplateAsync(first.TemplateId)).Name, Is.EqualTo("Changed"));
    }

    [TestCase("", "Name")]
    [TestCase("Other", "Name")]
    [TestCase("TrainingContract", "")]
    public async Task Invalid_template_configuration_is_rejected(string kind, string name)
    {
        await Expect(HttpStatusCode.BadRequest, CreateTemplate(kind, name));
    }

    [Test]
    public async Task Missing_operation_and_expired_admission_are_rejected()
    {
        await Expect(HttpStatusCode.BadRequest, CreateTemplate("PracticalJournal", "A", Guid.Empty));

        // The request takes long: the user was admitted for 30 seconds and every look at the clock costs 40.
        Env.TimePerClockReading = TimeSpan.FromSeconds(40);
        await Expect(HttpStatusCode.ServiceUnavailable, Send(HttpMethod.Get, Templates));
        Env.TimePerClockReading = TimeSpan.Zero;

        await Expect(
            HttpStatusCode.BadRequest,
            Send(HttpMethod.Get, $"/api/v1/schools/{Guid.Empty}/document-templates")
        );
    }

    [Test]
    public async Task Competing_template_updates_leave_no_stale_child_effect()
    {
        var template = await ActiveTemplateAsync();
        await Expect(HttpStatusCode.Conflict, RenameTemplate(template.TemplateId, "Wrong", 1));
        var upload = await Read<FileResponse>(
            Upload("Template", "Another template"u8.ToArray()),
            HttpStatusCode.Created
        );
        await Expect(HttpStatusCode.Conflict, AddVersion(template.TemplateId, upload.FileId, 1));

        var after = await TemplateAsync(template.TemplateId);
        Assert.That(after.Versions, Has.Length.EqualTo(1));
        Assert.That(after.Revision, Is.EqualTo(template.Revision));

        after = await Read<TemplateResponse>(
            Archive(template.TemplateId, template.Versions[0].TemplateVersionId, template.Revision, "Retire.")
        );
        Assert.That(after.ActiveVersionId, Is.Null);
        await Expect(
            HttpStatusCode.UnprocessableEntity,
            Activate(template.TemplateId, template.Versions[0].TemplateVersionId, after.Revision, "No resurrection.")
        );
    }

    [Test]
    public async Task Activation_archives_previous_version_and_keeps_immutable_files()
    {
        var template = await ActiveTemplateAsync();
        var file = await Read<FileResponse>(Upload("Template", "New template"u8.ToArray()), HttpStatusCode.Created);
        var key = Guid.NewGuid();
        var expectedRevision = template.Revision;
        template = await Read<TemplateResponse>(
            AddVersion(template.TemplateId, file.FileId, expectedRevision, key),
            HttpStatusCode.Created
        );

        // The same command again: 200 with the stored answer, although the revision has moved on.
        await Expect(HttpStatusCode.OK, AddVersion(template.TemplateId, file.FileId, expectedRevision, key));

        template = await Read<TemplateResponse>(
            Activate(template.TemplateId, template.Versions[^1].TemplateVersionId, template.Revision, "Replace.")
        );
        Assert.That(template.Versions[0].Status, Is.EqualTo(TemplateVersionStatus.Archived));
        Assert.That(template.Versions[1].Status, Is.EqualTo(TemplateVersionStatus.Active));
        await Expect(
            HttpStatusCode.NotFound,
            Archive(Guid.NewGuid(), template.Versions[1].TemplateVersionId, 1, "Wrong owner.")
        );
    }

    [Test]
    public async Task User_activity_and_school_authority_are_checked_again_on_replay()
    {
        var key = Guid.NewGuid();
        await Expect(HttpStatusCode.Created, CreateTemplate("PracticalJournal", "A", key));

        Env.Dependencies.UsersActive = false;
        await Expect(HttpStatusCode.Forbidden, CreateTemplate("PracticalJournal", "A", key));

        Env.Dependencies.UsersActive = true;
        Env.Dependencies.Administrator = false;
        await Expect(HttpStatusCode.Forbidden, Send(HttpMethod.Get, Templates));

        Env.Dependencies.Available = false;
        await Expect(HttpStatusCode.ServiceUnavailable, Send(HttpMethod.Get, Templates));
    }

    [Test]
    public async Task Template_HTTP_commands_preserve_idempotency_validation_and_revision_conflicts()
    {
        var key = Guid.NewGuid();
        using var created = await CreateTemplate("PracticalJournal", "HTTP template", key);
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var template = (await created.Content.ReadFromJsonAsync<TemplateResponse>(Json))!;
        Assert.That(created.Headers.Location, Is.Not.Null);

        var replay = await Read<TemplateResponse>(CreateTemplate("PracticalJournal", "HTTP template", key));
        Assert.That(replay with { Versions = template.Versions }, Is.EqualTo(template));

        await Expect(HttpStatusCode.Conflict, CreateTemplate("PracticalJournal", "Different payload", key));
        await Expect(
            HttpStatusCode.BadRequest,
            Send(HttpMethod.Post, Templates, new CreateTemplateRequest("PracticalJournal", "HTTP template"))
        );

        await Expect(HttpStatusCode.OK, RenameTemplate(template.TemplateId, "Renamed", template.Revision));
        await Expect(HttpStatusCode.Conflict, RenameTemplate(template.TemplateId, "Stale", template.Revision));

        var items = await TemplatesAsync();
        Assert.That(items, Has.Length.EqualTo(1));
        Assert.That(items[0].Name, Is.EqualTo("Renamed"));
        Assert.That((await TemplateAsync(template.TemplateId)).Name, Is.EqualTo("Renamed"));
    }

    [Test]
    public async Task Template_lifecycle_runs_through_controller_service_and_row_level_security_with_idempotent_replay()
    {
        var key = Guid.NewGuid();
        var template = await Read<TemplateResponse>(
            CreateTemplate("PracticalJournal", "API template", key),
            HttpStatusCode.Created
        );
        Assert.That(template.SchoolId, Is.EqualTo(Env.School));

        var replay = await Read<TemplateResponse>(CreateTemplate("PracticalJournal", "API template", key));
        Assert.That(replay.TemplateId, Is.EqualTo(template.TemplateId));
        await Expect(HttpStatusCode.Conflict, CreateTemplate("PracticalJournal", "Different", key));

        Assert.That((await TemplatesAsync()).Select(x => x.TemplateId), Does.Contain(template.TemplateId));
        await Expect(HttpStatusCode.OK, Send(HttpMethod.Get, $"{Templates}/{template.TemplateId}"));

        // Another school's scope never sees it (row-level security under the runtime role).
        await Expect(
            HttpStatusCode.NotFound,
            Send(HttpMethod.Get, $"/api/v1/schools/{Guid.NewGuid()}/document-templates/{template.TemplateId}")
        );

        var renamed = await Read<TemplateResponse>(RenameTemplate(template.TemplateId, "Renamed", template.Revision));
        Assert.That(renamed.Name, Is.EqualTo("Renamed"));
        await Expect(HttpStatusCode.Conflict, RenameTemplate(template.TemplateId, "Stale", template.Revision));
    }

    [Test]
    public async Task Concurrent_stale_commands_leave_one_parent_revision_and_one_new_child()
    {
        var template = await ActiveTemplateAsync();
        var file = await Read<FileResponse>(Upload("Template", "new bytes"u8.ToArray()), HttpStatusCode.Created);

        async Task<bool> AddAsync()
        {
            using var response = await AddVersion(template.TemplateId, file.FileId, template.Revision);
            if (response.StatusCode == HttpStatusCode.Created)
            {
                return true;
            }

            Assert.That(
                response.StatusCode,
                Is.EqualTo(HttpStatusCode.Conflict),
                await response.Content.ReadAsStringAsync()
            );
            return false;
        }

        var results = await Task.WhenAll(AddAsync(), AddAsync());

        Assert.That(results.Count(added => added), Is.EqualTo(1));
        var after = await TemplateAsync(template.TemplateId);
        Assert.That(after.Revision, Is.EqualTo(template.Revision + 1));
        Assert.That(after.Versions, Has.Length.EqualTo(2));
    }
}
