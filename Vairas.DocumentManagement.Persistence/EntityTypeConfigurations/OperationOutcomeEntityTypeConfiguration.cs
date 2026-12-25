namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class OperationOutcomeEntityTypeConfiguration : IEntityTypeConfiguration<OperationOutcome>
{
    public void Configure(EntityTypeBuilder<OperationOutcome> builder)
    {
        builder.ToTable(OperationOutcomeMetadata.TableName);
        builder.HasKey(x => new { x.SchoolId, x.Id });
    }
}
