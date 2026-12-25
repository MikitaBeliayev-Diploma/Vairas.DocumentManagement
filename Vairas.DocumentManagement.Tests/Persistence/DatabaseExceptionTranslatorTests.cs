namespace Vairas.DocumentManagement.Tests.Persistence;

/// <summary>How a database error becomes an application error.</summary>
[TestFixture, Category("Unit")]
public sealed class DatabaseExceptionTranslatorTests
{
    private static PostgresException Postgres(string sqlState, string? constraint = null)
    {
        return new("synthetic", "ERROR", "ERROR", sqlState, constraintName: constraint);
    }

    private static DbUpdateException Update(string sqlState, string? constraint = null)
    {
        return new("synthetic", Postgres(sqlState, constraint));
    }

    [Test]
    public void Optimistic_concurrency_becomes_a_revision_conflict()
    {
        var translation = DatabaseExceptionTranslator.Translate(new DbUpdateConcurrencyException());
        Assert.That(translation, Is.TypeOf<ConflictException>());
        var translated = (ConflictException)translation!;
        Assert.That(translated.Code, Is.EqualTo("REVISION_CONFLICT"));
    }

    [TestCase(PostgresErrorCodes.UniqueViolation, "dm_one_active_template")]
    public void Demonstrated_constraint_conflicts_keep_the_original(string state, string constraint)
    {
        var original = Update(state, constraint);
        var translation = DatabaseExceptionTranslator.Translate(original);
        Assert.That(translation, Is.TypeOf<ConflictException>());
        var translated = (ConflictException)translation!;
        Assert.That(translated.Code, Is.EqualTo("RELATIONSHIP_CONFLICT"));
        Assert.That(translated.InnerException, Is.SameAs(original));
    }

    [
        TestCase(PostgresErrorCodes.SerializationFailure),
        TestCase(PostgresErrorCodes.DeadlockDetected),
        TestCase(PostgresErrorCodes.LockNotAvailable)
    ]
    public void Transient_transaction_failures_ask_for_a_retry(string state)
    {
        var translation = DatabaseExceptionTranslator.Translate(Postgres(state));
        Assert.That(translation, Is.TypeOf<ServiceUnavailableException>());
        var translated = (ServiceUnavailableException)translation!;
        Assert.That(translated.Code, Is.EqualTo("RETRY_REQUIRED"));
    }

    [
        TestCase(PostgresErrorCodes.UniqueViolation),
        TestCase(PostgresErrorCodes.ExclusionViolation),
        TestCase(PostgresErrorCodes.ForeignKeyViolation),
        TestCase(PostgresErrorCodes.CheckViolation)
    ]
    public void Unrecognised_integrity_violations_are_implementation_defects_not_business_conflicts(string state)
    {
        var translation = DatabaseExceptionTranslator.Translate(Update(state, "synthetic_check"));
        Assert.That(translation, Is.TypeOf<PersistenceFailureException>());
        var failure = (PersistenceFailureException)translation!;
        Assert.That((failure.SqlState, failure.Constraint), Is.EqualTo((state, "synthetic_check")));
    }

    [Test]
    public void Business_exceptions_and_cancellation_pass_through_untranslated()
    {
        Assert.That(DatabaseExceptionTranslator.Translate(new NotFoundException("NOT_FOUND")), Is.Null);
        Assert.That(DatabaseExceptionTranslator.Translate(new OperationCanceledException()), Is.Null);
        Assert.That(DatabaseExceptionTranslator.Translate(new InvalidOperationException()), Is.Null);
    }
}
