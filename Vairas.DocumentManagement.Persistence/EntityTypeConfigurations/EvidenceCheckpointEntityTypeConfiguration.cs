namespace Vairas.DocumentManagement.Persistence.EntityTypeConfigurations;

public sealed class EvidenceCheckpointEntityTypeConfiguration : IEntityTypeConfiguration<EvidenceCheckpoint>
{
    public void Configure(EntityTypeBuilder<EvidenceCheckpoint> builder)
    {
        builder.ToTable(EvidenceCheckpointMetadata.TableName);
        builder.HasKey(x => new { x.SchoolId, x.EnrollmentId });
    }
}
