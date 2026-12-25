namespace Vairas.DocumentManagement.Business.Interfaces;

public interface ITrainingDocumentRepository
{
    Task<TrainingDocument?> FindAsync(Guid schoolId, Guid documentId, CancellationToken ct);

    /// <summary>An enrollment has at most one document of each kind.</summary>
    Task<TrainingDocument?> FindByKindAsync(Guid schoolId, Guid enrollmentId, DocumentKind kind, CancellationToken ct);
    Task<IReadOnlyList<TrainingDocument>> ListByEnrollmentAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct);
    Task<DocumentVersion?> FindVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct);
    Task<IReadOnlyList<DocumentVersion>> ListVersionsAsync(Guid schoolId, Guid documentId, CancellationToken ct);

    /// <summary>The versions of a document that were rendered from evidence older than the given revision.</summary>
    Task<IReadOnlyList<DocumentVersion>> ListVersionsBeforeRevisionAsync(
        Guid schoolId,
        Guid documentId,
        long dependencyRevision,
        CancellationToken ct
    );
    Task<bool> IsReviewedAsync(Guid schoolId, Guid versionId, CancellationToken ct);
    void Add(TrainingDocument document);
    void AddVersion(DocumentVersion version);
    void AddReview(DocumentReview review);
}
