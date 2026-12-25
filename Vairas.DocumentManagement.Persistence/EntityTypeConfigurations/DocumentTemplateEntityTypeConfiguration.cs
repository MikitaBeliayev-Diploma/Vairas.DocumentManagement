namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class DocumentTemplateEntityTypeConfiguration : IEntityTypeConfiguration<DocumentTemplate>
{
    public void Configure(EntityTypeBuilder<DocumentTemplate> builder)
    {
        builder.ToTable(DocumentTemplateMetadata.TableName);
        builder.HasKey(x => x.TemplateId);
        builder.Property(x => x.TemplateId).ValueGeneratedNever();
        builder.Property(x => x.Kind).HasConversion<string>();
    }
}
