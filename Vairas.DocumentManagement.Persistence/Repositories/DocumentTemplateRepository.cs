namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class DocumentTemplateRepository(DocumentDbContext db) : IDocumentTemplateRepository
{
    public Task<DocumentTemplate?> FindAsync(Guid schoolId, Guid templateId, CancellationToken ct)
    {
        return db.DocumentTemplates.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.TemplateId == templateId, ct);
    }

    public async Task<IReadOnlyList<DocumentTemplate>> ListAsync(Guid schoolId, CancellationToken ct)
    {
        return await db.DocumentTemplates.Where(x => x.SchoolId == schoolId).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<DocumentTemplate>> ListActiveAsync(
        Guid schoolId,
        DocumentKind kind,
        Guid? templateId,
        CancellationToken ct
    )
    {
        return await db
            .DocumentTemplates.Where(x =>
                x.SchoolId == schoolId
                && x.Kind == kind
                && x.ActiveVersionId != null
                && (templateId == null || x.TemplateId == templateId)
            )
            .ToArrayAsync(ct);
    }

    public Task<TemplateVersion?> FindVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct)
    {
        return db.TemplateVersions.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.TemplateVersionId == versionId,
            ct
        );
    }

    public async Task<IReadOnlyList<TemplateVersion>> ListVersionsAsync(
        Guid schoolId,
        Guid templateId,
        CancellationToken ct
    )
    {
        return await db
            .TemplateVersions.Where(x => x.SchoolId == schoolId && x.TemplateId == templateId)
            .ToArrayAsync(ct);
    }

    public void Add(DocumentTemplate template)
    {
        db.DocumentTemplates.Add(template);
    }

    public void AddVersion(TemplateVersion version)
    {
        db.TemplateVersions.Add(version);
    }
}
