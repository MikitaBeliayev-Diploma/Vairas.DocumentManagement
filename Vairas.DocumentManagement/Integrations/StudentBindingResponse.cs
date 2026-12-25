namespace Vairas.DocumentManagement.Integrations;

/// <summary>The reply of User Management that says which user a student profile belongs to.</summary>
internal sealed record StudentBindingResponse(Guid ProfileId, Guid UserId, bool Active);
