namespace Vairas.DocumentManagement.Configuration.Options;

/// <summary>A disabled broker integration needs no credentials.</summary>
public sealed class DocumentBusOptionsValidator(IHostEnvironment environment) : IValidateOptions<DocumentBusOptions>
{
    public ValidateOptionsResult Validate(string? name, DocumentBusOptions options)
    {
        return environment.IsProduction() && options.Enabled && string.IsNullOrWhiteSpace(options.ConnectionString)
            ? ValidateOptionsResult.Fail("Configure broker credentials.")
            : ValidateOptionsResult.Success;
    }
}
