namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IDocumentTemplateRepository
{
    Task<DocumentTemplate?> FindAsync(Guid schoolId, Guid templateId, CancellationToken ct);
    Task<IReadOnlyList<DocumentTemplate>> ListAsync(Guid schoolId, CancellationToken ct);

    /// <summary>The templates of a kind that have an active version; only the named one when an ID is given.</summary>
    Task<IReadOnlyList<DocumentTemplate>> ListActiveAsync(
        Guid schoolId,
        DocumentKind kind,
        Guid? templateId,
        CancellationToken ct
    );
    Task<TemplateVersion?> FindVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct);
    Task<IReadOnlyList<TemplateVersion>> ListVersionsAsync(Guid schoolId, Guid templateId, CancellationToken ct);
    void Add(DocumentTemplate template);
    void AddVersion(TemplateVersion version);
}
