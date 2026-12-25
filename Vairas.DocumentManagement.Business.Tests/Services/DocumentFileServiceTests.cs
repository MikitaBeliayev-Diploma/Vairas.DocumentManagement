namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>Uploads of an administrator: a template is a DOCX the renderer accepts, a signed copy is a PDF.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentFileServiceTests : BusinessTestBase
{
    private static readonly byte[] Docx = "synthetic-docx"u8.ToArray();
    private static readonly byte[] Pdf = "%PDF-synthetic"u8.ToArray();

    [Test]
    public async Task A_template_is_checked_by_the_renderer_stored_as_docx_and_answered_with_its_scan_status()
    {
        var command = Upload("Template", Docx);

        var answer = await FileService.UploadFileAsync(command, Actor, default);

        var file = Files.Single();
        Assert.Multiple(() =>
        {
            Assert.That(answer.Replayed, Is.False);
            Assert.That(answer.Value, Is.EqualTo(new FileDto(file.FileId, ScanStatus.Clean, file.Sha256, Docx.Length)));
            Assert.That(file.Purpose, Is.EqualTo(FilePurpose.Template));
            Assert.That(file.MediaType, Is.EqualTo(MediaTypes.Docx));
            Assert.That(file.UploadedBy, Is.EqualTo(Admin));
            Assert.That(Receipts.Single().CommandId, Is.EqualTo(command.OperationId));
            Assert.That(Receipts.Single().Operation, Is.EqualTo(CommandNames.UploadFile));
            Assert.That(Receipts.Single().Status, Is.EqualTo(ReceiptStatus.Succeeded));
        });
        // The kind is not known at upload, so the template is checked without one.
        Renderer.Verify(x => x.ValidateTemplate(Docx, null), Times.Once());
    }

    [Test]
    public async Task A_signed_copy_is_stored_as_pdf_without_asking_the_renderer()
    {
        var answer = await FileService.UploadFileAsync(Upload("SignedCopy", Pdf), Actor, default);

        Assert.That(Files.Single().Purpose, Is.EqualTo(FilePurpose.SignedCopy));
        Assert.That(Files.Single().MediaType, Is.EqualTo(MediaTypes.Pdf));
        Assert.That(answer.Value.ByteLength, Is.EqualTo(Pdf.Length));
        Renderer.VerifyNoOtherCalls();
    }

    [Test]
    public void A_signed_copy_that_is_not_a_pdf_is_refused()
    {
        AssertThrows<BadRequestException>(
            () => FileService.UploadFileAsync(Upload("SignedCopy", Docx), Actor, default),
            ErrorMessages.PdfRequired
        );
        Assert.That(StoredFiles, Is.Empty);
    }

    [Test]
    public void A_template_the_renderer_refuses_is_not_stored()
    {
        Renderer
            .Setup(x => x.ValidateTemplate(It.IsAny<byte[]>(), It.IsAny<DocumentKind?>()))
            .Throws(new BadRequestException(ErrorMessages.DocxNotValid));

        AssertThrows<BadRequestException>(
            () => FileService.UploadFileAsync(Upload("Template", Docx), Actor, default),
            ErrorMessages.DocxNotValid
        );
        Assert.That(StoredFiles, Is.Empty);
    }

    [TestCase("")]
    [TestCase("template")]
    [TestCase("Rendered")]
    [TestCase("SourceBasis")]
    [TestCase("0")]
    public void Only_a_template_or_a_signed_copy_can_be_uploaded(string purpose)
    {
        AssertThrows<BadRequestException>(
            () => FileService.UploadFileAsync(Upload(purpose, Pdf), Actor, default),
            ErrorMessages.UploadNotValid
        );
    }

    [Test]
    public async Task An_empty_file_or_one_over_the_limit_is_refused()
    {
        DocumentSettings.MaxUploadBytes = Pdf.Length;

        AssertThrows<BadRequestException>(
            () => FileService.UploadFileAsync(Upload("SignedCopy", []), Actor, default),
            ErrorMessages.UploadNotValid
        );
        AssertThrows<BadRequestException>(
            () => FileService.UploadFileAsync(Upload("SignedCopy", [.. Pdf, 0]), Actor, default),
            ErrorMessages.UploadNotValid
        );
        Assert.That((await FileService.UploadFileAsync(Upload("SignedCopy", Pdf), Actor, default)).Replayed, Is.False);
    }

    [Test]
    public async Task The_same_upload_again_returns_the_saved_answer_and_stores_nothing_more()
    {
        var command = Upload("SignedCopy", Pdf);
        var first = await FileService.UploadFileAsync(command, Actor, default);

        var replay = await FileService.UploadFileAsync(command, Actor, default);

        Assert.That(replay, Is.EqualTo(first with { Replayed = true }));
        Assert.That(Files, Has.Count.EqualTo(1));
        AssertThrows<ConflictException>(
            () => FileService.UploadFileAsync(command with { Content = [.. Pdf, 1] }, Actor, default),
            ErrorMessages.IdempotencyKeyReused
        );
    }

    [Test]
    public async Task The_session_and_the_authority_are_confirmed_again_after_the_file_is_stored()
    {
        await FileService.UploadFileAsync(Upload("SignedCopy", Pdf), Actor, default);

        Assert.That(AdmissionRequests, Has.Count.EqualTo(1));
        Schools.Verify(
            x => x.GetAuthorityAsync(School, null, It.IsAny<DocumentActor>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2)
        );
    }

    [Test]
    public void Only_an_administrator_uploads_and_reads_files()
    {
        GivenStudentReader();
        var file = GivenFile(FilePurpose.SignedCopy);

        Assert.ThrowsAsync<ForbiddenException>(() =>
            FileService.UploadFileAsync(Upload("SignedCopy", Pdf), Actor, default)
        );
        Assert.ThrowsAsync<ForbiddenException>(() => FileService.GetFileAsync(School, file.FileId, Actor, default));
        Assert.That(Transactions, Is.Empty);
    }

    [Test]
    public async Task The_status_of_a_file_is_read_by_its_id()
    {
        var file = GivenFile(FilePurpose.Template, ScanStatus.Pending, Docx);

        var dto = await FileService.GetFileAsync(School, file.FileId, Actor, default);

        Assert.That(dto, Is.EqualTo(new FileDto(file.FileId, ScanStatus.Pending, file.Sha256, Docx.Length)));
        Assert.ThrowsAsync<NotFoundException>(() => FileService.GetFileAsync(School, Guid.NewGuid(), Actor, default));
    }

    private UploadFileCommand Upload(string purpose, byte[] content)
    {
        return new()
        {
            SchoolId = School,
            OperationId = Guid.NewGuid(),
            Purpose = purpose,
            Content = content,
        };
    }
}
