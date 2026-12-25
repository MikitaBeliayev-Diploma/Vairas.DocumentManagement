namespace Vairas.DocumentManagement.Integrations;

/// <summary>The reply of User Management to the question whether a user is still active.</summary>
internal sealed record UserStatusResponse(Guid UserId, bool Active);
