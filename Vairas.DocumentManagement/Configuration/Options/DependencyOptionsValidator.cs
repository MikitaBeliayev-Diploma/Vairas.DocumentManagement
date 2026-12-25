namespace Vairas.DocumentManagement.Configuration.Options;

/// <summary>Production must name HTTPS addresses and a client secret; local and test hosts need neither.</summary>
public sealed class DependencyOptionsValidator(IHostEnvironment environment) : IValidateOptions<DependencyOptions>
{
    public ValidateOptionsResult Validate(string? name, DependencyOptions options)
    {
        if (!environment.IsProduction())
        {
            return ValidateOptionsResult.Success;
        }

        if (string.IsNullOrWhiteSpace(options.ClientSecret))
        {
            return ValidateOptionsResult.Fail("Configure workload credentials.");
        }

        if (
            !new[]
            {
                options.AuthBaseUrl,
                options.UserManagementBaseUrl,
                options.SchoolBaseUrl,
                options.LearningBaseUrl,
            }.All(OriginValidation.IsHttpsOrigin)
        )
        {
            return ValidateOptionsResult.Fail("Configure HTTPS service origins.");
        }

        return ValidateOptionsResult.Success;
    }
}
