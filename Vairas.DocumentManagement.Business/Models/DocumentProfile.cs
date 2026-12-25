namespace Vairas.DocumentManagement.Business.Models;

/// <summary>The name of a user as User Management has it now, with the revision of the profile.</summary>
public sealed record DocumentProfile(Guid UserId, string FirstName, string LastName, long Revision);
