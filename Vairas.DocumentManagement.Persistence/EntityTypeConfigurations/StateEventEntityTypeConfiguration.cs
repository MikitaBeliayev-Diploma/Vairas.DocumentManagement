namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class StateEventEntityTypeConfiguration : IEntityTypeConfiguration<StateEvent>
{
    public void Configure(EntityTypeBuilder<StateEvent> builder)
    {
        builder.ToTable(StateEventMetadata.TableName);
        builder.HasKey(x => x.EventId);
        builder.Property(x => x.EventId).ValueGeneratedNever();
    }
}
