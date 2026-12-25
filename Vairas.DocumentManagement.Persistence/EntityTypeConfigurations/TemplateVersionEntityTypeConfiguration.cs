namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class TemplateVersionEntityTypeConfiguration : IEntityTypeConfiguration<TemplateVersion>
{
    public void Configure(EntityTypeBuilder<TemplateVersion> builder)
    {
        builder.ToTable(TemplateVersionMetadata.TableName);
        builder.HasKey(x => x.TemplateVersionId);
        builder.Property(x => x.TemplateVersionId).ValueGeneratedNever();
        builder.Property(x => x.Status).HasConversion<string>();
    }
}
