namespace Vairas.DocumentManagement.Configuration.Options;

internal static class OriginValidation
{
    /// <summary>An absolute HTTPS URL without credentials.</summary>
    public static bool IsHttpsOrigin(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.UserInfo.Length == 0;
    }
}
