namespace Vairas.DocumentManagement.Tests.Domain;

/// <summary>The rules of document versions: their life cycle, current use and who may read them.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentRulesTests
{
    [TestCase("Prepared", "Indeterminate", true)]
    [TestCase("Indeterminate", "PublishedReady", true)]
    [TestCase("Prepared", "PublishedReview", true)]
    [TestCase("PublishedReady", "PublishedReady", true)]
    [TestCase("PublishedReview", "Stale", true)]
    [TestCase("Stale", "Withdrawn", true)]
    [TestCase("Stale", "PublishedReady", false)]
    [TestCase("Withdrawn", "Prepared", false)]
    [TestCase("Prepared", "Prepared", false)]
    public void Lifecycle_is_terminal_for_stale_and_withdrawn(string from, string to, bool expected)
    {
        Assert.That(DocumentRules.CanTransition(from, to), Is.EqualTo(expected));
    }

    [Test]
    public void Readiness_is_never_inferred_from_a_pointer_or_completed_job()
    {
        Assert.That(DocumentRules.CurrentUse("PublishedReady", true, 4, 4, true), Is.True);
        Assert.That(DocumentRules.CurrentUse("PublishedReady", true, 4, 5, true), Is.False);
        Assert.That(DocumentRules.CurrentUse("PublishedReady", true, 4, 4, false), Is.False);
        Assert.That(DocumentRules.CurrentUse("PublishedReview", true, 4, 4, true), Is.False);
        Assert.That(DocumentRules.CanRead(false, false, true, "TrainingContract", true), Is.False);
        Assert.That(DocumentRules.CanRead(false, true, false, "TrainingContract", true), Is.True);
        Assert.That(DocumentRules.CanRead(false, true, false, "PracticalJournal", false), Is.False);
        Assert.That(DocumentRules.CanRead(false, true, false, "PracticalJournal", true), Is.False);
        Assert.That(DocumentRules.CanRead(false, true, false, "CompletionReport", true), Is.False);
        Assert.That(DocumentRules.CanRead(false, false, true, "PracticalJournal", true), Is.False);
        Assert.That(DocumentRules.CanRead(true, false, false, "PracticalJournal", false), Is.True);
        Assert.That(DocumentRules.Pointer(null), Is.EqualTo("Unselected"));
        Assert.That(DocumentRules.Digest("payload").Length, Is.EqualTo(64));
    }
}
