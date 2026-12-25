namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class RenderedArtifactRepository(DocumentDbContext db) : IRenderedArtifactRepository
{
    public async Task<IReadOnlyList<RenderedArtifact>> ListByVersionAsync(
        Guid schoolId,
        Guid versionId,
        CancellationToken ct
    )
    {
        return await db
            .RenderedArtifacts.Where(x => x.SchoolId == schoolId && x.DocumentVersionId == versionId)
            .ToArrayAsync(ct);
    }

    public Task<RenderedArtifact?> FindByVersionAsync(
        Guid schoolId,
        Guid versionId,
        string format,
        CancellationToken ct
    )
    {
        return db.RenderedArtifacts.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.DocumentVersionId == versionId && x.Format == format,
            ct
        );
    }

    public Task<RenderedArtifact?> FindByContractAsync(
        Guid schoolId,
        Guid contractId,
        string format,
        CancellationToken ct
    )
    {
        return db.RenderedArtifacts.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.ContractId == contractId && x.Format == format,
            ct
        );
    }

    public void Add(RenderedArtifact artifact)
    {
        db.RenderedArtifacts.Add(artifact);
    }
}
