namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Asks School Management what the actor is in a school and, when asked, about one enrollment.</summary>
public interface ISchoolAuthorityClient
{
    Task<DocumentAuthority> GetAuthorityAsync(
        Guid schoolId,
        Guid? enrollmentId,
        DocumentActor actor,
        CancellationToken ct
    );
}
