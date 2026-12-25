namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// What School Management says about the actor in a school, and about an enrollment when one is asked for. It may
/// be relied on only until <see cref="ValidUntil"/>.
/// </summary>
public sealed record DocumentAuthority(
    Guid SchoolId,
    Guid ActorUserId,
    Guid? EnrollmentId,
    Guid? StudentId,
    string SchoolName,
    string Category,
    string EnrollmentStatus,
    long SchoolRevision,
    long EnrollmentRevision,
    bool Administrator,
    bool Self,
    bool AssignedTeacher,
    DateTimeOffset ValidUntil
)
{
    /// <summary>A contract is read by the administrators of the school and by the learner who is a party to it.</summary>
    public bool MayReadContracts => Administrator || Self;

    /// <summary>Who may ask about the documents of the enrollment at all; what each of them sees is decided per document.</summary>
    public bool IsParticipant => Administrator || Self || AssignedTeacher;
}
