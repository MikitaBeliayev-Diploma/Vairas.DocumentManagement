namespace Vairas.DocumentManagement.Integrations;

public sealed class LearningEvidenceClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> options
) : DependencyClient(http, tokens), ILearningEvidenceClient
{
    /// <summary>"evidence-" and a snapshot ID in the 36-character form, followed by "-" and at least one digit.</summary>
    private const int ShortestSourceSnapshotVersion = 47;

    private const int SnapshotIdLength = 36;

    private string BaseUrl
    {
        get
        {
            return string.IsNullOrEmpty(options.Value.LearningBaseUrl)
                ? IntegrationConstants.DefaultLearningBaseUrl
                : options.Value.LearningBaseUrl;
        }
    }

    public Task<EvidencePayload> GetEvidenceAsync(
        Guid schoolId,
        Guid enrollmentId,
        string sourceSnapshotVersion,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        // An opaque source version identifies one exact snapshot; never silently substitute the latest snapshot.
        var prefix = IntegrationConstants.SourceSnapshotVersionPrefix;
        if (
            sourceSnapshotVersion.Length < ShortestSourceSnapshotVersion
            || !sourceSnapshotVersion.StartsWith(prefix, StringComparison.Ordinal)
            || !Guid.TryParse(sourceSnapshotVersion.AsSpan(prefix.Length, SnapshotIdLength), out var snapshotId)
        )
        {
            throw new BadRequestException(ErrorMessages.SourceSnapshotVersionNotValid);
        }

        return GetAsync<EvidencePayload>(
            BaseUrl,
            Route(IntegrationConstants.EvidencePathFormat, snapshotId, schoolId, enrollmentId, actor.UserId),
            ct
        );
    }

    public Task<OwnerDecision> DecideAsync(Guid operationId, OwnerDecisionRequest request, CancellationToken ct)
    {
        return PostAsync<OwnerDecision>(
            BaseUrl,
            Route(IntegrationConstants.DecisionPathFormat, operationId),
            request,
            ct
        );
    }

    public async Task<OwnerDecision?> FindDecisionAsync(
        Guid schoolId,
        Guid operationId,
        Guid actorUserId,
        CancellationToken ct
    )
    {
        try
        {
            return await GetAsync<OwnerDecision>(
                BaseUrl,
                Route(IntegrationConstants.DecisionLookupPathFormat, operationId, schoolId, actorUserId),
                ct
            );
        }
        catch (NotFoundException)
        {
            return null;
        }
    }

    public async Task<long> GetRevisionAsync(Guid schoolId, Guid enrollmentId, CancellationToken ct)
    {
        var revision = await GetAsync<EnrollmentRevisionResponse>(
            BaseUrl,
            Route(IntegrationConstants.EnrollmentRevisionPathFormat, enrollmentId, schoolId),
            ct
        );
        return revision.DependencyRevision;
    }
}
