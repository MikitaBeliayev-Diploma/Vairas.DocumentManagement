namespace Vairas.DocumentManagement.Constants;

/// <summary>Names of the authorization policies. A workload policy is named after the token scope it requires.</summary>
public static class AuthorizationPolicies
{
    /// <summary>A signed-in user calling through the gateway.</summary>
    public const string DocumentEntry = "DocumentEntry";

    public const string DocumentsInternal = "documents.internal";

    public static readonly IReadOnlyList<string> WorkloadScopes = [DocumentsInternal];
}
