namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class OperationReceiptEntityTypeConfiguration : IEntityTypeConfiguration<OperationReceipt>
{
    public void Configure(EntityTypeBuilder<OperationReceipt> builder)
    {
        builder.ToTable(OperationReceiptMetadata.TableName);
        builder.HasKey(x => x.CommandId);
        builder.Property(x => x.CommandId).ValueGeneratedNever();
        builder.Property(x => x.Status).HasConversion<string>();
    }
}
