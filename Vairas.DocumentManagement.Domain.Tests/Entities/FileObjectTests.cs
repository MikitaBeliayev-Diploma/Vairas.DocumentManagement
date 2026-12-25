namespace Vairas.DocumentManagement.Domain.Tests.Entities;

/// <summary>A stored file is usable only when it was scanned clean and serves the purpose it is asked for.</summary>
[TestFixture, Category("Unit")]
public sealed class FileObjectTests
{
    [Test]
    public void A_new_file_awaits_its_scan_and_is_not_usable()
    {
        var file = NewFile(FilePurpose.Template);

        Assert.That(file.ScanStatus, Is.EqualTo(ScanStatus.Pending));
        Assert.That(file.IsAwaitingScan, Is.True);
        Assert.That(file.IsUsableAs(FilePurpose.Template), Is.False);
    }

    [Test]
    public void A_clean_file_is_usable_for_its_own_purpose_only()
    {
        var file = NewFile(FilePurpose.SignedCopy);

        file.RecordScan(ScanStatus.Clean);

        Assert.Multiple(() =>
        {
            Assert.That(file.IsAwaitingScan, Is.False);
            Assert.That(file.IsUsableAs(FilePurpose.SignedCopy), Is.True);
            Assert.That(file.IsUsableAs(FilePurpose.Template), Is.False);
            Assert.That(file.IsUsableAs(FilePurpose.Rendered), Is.False);
        });
    }

    [Test]
    public void A_rejected_file_is_never_usable()
    {
        var file = NewFile(FilePurpose.Template);

        file.RecordScan(ScanStatus.Rejected);

        Assert.That(file.IsAwaitingScan, Is.False);
        Assert.That(file.IsUsableAs(FilePurpose.Template), Is.False);
    }

    private static FileObject NewFile(FilePurpose purpose)
    {
        return new()
        {
            FileId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            Purpose = purpose,
            UploadedBy = Guid.NewGuid(),
        };
    }
}
