namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class FileObjectEntityTypeConfiguration : IEntityTypeConfiguration<FileObject>
{
    public void Configure(EntityTypeBuilder<FileObject> builder)
    {
        builder.ToTable(FileObjectMetadata.TableName);
        builder.HasKey(x => x.FileId);
        builder.Property(x => x.FileId).ValueGeneratedNever();
        builder.Property(x => x.Purpose).HasConversion<string>();
        builder.Property(x => x.ScanStatus).HasConversion<string>();
    }
}
