namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class DocumentReviewEntityTypeConfiguration : IEntityTypeConfiguration<DocumentReview>
{
    public void Configure(EntityTypeBuilder<DocumentReview> builder)
    {
        builder.ToTable(DocumentReviewMetadata.TableName);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
    }
}
