namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class DownloadGrantEntityTypeConfiguration : IEntityTypeConfiguration<DownloadGrant>
{
    public void Configure(EntityTypeBuilder<DownloadGrant> builder)
    {
        builder.ToTable(DownloadGrantMetadata.TableName);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
    }
}
