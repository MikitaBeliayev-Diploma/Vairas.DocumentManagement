namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class RenderedArtifactEntityTypeConfiguration : IEntityTypeConfiguration<RenderedArtifact>
{
    public void Configure(EntityTypeBuilder<RenderedArtifact> builder)
    {
        builder.ToTable(RenderedArtifactMetadata.TableName);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
    }
}
