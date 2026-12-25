namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class PublicationDecisionEntityTypeConfiguration : IEntityTypeConfiguration<PublicationDecision>
{
    public void Configure(EntityTypeBuilder<PublicationDecision> builder)
    {
        builder.ToTable(PublicationDecisionMetadata.TableName);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Status).HasConversion<string>();
    }
}
