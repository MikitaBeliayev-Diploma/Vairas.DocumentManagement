namespace Vairas.DocumentManagement.Configuration.Options;

/// <summary>Production must name HTTPS addresses; local and test hosts may use whatever they run on.</summary>
public sealed class JwtOptionsValidator(IHostEnvironment environment) : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        if (!environment.IsProduction())
        {
            return ValidateOptionsResult.Success;
        }

        return OriginValidation.IsHttpsOrigin(options.Authority) && OriginValidation.IsHttpsOrigin(options.Issuer)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("Configure HTTPS issuer and metadata authority.");
    }
}
