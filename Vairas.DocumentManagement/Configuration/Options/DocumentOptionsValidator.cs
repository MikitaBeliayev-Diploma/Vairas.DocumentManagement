namespace Vairas.DocumentManagement.Configuration.Options;

/// <summary>Download links of a production service must point to an HTTPS address.</summary>
public sealed class DocumentOptionsValidator(IHostEnvironment environment) : IValidateOptions<DocumentOptions>
{
    public ValidateOptionsResult Validate(string? name, DocumentOptions options)
    {
        return !environment.IsProduction() || OriginValidation.IsHttpsOrigin(options.PublicOrigin)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("Configure HTTPS service origins.");
    }
}
