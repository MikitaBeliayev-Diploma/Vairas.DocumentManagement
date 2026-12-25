namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>Uploaded files: validation, the malware scan and what a file may be used for.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class DocumentFileApiTests : IntegrationTestBase
{
    [Test]
    public async Task Pending_upload_is_not_usable_and_scan_recovery_is_idempotent()
    {
        Env.ScanStatus = "Pending";
        var key = Guid.NewGuid();
        var file = await Read<FileResponse>(Upload("Template", "DOCX"u8.ToArray(), key), HttpStatusCode.Created);
        Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Pending));

        // The same upload again: 200 with the stored answer, not a second file.
        await Expect(HttpStatusCode.OK, Upload("Template", "DOCX"u8.ToArray(), key));

        var template = await Read<TemplateResponse>(CreateTemplate("PracticalJournal", "A"), HttpStatusCode.Created);
        await Expect(
            HttpStatusCode.UnprocessableEntity,
            AddVersion(template.TemplateId, file.FileId, template.Revision)
        );

        await ScanFileAsync(file.FileId);
        Env.ScanStatus = "Clean";
        await ScanFileAsync(file.FileId);
        await ScanFileAsync(file.FileId);

        Assert.That((await FileAsync(file.FileId)).ScanStatus, Is.EqualTo(ScanStatus.Clean));
    }

    [Test]
    public async Task Rejected_and_invalid_files_never_become_artifact_references()
    {
        Env.ScanStatus = "Rejected";
        var file = await Read<FileResponse>(Upload("SignedCopy", "%PDF-1.7 test"u8.ToArray()), HttpStatusCode.Created);
        Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Rejected));

        await Expect(HttpStatusCode.BadRequest, Upload("SignedCopy", "not pdf"u8.ToArray()));
        await Expect(HttpStatusCode.BadRequest, Upload("Rendered", [1]));
        await Expect(HttpStatusCode.BadRequest, Upload("Template", []));
    }

    [Test]
    public async Task Upload_is_validated_scanned_and_returned_without_storage_keys()
    {
        var uploaded = await ReadText(Upload("Template", "DOCX fixture"u8.ToArray()), HttpStatusCode.Created);
        var file = JsonSerializer.Deserialize<FileResponse>(uploaded, Json)!;
        Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Clean));
        Assert.That(file.Sha256, Has.Length.EqualTo(64));
        Assert.That(uploaded, Does.Not.Contain("blob").IgnoreCase);

        await Expect(
            HttpStatusCode.OK,
            Send(HttpMethod.Get, $"/api/v1/schools/{Env.School}/document-files/{file.FileId}")
        );
        await Expect(HttpStatusCode.BadRequest, Upload("Template", []));
    }
}
