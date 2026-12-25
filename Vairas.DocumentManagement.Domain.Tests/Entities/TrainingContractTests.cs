namespace Vairas.DocumentManagement.Domain.Tests.Entities;

/// <summary>A contract: a signed copy and a cancellation change its status and raise its revision.</summary>
[TestFixture, Category("Unit")]
public sealed class TrainingContractTests
{
    [Test]
    public void A_new_contract_is_generated_at_its_first_revision()
    {
        var contract = NewContract();

        Assert.That(contract.Status, Is.EqualTo(ContractStatus.Generated));
        Assert.That(contract.Revision, Is.EqualTo(1));
        Assert.That(contract.IsCancelled, Is.False);
    }

    [Test]
    public void A_signed_copy_makes_the_contract_signed()
    {
        var contract = NewContract();

        contract.RecordSignedCopy();

        Assert.That(contract.Status, Is.EqualTo(ContractStatus.Signed));
        Assert.That(contract.Revision, Is.EqualTo(2));
    }

    [Test]
    public void Cancelling_is_recorded_with_a_new_revision()
    {
        var contract = NewContract();
        contract.RecordSignedCopy();

        contract.Cancel();

        Assert.That(contract.Status, Is.EqualTo(ContractStatus.Cancelled));
        Assert.That(contract.IsCancelled, Is.True);
        Assert.That(contract.Revision, Is.EqualTo(3));
    }

    [Test]
    public void A_superseded_copy_is_no_longer_current()
    {
        var copy = new ContractSignedCopy
        {
            SignedCopyId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            ContractId = Guid.NewGuid(),
            FileId = Guid.NewGuid(),
            RecordedBy = Guid.NewGuid(),
            IsCurrent = true,
        };

        copy.Supersede();

        Assert.That(copy.IsCurrent, Is.False);
    }

    private static TrainingContract NewContract()
    {
        return new()
        {
            ContractId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            EnrollmentId = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            TemplateVersionId = Guid.NewGuid(),
            GeneratedFileId = Guid.NewGuid(),
            BasisFileId = Guid.NewGuid(),
            GeneratedBy = Guid.NewGuid(),
        };
    }
}
