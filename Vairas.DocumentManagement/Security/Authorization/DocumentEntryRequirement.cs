namespace Vairas.DocumentManagement.Security.Authorization;

public sealed record DocumentEntryRequirement(string? Scope = null) : IAuthorizationRequirement;
