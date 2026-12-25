namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class TrainingDocumentRepository(DocumentDbContext db) : ITrainingDocumentRepository
{
    public Task<TrainingDocument?> FindAsync(Guid schoolId, Guid documentId, CancellationToken ct)
    {
        return db.TrainingDocuments.SingleOrDefaultAsync(x => x.SchoolId == schoolId && x.DocumentId == documentId, ct);
    }

    public Task<TrainingDocument?> FindByKindAsync(
        Guid schoolId,
        Guid enrollmentId,
        DocumentKind kind,
        CancellationToken ct
    )
    {
        return db.TrainingDocuments.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.EnrollmentId == enrollmentId && x.Kind == kind,
            ct
        );
    }

    public async Task<IReadOnlyList<TrainingDocument>> ListByEnrollmentAsync(
        Guid schoolId,
        Guid enrollmentId,
        CancellationToken ct
    )
    {
        return await db
            .TrainingDocuments.Where(x => x.SchoolId == schoolId && x.EnrollmentId == enrollmentId)
            .ToArrayAsync(ct);
    }

    public Task<DocumentVersion?> FindVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct)
    {
        return db.DocumentVersions.SingleOrDefaultAsync(
            x => x.SchoolId == schoolId && x.DocumentVersionId == versionId,
            ct
        );
    }

    public async Task<IReadOnlyList<DocumentVersion>> ListVersionsAsync(
        Guid schoolId,
        Guid documentId,
        CancellationToken ct
    )
    {
        return await db
            .DocumentVersions.Where(x => x.SchoolId == schoolId && x.DocumentId == documentId)
            .ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<DocumentVersion>> ListVersionsBeforeRevisionAsync(
        Guid schoolId,
        Guid documentId,
        long dependencyRevision,
        CancellationToken ct
    )
    {
        return await db
            .DocumentVersions.Where(x =>
                x.SchoolId == schoolId && x.DocumentId == documentId && x.DependencyRevision < dependencyRevision
            )
            .ToArrayAsync(ct);
    }

    public Task<bool> IsReviewedAsync(Guid schoolId, Guid versionId, CancellationToken ct)
    {
        return db.DocumentReviews.AnyAsync(x => x.SchoolId == schoolId && x.DocumentVersionId == versionId, ct);
    }

    public void Add(TrainingDocument document)
    {
        db.TrainingDocuments.Add(document);
    }

    public void AddVersion(DocumentVersion version)
    {
        db.DocumentVersions.Add(version);
    }

    public void AddReview(DocumentReview review)
    {
        db.DocumentReviews.Add(review);
    }
}
