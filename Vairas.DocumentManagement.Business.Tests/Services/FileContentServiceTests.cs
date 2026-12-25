namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>The bytes of a file: they are stored before the record, scanned after it, and checked on every read.</summary>
[TestFixture, Category("Unit")]
public sealed class FileContentServiceTests : BusinessTestBase
{
    private static readonly byte[] Bytes = "%PDF-synthetic"u8.ToArray();

    [Test]
    public async Task Reading_returns_the_bytes_that_match_the_record()
    {
        var file = GivenFile(FilePurpose.Rendered, content: Bytes);

        Assert.That(await Content.ReadAsync(file, default), Is.EqualTo(Bytes));
        Storage.Verify(x => x.GetAsync(file.StorageKey, Bytes.LongLength, It.IsAny<CancellationToken>()), Times.Once());
    }

    [Test]
    public void Bytes_of_another_size_or_checksum_are_not_given_out()
    {
        var file = GivenFile(FilePurpose.Rendered, content: Bytes);

        StoredFiles[file.StorageKey] = [.. Bytes, 0];
        AssertThrows<ServiceUnavailableException>(
            () => Content.ReadAsync(file, default),
            ErrorMessages.FileIntegrityFailure
        );

        StoredFiles[file.StorageKey] = "%PDF-synthetiC"u8.ToArray();
        AssertThrows<ServiceUnavailableException>(
            () => Content.ReadAsync(file, default),
            ErrorMessages.FileIntegrityFailure
        );
    }

    [Test]
    public async Task Saving_stores_the_bytes_records_the_file_and_scans_it()
    {
        var file = await Content.SaveAsync(School, Admin, FilePurpose.SignedCopy, Bytes, MediaTypes.Pdf, default);

        Assert.Multiple(() =>
        {
            Assert.That(Files.Single(), Is.SameAs(file));
            Assert.That(file.SchoolId, Is.EqualTo(School));
            Assert.That(file.StorageKey, Is.EqualTo($"{School:D}/{file.FileId:D}"));
            Assert.That(StoredFiles[file.StorageKey], Is.EqualTo(Bytes));
            Assert.That(file.Purpose, Is.EqualTo(FilePurpose.SignedCopy));
            Assert.That(file.Sha256, Is.EqualTo(DocumentRules.Digest(Bytes)));
            Assert.That(file.ByteLength, Is.EqualTo(Bytes.LongLength));
            Assert.That(file.MediaType, Is.EqualTo(MediaTypes.Pdf));
            Assert.That(file.UploadedBy, Is.EqualTo(Admin));
            Assert.That(file.UploadedAt, Is.EqualTo(Start));
            Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Clean));
            // The record, then the scan (read, verdict), then the answer: no transaction is open during the scan.
            Assert.That(
                Transactions,
                Is.EqualTo(new[] { (School, true), (School, false), (School, true), (School, false) })
            );
        });
        VerifyCommitted(Times.Exactly(2));
    }

    [Test]
    public void The_bytes_are_stored_before_the_file_is_recorded()
    {
        Storage
            .Setup(x =>
                x.PutAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new ServiceUnavailableException());

        Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Content.SaveAsync(School, Admin, FilePurpose.SignedCopy, Bytes, MediaTypes.Pdf, default)
        );

        Assert.That(Files, Is.Empty);
        Assert.That(Transactions, Is.Empty);
    }

    [Test]
    public async Task A_rejected_file_is_recorded_as_rejected()
    {
        ScanVerdict = ScanStatus.Rejected;

        var file = await Content.SaveAsync(School, Admin, FilePurpose.Template, Bytes, MediaTypes.Docx, default);

        Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Rejected));
    }

    [Test]
    public async Task A_scan_without_a_verdict_leaves_the_file_waiting()
    {
        ScanVerdict = ScanStatus.Pending;
        var file = GivenFile(FilePurpose.Template, ScanStatus.Pending);

        await Content.ScanAsync(School, file.FileId, default);

        Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Pending));
        Assert.That(Transactions, Is.EqualTo(new[] { (School, false) }));
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task A_file_that_has_a_verdict_is_not_scanned_again()
    {
        var file = GivenFile(FilePurpose.Template, ScanStatus.Rejected);

        await Content.ScanAsync(School, file.FileId, default);

        Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Rejected));
        Scanner.VerifyNoOtherCalls();
    }

    [Test]
    public async Task A_verdict_that_arrives_after_another_one_does_not_replace_it()
    {
        var file = GivenFile(FilePurpose.Template, ScanStatus.Pending);
        Scanner
            .Setup(x => x.ScanAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback(() => file.RecordScan(ScanStatus.Rejected))
            .ReturnsAsync(ScanStatus.Clean);

        await Content.ScanAsync(School, file.FileId, default);

        Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Rejected));
        VerifyCommitted(Times.Never());
    }

    [Test]
    public void A_file_that_does_not_exist_cannot_be_scanned()
    {
        Assert.ThrowsAsync<NotFoundException>(() => Content.ScanAsync(School, Guid.NewGuid(), default));
    }
}
