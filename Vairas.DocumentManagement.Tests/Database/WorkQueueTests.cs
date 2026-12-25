namespace Vairas.DocumentManagement.Tests.Database;

/// <summary>The delivery role of the background workers: it finds work in every school and reads nothing else.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class WorkQueueTests : IntegrationTestBase
{
    [Test]
    public async Task Delivery_role_can_only_enumerate_recovery_identifiers()
    {
        await ActiveTemplateAsync();
        var job = await Read<DocumentJobResponse>(
            Generate("PracticalJournal", new(Env.Dependencies.Evidence.SourceSnapshotVersion)),
            HttpStatusCode.Accepted
        );
        var catalogue = new DeliveryCatalogue(Env.Database.DeliveryConnection);

        Assert.That(await catalogue.JobsAsync(default), Does.Contain((Env.School, job.JobId)));

        await using var db = new NpgsqlConnection(Env.Database.DeliveryConnection);
        await db.OpenAsync();
        Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using var query = new NpgsqlCommand("SELECT * FROM document_version", db);
            await query.ExecuteNonQueryAsync();
        });
    }
}
