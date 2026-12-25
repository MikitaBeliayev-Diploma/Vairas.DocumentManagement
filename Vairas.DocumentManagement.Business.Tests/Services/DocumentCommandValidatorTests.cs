namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>The checks every command shares: IDs, texts, revisions, files and the exact names of enum values.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentCommandValidatorTests
{
    [Test]
    public void An_empty_id_is_a_bad_request()
    {
        Assert.Throws<BadRequestException>(() => DocumentCommandValidator.RequireId(Guid.Empty));
        Assert.DoesNotThrow(() => DocumentCommandValidator.RequireId(Guid.NewGuid()));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void A_blank_text_is_a_bad_request(string? text)
    {
        Assert.Throws<BadRequestException>(() => DocumentCommandValidator.RequireText(text));
    }

    [Test]
    public void A_text_may_be_as_long_as_its_column_and_no_longer()
    {
        Assert.DoesNotThrow(() =>
            DocumentCommandValidator.RequireText(new string('a', StateEventMetadata.ReasonMaxLength))
        );
        Assert.Throws<BadRequestException>(() =>
            DocumentCommandValidator.RequireText(new string('a', StateEventMetadata.ReasonMaxLength + 1))
        );
        Assert.DoesNotThrow(() => DocumentCommandValidator.RequireText("abc", maxLength: 3));
        Assert.Throws<BadRequestException>(() => DocumentCommandValidator.RequireText("abcd", maxLength: 3));
    }

    [Test]
    public void A_revision_other_than_the_expected_one_is_a_conflict()
    {
        Assert.DoesNotThrow(() => DocumentCommandValidator.RequireRevision(4, 4));
        var exception = Assert.Throws<ConflictException>(() => DocumentCommandValidator.RequireRevision(5, 4));
        Assert.That(exception!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
    }

    [TestCase(ScanStatus.Clean, FilePurpose.Template, true)]
    [TestCase(ScanStatus.Clean, FilePurpose.SignedCopy, false)]
    [TestCase(ScanStatus.Pending, FilePurpose.Template, false)]
    [TestCase(ScanStatus.Rejected, FilePurpose.Template, false)]
    public void Only_a_clean_file_of_the_right_purpose_is_usable(
        ScanStatus scanStatus,
        FilePurpose purpose,
        bool usable
    )
    {
        var file = new FileObject
        {
            FileId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            UploadedBy = Guid.NewGuid(),
            Purpose = FilePurpose.Template,
            ScanStatus = scanStatus,
        };

        if (usable)
        {
            Assert.DoesNotThrow(() => DocumentCommandValidator.RequireUsable(file, purpose));
        }
        else
        {
            var exception = Assert.Throws<UnprocessableEntityException>(() =>
                DocumentCommandValidator.RequireUsable(file, purpose)
            );
            Assert.That(exception!.Message, Is.EqualTo(ErrorMessages.CleanFileRequired));
        }
    }

    [TestCase("TrainingContract", DocumentKind.TrainingContract)]
    [TestCase("PracticalJournal", DocumentKind.PracticalJournal)]
    [TestCase("CompletionReport", DocumentKind.CompletionReport)]
    public void A_kind_is_read_from_its_exact_name(string name, DocumentKind expected)
    {
        Assert.That(DocumentCommandValidator.ParseKind(name), Is.EqualTo(expected));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("practicalJournal")]
    [TestCase("1")]
    [TestCase("PracticalJournal ")]
    [TestCase("Certificate")]
    public void A_kind_that_is_not_an_exact_name_is_a_bad_request(string? name)
    {
        Assert.Throws<BadRequestException>(() => DocumentCommandValidator.ParseKind(name));
    }
}
