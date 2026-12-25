namespace Vairas.DocumentManagement.Business.Tests.Services;

/// <summary>Who may act in a school: the session must still be trusted and School Management must confirm the user.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentAuthorizationServiceTests : BusinessTestBase
{
    [Test]
    public async Task An_admitted_actor_gets_the_authority_that_school_management_confirmed()
    {
        var authority = await Authorization.AuthorizeAsync(
            School,
            Enrollment,
            Actor,
            administratorRequired: true,
            default
        );

        Assert.Multiple(() =>
        {
            Assert.That(authority.SchoolId, Is.EqualTo(School));
            Assert.That(authority.ActorUserId, Is.EqualTo(Admin));
            Assert.That(authority.EnrollmentId, Is.EqualTo(Enrollment));
            Assert.That(authority.StudentId, Is.EqualTo(Student));
            Assert.That(authority.Administrator, Is.True);
        });
    }

    [Test]
    public void An_actor_whose_admission_has_run_out_is_not_served()
    {
        var expired = Actor with { ValidUntil = Clock.GetUtcNow() };

        AssertThrows<ServiceUnavailableException>(
            () => Authorization.AuthorizeAsync(School, null, expired, administratorRequired: false, default),
            ErrorMessages.AdmissionExpired
        );
        Schools.VerifyNoOtherCalls();
    }

    [Test]
    public void An_empty_user_or_school_is_a_bad_request()
    {
        Assert.ThrowsAsync<BadRequestException>(() =>
            Authorization.AuthorizeAsync(School, null, Actor with { UserId = Guid.Empty }, false, default)
        );
        Assert.ThrowsAsync<BadRequestException>(() =>
            Authorization.AuthorizeAsync(Guid.Empty, null, Actor, false, default)
        );
    }

    [TestCase("school")]
    [TestCase("user")]
    [TestCase("enrollment")]
    [TestCase("expired")]
    public void An_authority_that_answers_another_question_or_has_run_out_is_not_used(string difference)
    {
        GivenAuthority(reply =>
            difference switch
            {
                "school" => reply with { SchoolId = Guid.NewGuid() },
                "user" => reply with { ActorUserId = Guid.NewGuid() },
                "enrollment" => reply with { EnrollmentId = Guid.NewGuid() },
                _ => reply with { ValidUntil = Clock.GetUtcNow() },
            }
        );

        AssertThrows<ServiceUnavailableException>(
            () => Authorization.AuthorizeAsync(School, Enrollment, Actor, administratorRequired: false, default),
            ErrorMessages.SchoolEvidenceNotValid
        );
    }

    [Test]
    public async Task Only_an_administrator_passes_where_one_is_required()
    {
        GivenTeacherReader();

        Assert.ThrowsAsync<ForbiddenException>(() =>
            Authorization.AuthorizeAsync(School, Enrollment, Actor, administratorRequired: true, default)
        );
        var authority = await Authorization.AuthorizeAsync(School, Enrollment, Actor, false, default);

        Assert.That(authority.Administrator, Is.False);
        Assert.That(authority.AssignedTeacher, Is.True);
    }

    [Test]
    public void An_admission_that_runs_out_while_the_school_answers_is_refused()
    {
        var actor = Actor;
        GivenAuthority(reply =>
        {
            Clock.Advance(TimeSpan.FromMinutes(2));
            return reply with { ValidUntil = Clock.GetUtcNow().AddMinutes(1) };
        });

        AssertThrows<ServiceUnavailableException>(
            () => Authorization.AuthorizeAsync(School, null, actor, administratorRequired: false, default),
            ErrorMessages.AdmissionExpired
        );
    }

    [Test]
    public async Task A_stored_session_is_readmitted_under_the_correlation_id_of_the_work()
    {
        var actor = await Authorization.ReadmitAsync(Identity, Session, Admin, "job-17", default);

        var asked = AdmissionRequests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(asked.IdentityId, Is.EqualTo(Identity));
            Assert.That(asked.SessionId, Is.EqualTo(Session));
            Assert.That(asked.UserId, Is.EqualTo(Admin));
            Assert.That(asked.CorrelationId, Is.EqualTo("job-17"));
            Assert.That(asked.StudentId, Is.Null);
            Assert.That(asked.TeacherId, Is.Null);
            Assert.That(actor.ValidUntil, Is.EqualTo(Start.AddMinutes(1)));
        });
    }

    [Test]
    public async Task An_actor_is_readmitted_as_it_is()
    {
        var actor = Actor;

        await Authorization.ReadmitAsync(actor, default);

        Assert.That(AdmissionRequests.Single(), Is.EqualTo(actor));
    }

    [Test]
    public async Task An_authority_is_trusted_until_the_moment_it_names()
    {
        var authority = await Authorization.AuthorizeAsync(School, null, Actor, administratorRequired: true, default);
        Assert.DoesNotThrow(() => Authorization.RequireUnexpired(authority));

        Clock.Advance(TimeSpan.FromMinutes(1));

        var exception = Assert.Throws<ServiceUnavailableException>(() => Authorization.RequireUnexpired(authority));
        Assert.That(exception!.Message, Is.EqualTo(ErrorMessages.AuthorityExpired));
    }
}
