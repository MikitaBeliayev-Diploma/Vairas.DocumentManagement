namespace Vairas.DocumentManagement.Domain.Tests.Entities;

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

    [Test]
    public void A_digest_is_the_lower_case_sha256_of_the_utf8_text()
    {
        Assert.That(
            DocumentRules.Digest("payload"),
            Is.EqualTo("239f59ed55e737c77147cf55ad0c1b030b6d7ee748a7426952f9b852d5a935e5")
        );
        Assert.That(DocumentRules.Digest("payload"u8), Is.EqualTo(DocumentRules.Digest("payload")));
    }

    [Test]
    public void A_pointer_names_the_selected_version_and_a_source_version_names_the_snapshot_and_revision()
    {
        var id = Guid.Parse("7b4f3c0e-2a55-4f0c-9b61-0d3a5f1e2c44");

        Assert.That(DocumentRules.Pointer(id), Is.EqualTo("7b4f3c0e-2a55-4f0c-9b61-0d3a5f1e2c44"));
        Assert.That(
            DocumentRules.SourceVersion(id, 12),
            Is.EqualTo("evidence-7b4f3c0e-2a55-4f0c-9b61-0d3a5f1e2c44-12")
        );
    }

    [TestCase(DocumentVersionState.PublishedReady, true)]
    [TestCase(DocumentVersionState.PublishedReview, true)]
    [TestCase(DocumentVersionState.Prepared, false)]
    [TestCase(DocumentVersionState.Indeterminate, false)]
    [TestCase(DocumentVersionState.Stale, false)]
    [TestCase(DocumentVersionState.Withdrawn, false)]
    public void Only_the_two_published_states_count_as_published(DocumentVersionState state, bool expected)
    {
        Assert.That(DocumentRules.Published(state), Is.EqualTo(expected));
    }
}
