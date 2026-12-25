namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>Everything this service stores as JSON is written in one form: camel case names and enum names as text.</summary>
[TestFixture, Category("Unit")]
public sealed class StoredJsonTests
{
    [Test]
    public void Names_are_camel_case_and_enum_values_are_text()
    {
        var fileId = Guid.Parse("0f8a2f2e-6f0c-4c51-8f8b-6d3a8f3f2b11");

        var json = StoredJson.Serialize(new FileDto(fileId, ScanStatus.Clean, "abc", 3));

        Assert.That(
            json,
            Is.EqualTo(
                """{"fileId":"0f8a2f2e-6f0c-4c51-8f8b-6d3a8f3f2b11","scanStatus":"Clean","sha256":"abc","byteLength":3}"""
            )
        );
    }

    [Test]
    public void What_was_written_is_read_back_equal()
    {
        var dto = new FileDto(Guid.NewGuid(), ScanStatus.Rejected, "abc", 3);

        Assert.That(StoredJson.Deserialize<FileDto>(StoredJson.Serialize(dto)), Is.EqualTo(dto));
    }

    [Test]
    public void A_stored_null_is_not_an_answer()
    {
        var exception = Assert.Throws<ServiceUnavailableException>(() => StoredJson.Deserialize<FileDto>("null"));

        Assert.That(exception!.Message, Is.EqualTo(ErrorMessages.StoredAnswerNotValid));
    }
}
