namespace Vairas.DocumentManagement.Business.Tests.Constants;

/// <summary>The events this service listens to, each from the service that owns it.</summary>
[TestFixture, Category("Unit")]
public sealed class SourceEventsTests
{
    [TestCase("learning", "TrainingEvidenceInvalidated", true)]
    [TestCase("learning", "PracticalRecordConfirmed", true)]
    [TestCase("learning", "PracticalRecordRevised", true)]
    [TestCase("school", "StudentEnrollmentStarted", true)]
    [TestCase("school", "StudentEnrollmentCompleted", true)]
    [TestCase("school", "StudentEnrollmentEnded", true)]
    [TestCase("school", "TrainingEvidenceInvalidated", false)]
    [TestCase("learning", "StudentEnrollmentStarted", false)]
    [TestCase("learning", "Unknown", false)]
    [TestCase("scheduling", "PracticalRecordConfirmed", false)]
    [TestCase("Learning", "PracticalRecordConfirmed", false)]
    public void An_event_is_supported_only_from_its_own_producer(string producer, string eventType, bool supported)
    {
        Assert.That(SourceEvents.IsSupported(producer, eventType), Is.EqualTo(supported));
    }

    [Test]
    public void The_names_other_services_and_stored_rows_rely_on_do_not_change()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SourceEvents.SupportedVersion, Is.EqualTo(1));
            Assert.That(
                CommandNames.GenerateDocument(DocumentKind.PracticalJournal),
                Is.EqualTo("Generate:PracticalJournal")
            );
            Assert.That(
                CommandNames.GenerateDocument(DocumentKind.CompletionReport),
                Is.EqualTo("Generate:CompletionReport")
            );
            Assert.That(ArtifactFormats.IsKnown("pdf"), Is.True);
            Assert.That(ArtifactFormats.IsKnown("docx"), Is.True);
            Assert.That(ArtifactFormats.IsKnown("PDF"), Is.False);
            Assert.That(ArtifactFormats.IsKnown("txt"), Is.False);
            Assert.That(RenderBasisSchema.Version, Is.EqualTo("document-basis-v1"));
        });
    }
}
