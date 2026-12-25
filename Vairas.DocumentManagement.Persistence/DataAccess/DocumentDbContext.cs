namespace Vairas.DocumentManagement.Persistence.DataAccess;

public sealed class DocumentDbContext(DbContextOptions<DocumentDbContext> options) : DbContext(options)
{
    public DbSet<DocumentTemplate> DocumentTemplates => Set<DocumentTemplate>();
    public DbSet<TemplateVersion> TemplateVersions => Set<TemplateVersion>();
    public DbSet<FileObject> FileObjects => Set<FileObject>();
    public DbSet<TrainingContract> TrainingContracts => Set<TrainingContract>();
    public DbSet<ContractSignedCopy> ContractSignedCopies => Set<ContractSignedCopy>();
    public DbSet<TrainingDocument> TrainingDocuments => Set<TrainingDocument>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<DocumentReview> DocumentReviews => Set<DocumentReview>();
    public DbSet<RenderedArtifact> RenderedArtifacts => Set<RenderedArtifact>();
    public DbSet<DocumentJob> DocumentJobs => Set<DocumentJob>();
    public DbSet<PublicationDecision> PublicationDecisions => Set<PublicationDecision>();
    public DbSet<DownloadGrant> DownloadGrants => Set<DownloadGrant>();
    public DbSet<EvidenceCheckpoint> EvidenceCheckpoints => Set<EvidenceCheckpoint>();
    public DbSet<OperationReceipt> OperationReceipts => Set<OperationReceipt>();
    public DbSet<OperationOutcome> OperationOutcomes => Set<OperationOutcome>();
    public DbSet<StateEvent> StateEvents => Set<StateEvent>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DocumentDbContext).Assembly);

        // Columns are the snake_case form of the property names; tables are named in the entity configurations.
        // The tables themselves, their constraints and their relations are created by the SQL scripts of the
        // first migration, so the model describes the columns only.
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            property.SetColumnName(NpgsqlSnakeCaseNameTranslator.ConvertToSnakeCase(property.Name));
        }
    }
}
