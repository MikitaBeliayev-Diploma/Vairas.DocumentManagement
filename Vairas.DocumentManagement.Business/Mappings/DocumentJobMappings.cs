namespace Vairas.DocumentManagement.Business.Mappings;

public static class DocumentJobMappings
{
    /// <summary>The version is the one the job generated, when it has generated one.</summary>
    public static DocumentJobDto ToDto(this DocumentJob job, DocumentVersion? version)
    {
        return new(
            job.Id,
            job.Status,
            job.DocumentId,
            version?.State == DocumentVersionState.PublishedReady,
            StoredJson.Deserialize<string[]>(job.MissingItemsJson),
            job.SourceSnapshotVersion,
            version?.State,
            job.ErrorCode
        );
    }
}
