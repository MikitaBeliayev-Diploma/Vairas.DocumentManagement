namespace Vairas.DocumentManagement.Domain.Tests.Entities;

/// <summary>A document and its versions: the selection and the revision always change together.</summary>
[TestFixture, Category("Unit")]
public sealed class TrainingDocumentTests
{
    [Test]
    public void Selecting_and_clearing_the_current_version_raise_the_revision()
    {
        var document = NewDocument();
        var versionId = Guid.NewGuid();

        document.SelectVersion(versionId);
        Assert.That(document.CurrentVersionId, Is.EqualTo(versionId));
        Assert.That(document.Revision, Is.EqualTo(2));

        document.ClearCurrentVersion();
        Assert.That(document.CurrentVersionId, Is.Null);
        Assert.That(document.Revision, Is.EqualTo(3));
    }

    [Test]
    public void Losing_the_current_version_clears_the_selection()
    {
        var document = NewDocument();
        var versionId = Guid.NewGuid();
        document.SelectVersion(versionId);

        document.RecordLossOf(versionId);

        Assert.That(document.CurrentVersionId, Is.Null);
        Assert.That(document.Revision, Is.EqualTo(3));
    }

    [Test]
    public void Losing_another_version_keeps_the_selection_and_still_raises_the_revision()
    {
        var document = NewDocument();
        var versionId = Guid.NewGuid();
        document.SelectVersion(versionId);

        document.RecordLossOf(Guid.NewGuid());

        Assert.That(document.CurrentVersionId, Is.EqualTo(versionId));
        Assert.That(document.Revision, Is.EqualTo(3));
    }

    [Test]
    public void A_new_version_is_prepared_and_hidden_from_readers()
    {
        var version = NewVersion();

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(DocumentVersionState.Prepared));
            Assert.That(version.Revision, Is.EqualTo(1));
            Assert.That(version.IsPublished, Is.False);
            Assert.That(version.IsVisibleToReaders, Is.False);
            Assert.That(version.IsRetired, Is.False);
        });
    }

    [TestCase(DocumentVersionState.Indeterminate, false, false, false)]
    [TestCase(DocumentVersionState.PublishedReview, true, true, false)]
    [TestCase(DocumentVersionState.PublishedReady, true, true, false)]
    [TestCase(DocumentVersionState.Stale, false, true, true)]
    [TestCase(DocumentVersionState.Withdrawn, false, true, true)]
    public void Moving_to_a_state_raises_the_revision_and_decides_who_sees_the_version(
        DocumentVersionState state,
        bool published,
        bool visibleToReaders,
        bool retired
    )
    {
        var version = NewVersion();

        version.MoveTo(state);

        Assert.Multiple(() =>
        {
            Assert.That(version.State, Is.EqualTo(state));
            Assert.That(version.Revision, Is.EqualTo(2));
            Assert.That(version.IsPublished, Is.EqualTo(published));
            Assert.That(version.IsVisibleToReaders, Is.EqualTo(visibleToReaders));
            Assert.That(version.IsRetired, Is.EqualTo(retired));
        });
    }

    [Test]
    public void A_version_asks_the_rules_of_its_life_cycle_before_a_change()
    {
        var version = NewVersion();
        Assert.That(version.CanBecome(DocumentVersionState.Withdrawn), Is.True);

        version.MoveTo(DocumentVersionState.Withdrawn);

        Assert.That(version.CanBecome(DocumentVersionState.Withdrawn), Is.False);
        Assert.That(version.CanBecome(DocumentVersionState.PublishedReview), Is.False);
    }

    private static TrainingDocument NewDocument()
    {
        return new()
        {
            DocumentId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            EnrollmentId = Guid.NewGuid(),
            Kind = DocumentKind.PracticalJournal,
        };
    }

    private static DocumentVersion NewVersion()
    {
        return new()
        {
            DocumentVersionId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            DocumentId = Guid.NewGuid(),
            EnrollmentId = Guid.NewGuid(),
            VersionNo = 1,
            TemplateVersionId = Guid.NewGuid(),
            EvidenceSnapshotId = Guid.NewGuid(),
            RenderedFileId = Guid.NewGuid(),
            BasisFileId = Guid.NewGuid(),
            GeneratedBy = Guid.NewGuid(),
        };
    }
}
