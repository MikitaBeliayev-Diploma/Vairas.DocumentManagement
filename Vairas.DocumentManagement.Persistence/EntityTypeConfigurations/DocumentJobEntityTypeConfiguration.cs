namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class DocumentJobEntityTypeConfiguration : IEntityTypeConfiguration<DocumentJob>
{
    public void Configure(EntityTypeBuilder<DocumentJob> builder)
    {
        builder.ToTable(DocumentJobMetadata.TableName);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Kind).HasConversion<string>();
        builder.Property(x => x.Status).HasConversion<string>();
    }
}
