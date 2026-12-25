namespace Vairas.DocumentManagement.Persistence;

public sealed class UnitOfWork(DocumentDbContext db) : IUnitOfWork
{
    /// <summary>
    /// The statements below have no equivalent in EF Core, so they are raw SQL. They must run inside the
    /// transaction: each of them lasts until the transaction ends.
    /// <list type="bullet">
    /// <item><c>set_config</c> names the school; row-level security then shows only its rows.</item>
    /// <item><c>lock_timeout</c> makes a command fail quickly instead of waiting long for a lock.</item>
    /// <item><c>SET CONSTRAINTS ALL DEFERRED</c> lets rows that refer to each other be written in any order;
    /// the references are checked when the transaction commits.</item>
    /// <item><c>pg_advisory_xact_lock</c> makes the writers of one school wait for each other, so two commands
    /// never create the first document of an enrollment, or move its evidence checkpoint, at the same time.
    /// Nothing is asked from other services while this lock is held.</item>
    /// </list>
    /// </summary>
    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(Guid schoolId, bool write, CancellationToken ct)
    {
        // A reader works on one unchanging picture of the data; a writer always sees what was last committed.
        var transaction = await db.Database.BeginTransactionAsync(
            write ? IsolationLevel.ReadCommitted : IsolationLevel.RepeatableRead,
            ct
        );
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('vairas.school_id',{schoolId.ToString("D")},true)",
                ct
            );
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='3s'; SET CONSTRAINTS ALL DEFERRED", ct);
            if (write)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock({BinaryPrimitives.ReadInt64LittleEndian(schoolId.ToByteArray())})",
                    ct
                );
            }

            db.ChangeTracker.QueryTrackingBehavior = write
                ? QueryTrackingBehavior.TrackAll
                : QueryTrackingBehavior.NoTracking;
            return new UnitOfWorkTransaction(db, transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task SaveChangesAsync(CancellationToken ct)
    {
        return db.SaveChangesAsync(ct);
    }
}
