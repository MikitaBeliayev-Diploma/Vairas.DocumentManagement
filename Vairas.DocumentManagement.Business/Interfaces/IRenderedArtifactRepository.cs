namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IRenderedArtifactRepository
{
    Task<IReadOnlyList<RenderedArtifact>> ListByVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct);
    Task<RenderedArtifact?> FindByVersionAsync(Guid schoolId, Guid versionId, string format, CancellationToken ct);
    Task<RenderedArtifact?> FindByContractAsync(Guid schoolId, Guid contractId, string format, CancellationToken ct);
    void Add(RenderedArtifact artifact);
}
