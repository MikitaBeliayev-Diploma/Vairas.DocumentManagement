namespace Vairas.DocumentManagement.Business.Tests.Models;

/// <summary>What the roles of a user in an enrollment allow, and when a decision of Learning Tracking counts.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentAuthorityTests
{
    [TestCase(true, false, false, true, true)]
    [TestCase(false, true, false, true, true)]
    [TestCase(false, false, true, false, true)]
    [TestCase(false, false, false, false, false)]
    public void An_administrator_and_the_student_read_contracts_and_a_teacher_only_takes_part(
        bool administrator,
        bool self,
        bool assignedTeacher,
        bool mayReadContracts,
        bool isParticipant
    )
    {
        var authority = new DocumentAuthority(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "School",
            "B",
            "Active",
            1,
            1,
            administrator,
            self,
            assignedTeacher,
            DateTimeOffset.UnixEpoch
        );

        Assert.That(authority.MayReadContracts, Is.EqualTo(mayReadContracts));
        Assert.That(authority.IsParticipant, Is.EqualTo(isParticipant));
    }

    [TestCase("Accepted", 5, true)]
    [TestCase("Accepted", 4, false)]
    [TestCase("Rejected", 5, false)]
    [TestCase("accepted", 5, false)]
    public void A_decision_accepts_a_version_only_as_an_acceptance_of_its_revision(
        string status,
        long evaluatedRevision,
        bool accepts
    )
    {
        var version = new DocumentVersion
        {
            DocumentVersionId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            DocumentId = Guid.NewGuid(),
            EnrollmentId = Guid.NewGuid(),
            TemplateVersionId = Guid.NewGuid(),
            EvidenceSnapshotId = Guid.NewGuid(),
            RenderedFileId = Guid.NewGuid(),
            BasisFileId = Guid.NewGuid(),
            GeneratedBy = Guid.NewGuid(),
            DependencyRevision = 5,
        };
        var decision = new OwnerDecision(Guid.NewGuid(), status, evaluatedRevision, DateTimeOffset.UnixEpoch, "");

        Assert.That(decision.Accepts(version), Is.EqualTo(accepts));
    }
}
