namespace Vairas.DocumentManagement.Integrations;

public sealed class UserProfileClient(
    HttpClient http,
    IWorkloadTokenProvider tokens,
    IOptions<DependencyOptions> options
) : DependencyClient(http, tokens), IUserProfileClient
{
    public async Task<DocumentProfile> GetStudentProfileAsync(Guid studentId, CancellationToken ct)
    {
        var binding = await GetAsync<StudentBindingResponse>(
            options.Value.UserManagementBaseUrl,
            Route(IntegrationConstants.StudentBindingPathFormat, studentId),
            ct
        );
        if (binding.ProfileId != studentId || binding.UserId == Guid.Empty || !binding.Active)
        {
            throw new ServiceUnavailableException(ErrorMessages.StudentBindingNotValid);
        }

        var profile = await GetDocumentProfileAsync(binding.UserId, ct);
        if (
            profile.UserId != binding.UserId
            || profile.Revision < 1
            || string.IsNullOrWhiteSpace(profile.FirstName)
            || string.IsNullOrWhiteSpace(profile.LastName)
        )
        {
            throw new ServiceUnavailableException(ErrorMessages.ProfileEvidenceNotValid);
        }

        return profile;
    }

    public async Task<string?> FindUserNameAsync(Guid userId, CancellationToken ct)
    {
        var profile = await GetDocumentProfileAsync(userId, ct);
        if (
            profile.UserId != userId
            || string.IsNullOrWhiteSpace(profile.FirstName)
            || string.IsNullOrWhiteSpace(profile.LastName)
        )
        {
            return null;
        }

        return $"{profile.FirstName} {profile.LastName}";
    }

    private Task<DocumentProfile> GetDocumentProfileAsync(Guid userId, CancellationToken ct)
    {
        return GetAsync<DocumentProfile>(
            options.Value.UserManagementBaseUrl,
            Route(IntegrationConstants.DocumentProfilePathFormat, userId),
            ct
        );
    }
}
