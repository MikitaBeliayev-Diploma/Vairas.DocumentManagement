namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class TrainingContractEntityTypeConfiguration : IEntityTypeConfiguration<TrainingContract>
{
    public void Configure(EntityTypeBuilder<TrainingContract> builder)
    {
        builder.ToTable(TrainingContractMetadata.TableName);
        builder.HasKey(x => x.ContractId);
        builder.Property(x => x.ContractId).ValueGeneratedNever();
        builder.Property(x => x.Status).HasConversion<string>();
    }
}
