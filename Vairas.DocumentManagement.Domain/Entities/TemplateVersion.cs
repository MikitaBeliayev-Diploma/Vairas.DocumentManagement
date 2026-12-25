namespace Vairas.DocumentManagement.Domain.Entities;

/// <summary>One uploaded file of a template. The file never changes; only the status does.</summary>
public sealed class TemplateVersion
{
    public required Guid TemplateVersionId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid TemplateId { get; init; }
    public int VersionNo { get; init; }
    public TemplateVersionStatus Status { get; set; } = TemplateVersionStatus.Draft;
    public required Guid FileId { get; init; }
    public required Guid CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Only a draft can become active, and an archived version never comes back.</summary>
    public bool CanBeActivated => Status == TemplateVersionStatus.Draft;

    public bool IsArchived => Status == TemplateVersionStatus.Archived;

    /// <summary>Documents are generated only from the active version.</summary>
    public bool IsActive => Status == TemplateVersionStatus.Active;

    public void Activate()
    {
        Status = TemplateVersionStatus.Active;
    }

    public void Archive()
    {
        Status = TemplateVersionStatus.Archived;
    }
}
