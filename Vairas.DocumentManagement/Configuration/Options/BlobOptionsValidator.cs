namespace Vairas.DocumentManagement.Configuration.Options;

/// <summary>A production service must not keep files in the local storage emulator or reach storage without TLS.</summary>
public sealed class BlobOptionsValidator(IHostEnvironment environment) : IValidateOptions<BlobOptions>
{
    private const string DevelopmentStorageMarker = "UseDevelopmentStorage";
    private const string InsecureSchemePrefix = "http:";

    public ValidateOptionsResult Validate(string? name, BlobOptions options)
    {
        var usesDevelopmentStorage =
            options.ConnectionString?.Contains(DevelopmentStorageMarker, StringComparison.OrdinalIgnoreCase) == true
            || options.ServiceUri?.StartsWith(InsecureSchemePrefix, StringComparison.OrdinalIgnoreCase) == true;
        return environment.IsProduction() && usesDevelopmentStorage
            ? ValidateOptionsResult.Fail("Development Blob settings are not allowed in production.")
            : ValidateOptionsResult.Success;
    }
}
