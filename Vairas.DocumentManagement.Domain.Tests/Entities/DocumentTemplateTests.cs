namespace Vairas.DocumentManagement.Domain.Tests.Entities;

/// <summary>A template and its versions: every change raises the revision, and one version at most is active.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentTemplateTests
{
    [Test]
    public void A_new_template_has_no_active_version_at_its_first_revision()
    {
        var template = NewTemplate();

        Assert.That(template.Revision, Is.EqualTo(1));
        Assert.That(template.HasActiveVersion, Is.False);
    }

    [Test]
    public void Renaming_and_a_new_version_raise_the_revision()
    {
        var template = NewTemplate();

        template.Rename("Journal 2027");
        template.RecordNewVersion();

        Assert.That(template.Name, Is.EqualTo("Journal 2027"));
        Assert.That(template.Revision, Is.EqualTo(3));
        Assert.That(template.HasActiveVersion, Is.False);
    }

    [Test]
    public void Activating_points_the_template_at_the_version()
    {
        var template = NewTemplate();
        var versionId = Guid.NewGuid();

        template.Activate(versionId);

        Assert.That(template.ActiveVersionId, Is.EqualTo(versionId));
        Assert.That(template.HasActiveVersion, Is.True);
        Assert.That(template.Revision, Is.EqualTo(2));
    }

    [Test]
    public void Archiving_the_active_version_leaves_the_template_without_one()
    {
        var template = NewTemplate();
        var versionId = Guid.NewGuid();
        template.Activate(versionId);

        template.Archive(versionId);

        Assert.That(template.ActiveVersionId, Is.Null);
        Assert.That(template.Revision, Is.EqualTo(3));
    }

    [Test]
    public void Archiving_another_version_keeps_the_active_one()
    {
        var template = NewTemplate();
        var activeId = Guid.NewGuid();
        template.Activate(activeId);

        template.Archive(Guid.NewGuid());

        Assert.That(template.ActiveVersionId, Is.EqualTo(activeId));
        Assert.That(template.Revision, Is.EqualTo(3));
    }

    [Test]
    public void Only_a_draft_version_can_be_activated()
    {
        var version = NewVersion();
        Assert.That(version.CanBeActivated, Is.True);

        version.Activate();
        Assert.Multiple(() =>
        {
            Assert.That(version.Status, Is.EqualTo(TemplateVersionStatus.Active));
            Assert.That(version.IsActive, Is.True);
            Assert.That(version.CanBeActivated, Is.False);
            Assert.That(version.IsArchived, Is.False);
        });

        version.Archive();
        Assert.Multiple(() =>
        {
            Assert.That(version.Status, Is.EqualTo(TemplateVersionStatus.Archived));
            Assert.That(version.IsArchived, Is.True);
            Assert.That(version.IsActive, Is.False);
            Assert.That(version.CanBeActivated, Is.False);
        });
    }

    private static DocumentTemplate NewTemplate()
    {
        return new()
        {
            TemplateId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            Kind = DocumentKind.PracticalJournal,
            Name = "Journal",
        };
    }

    private static TemplateVersion NewVersion()
    {
        return new()
        {
            TemplateVersionId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            TemplateId = Guid.NewGuid(),
            VersionNo = 1,
            FileId = Guid.NewGuid(),
            CreatedBy = Guid.NewGuid(),
        };
    }
}
