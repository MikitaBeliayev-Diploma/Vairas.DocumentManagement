namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Asks User Management for the names that are printed in documents.</summary>
public interface IUserProfileClient
{
    Task<DocumentProfile> GetStudentProfileAsync(Guid studentId, CancellationToken ct);

    /// <summary>AC-040: the name of the person who prepared the evidence, or null when User Management does not give one.</summary>
    Task<string?> FindUserNameAsync(Guid userId, CancellationToken ct);
}
