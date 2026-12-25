namespace Vairas.DocumentManagement.Tests.Domain;

/// <summary>The rules of document versions: their life cycle, current use and who may read them.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentRulesTests
{
    [TestCase(DocumentVersionState.Prepared, DocumentVersionState.Indeterminate, true)]
    [TestCase(DocumentVersionState.Indeterminate, DocumentVersionState.PublishedReady, true)]
    [TestCase(DocumentVersionState.Prepared, DocumentVersionState.PublishedReview, true)]
    [TestCase(DocumentVersionState.PublishedReady, DocumentVersionState.PublishedReady, true)]
    [TestCase(DocumentVersionState.PublishedReview, DocumentVersionState.Stale, true)]
    [TestCase(DocumentVersionState.Stale, DocumentVersionState.Withdrawn, true)]
    [TestCase(DocumentVersionState.Stale, DocumentVersionState.PublishedReady, false)]
    [TestCase(DocumentVersionState.Withdrawn, DocumentVersionState.Prepared, false)]
    [TestCase(DocumentVersionState.Prepared, DocumentVersionState.Prepared, false)]
    public void Lifecycle_is_terminal_for_stale_and_withdrawn(
        DocumentVersionState from,
        DocumentVersionState to,
        bool expected
    )
    {
        Assert.That(DocumentRules.CanTransition(from, to), Is.EqualTo(expected));
    }

    [Test]
    public void Readiness_is_never_inferred_from_a_pointer_or_completed_job()
    {
        Assert.That(DocumentRules.CurrentUse(DocumentVersionState.PublishedReady, true, 4, 4, true), Is.True);
        Assert.That(DocumentRules.CurrentUse(DocumentVersionState.PublishedReady, true, 4, 5, true), Is.False);
        Assert.That(DocumentRules.CurrentUse(DocumentVersionState.PublishedReady, true, 4, 4, false), Is.False);
        Assert.That(DocumentRules.CurrentUse(DocumentVersionState.PublishedReview, true, 4, 4, true), Is.False);
        Assert.That(DocumentRules.CanRead(false, false, true, DocumentKind.TrainingContract, true), Is.False);
        Assert.That(DocumentRules.CanRead(false, true, false, DocumentKind.TrainingContract, true), Is.True);
        Assert.That(DocumentRules.CanRead(false, true, false, DocumentKind.PracticalJournal, false), Is.False);
        Assert.That(DocumentRules.CanRead(false, true, false, DocumentKind.PracticalJournal, true), Is.False);
        Assert.That(DocumentRules.CanRead(false, true, false, DocumentKind.CompletionReport, true), Is.False);
        Assert.That(DocumentRules.CanRead(false, false, true, DocumentKind.PracticalJournal, true), Is.False);
        Assert.That(DocumentRules.CanRead(true, false, false, DocumentKind.PracticalJournal, false), Is.True);
        Assert.That(DocumentRules.Pointer(null), Is.EqualTo("Unselected"));
        Assert.That(DocumentRules.Digest("payload").Length, Is.EqualTo(64));
    }
}
