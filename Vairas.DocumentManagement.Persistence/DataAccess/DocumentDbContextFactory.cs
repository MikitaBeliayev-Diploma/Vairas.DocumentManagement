namespace Vairas.DocumentManagement.Persistence.DataAccess;

/// <summary>Used by the EF Core tools only: they need a context without starting the service.</summary>
public sealed class DocumentDbContextFactory : IDesignTimeDbContextFactory<DocumentDbContext>
{
    public DocumentDbContext CreateDbContext(string[] args)
    {
        return new(
            new DbContextOptionsBuilder<DocumentDbContext>()
                .UseNpgsql(
                    Environment.GetEnvironmentVariable("VAIRAS_MIGRATION_CONNECTION")
                        ?? "Host=localhost;Database=vairas_documents_design;Username=design_only"
                )
                .Options
        );
    }
}
