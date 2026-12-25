namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class ContractSignedCopyEntityTypeConfiguration : IEntityTypeConfiguration<ContractSignedCopy>
{
    public void Configure(EntityTypeBuilder<ContractSignedCopy> builder)
    {
        builder.ToTable(ContractSignedCopyMetadata.TableName);
        builder.HasKey(x => x.SignedCopyId);
        builder.Property(x => x.SignedCopyId).ValueGeneratedNever();
    }
}
