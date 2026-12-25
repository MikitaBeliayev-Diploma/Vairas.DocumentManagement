namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>A template of a school for one kind of document. Its content lives in versions; at most one is active.</summary>
public sealed class DocumentTemplate
{
    public required Guid TemplateId { get; init; }
    public required Guid SchoolId { get; init; }
    public DocumentKind Kind { get; init; }
    public string Name { get; set; } = "";
    public Guid? ActiveVersionId { get; set; }
    public long Revision { get; set; } = 1;

    public bool HasActiveVersion => ActiveVersionId is not null;

    public void Rename(string name)
    {
        Name = name;
        Revision++;
    }

    /// <summary>A new version changes the template, so its revision moves on.</summary>
    public void RecordNewVersion()
    {
        Revision++;
    }

    public void Activate(Guid versionId)
    {
        ActiveVersionId = versionId;
        Revision++;
    }

    /// <summary>Archiving the active version leaves the template without one.</summary>
    public void Archive(Guid versionId)
    {
        if (ActiveVersionId == versionId)
        {
            ActiveVersionId = null;
        }

        Revision++;
    }
}
