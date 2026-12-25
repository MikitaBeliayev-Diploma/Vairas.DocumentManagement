namespace Vairas.DocumentManagement.Business.Services;

public sealed class DocumentAuthorizationService(
    ISchoolAuthorityClient schools,
    IActorAdmissionClient admissions,
    TimeProvider clock
) : IDocumentAuthorizationService
{
    public async Task<DocumentAuthority> AuthorizeAsync(
        Guid schoolId,
        Guid? enrollmentId,
        DocumentActor actor,
        bool administratorRequired,
        CancellationToken ct
    )
    {
        RequireAdmission(actor);
        DocumentCommandValidator.RequireId(schoolId);
        var authority = await schools.GetAuthorityAsync(schoolId, enrollmentId, actor, ct);
        if (
            authority.SchoolId != schoolId
            || authority.ActorUserId != actor.UserId
            || authority.EnrollmentId != enrollmentId
            || authority.ValidUntil <= clock.GetUtcNow()
        )
        {
            throw new ServiceUnavailableException(ErrorMessages.SchoolEvidenceNotValid);
        }

        if (administratorRequired && !authority.Administrator)
        {
            throw new ForbiddenException();
        }

        // The question to School Management took time: the session has to be still trusted when the answer is used.
        RequireAdmission(actor);
        return authority;
    }

    public Task<DocumentActor> ReadmitAsync(DocumentActor actor, CancellationToken ct)
    {
        return admissions.ReadmitAsync(actor, ct);
    }

    public Task<DocumentActor> ReadmitAsync(
        Guid identityId,
        Guid sessionId,
        Guid userId,
        string correlationId,
        CancellationToken ct
    )
    {
        return admissions.ReadmitAsync(
            new(identityId, sessionId, userId, null, null, clock.GetUtcNow(), correlationId),
            ct
        );
    }

    public void RequireAdmission(DocumentActor actor)
    {
        DocumentCommandValidator.RequireId(actor.UserId);
        if (actor.ValidUntil <= clock.GetUtcNow())
        {
            throw new ServiceUnavailableException(ErrorMessages.AdmissionExpired);
        }
    }

    public void RequireUnexpired(DocumentAuthority authority)
    {
        if (authority.ValidUntil <= clock.GetUtcNow())
        {
            throw new ServiceUnavailableException(ErrorMessages.AuthorityExpired);
        }
    }
}
