namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>One database transaction across the repositories, always inside one school.</summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Opens a transaction that sees only the rows of the school. A writing transaction also waits for the other
    /// writers of the same school, so two commands of one school never run at the same time. A reading transaction
    /// sees one unchanging picture of the data, and what it reads is not tracked.
    /// </summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(Guid schoolId, bool write, CancellationToken ct);

    /// <summary>
    /// Sends the changes made so far to the database without ending the transaction. The database checks every
    /// change against the history written so far, so the order of the saves is part of the logic.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct);
}
