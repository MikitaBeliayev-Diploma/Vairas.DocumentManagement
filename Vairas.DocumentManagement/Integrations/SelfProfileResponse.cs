namespace Vairas.DocumentManagement.Integrations;

/// <summary>The part of the user's own profile the service needs: who the user is and which roles the user holds.</summary>
public sealed record SelfProfileResponse(Guid UserId, string Status, Guid? StudentId, Guid? TeacherId);
