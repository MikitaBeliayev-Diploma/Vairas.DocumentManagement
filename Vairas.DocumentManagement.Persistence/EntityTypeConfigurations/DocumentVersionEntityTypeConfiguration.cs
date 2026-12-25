namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class DocumentVersionEntityTypeConfiguration : IEntityTypeConfiguration<DocumentVersion>
{
    public void Configure(EntityTypeBuilder<DocumentVersion> builder)
    {
        builder.ToTable(DocumentVersionMetadata.TableName);
        builder.HasKey(x => x.DocumentVersionId);
        builder.Property(x => x.DocumentVersionId).ValueGeneratedNever();
        builder.Property(x => x.EvidenceStatus).HasConversion<string>();
        builder.Property(x => x.State).HasConversion<string>();
    }
}
