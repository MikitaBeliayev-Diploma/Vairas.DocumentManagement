namespace Vairas.DocumentManagement.Integrations;

public sealed class SchoolAuthorityClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> options
) : DependencyClient(http, tokens), ISchoolAuthorityClient
{
    public Task<DocumentAuthority> GetAuthorityAsync(
        Guid schoolId,
        Guid? enrollmentId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        return PostAsync<DocumentAuthority>(
            options.Value.SchoolBaseUrl,
            IntegrationConstants.DocumentAuthorityPath,
            new
            {
                schoolId,
                enrollmentId,
                actorUserId = actor.UserId,
                teacherId = actor.TeacherId,
            },
            ct
        );
    }
}
