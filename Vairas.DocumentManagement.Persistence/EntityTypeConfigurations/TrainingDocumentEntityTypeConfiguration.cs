namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class TrainingDocumentEntityTypeConfiguration : IEntityTypeConfiguration<TrainingDocument>
{
    public void Configure(EntityTypeBuilder<TrainingDocument> builder)
    {
        builder.ToTable(TrainingDocumentMetadata.TableName);
        builder.HasKey(x => x.DocumentId);
        builder.Property(x => x.DocumentId).ValueGeneratedNever();
        builder.Property(x => x.Kind).HasConversion<string>();
    }
}
