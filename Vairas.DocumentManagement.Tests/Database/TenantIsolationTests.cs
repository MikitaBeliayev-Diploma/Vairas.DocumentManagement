namespace Vairas.DocumentManagement.Tests.Database;

/// <summary>What the database itself refuses, whatever the service code does: rows of another school and unaudited changes.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class TenantIsolationTests : IntegrationTestBase
{
    [Test]
    public async Task Runtime_cannot_read_foreign_tenant_even_with_omitted_predicate()
    {
        var template = await ActiveTemplateAsync();
        await using var db = new NpgsqlConnection(Env.Database.RuntimeConnection);
        await db.OpenAsync();
        await using (var query = new NpgsqlCommand("SELECT count(*) FROM document_template", db))
        {
            Assert.That(await query.ExecuteScalarAsync(), Is.EqualTo(0L));
        }

        await using var transaction = await db.BeginTransactionAsync();
        await using (
            var scope = new NpgsqlCommand("SELECT set_config('vairas.school_id',@school,true)", db, transaction)
        )
        {
            scope.Parameters.AddWithValue("school", Guid.NewGuid().ToString("D"));
            await scope.ExecuteScalarAsync();
        }

        await using (var query = new NpgsqlCommand("SELECT count(*) FROM document_template", db, transaction))
        {
            Assert.That(await query.ExecuteScalarAsync(), Is.EqualTo(0L));
        }

        await transaction.RollbackAsync();
        Assert.That(template.TemplateId, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public async Task Missing_parent_revision_audit_rolls_back_root_change()
    {
        var document = await PreparedDocumentAsync();

        Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using var db = new NpgsqlConnection(Env.Database.RuntimeConnection);
            await db.OpenAsync();
            await using var transaction = await db.BeginTransactionAsync();
            await using var command = new NpgsqlCommand(
                "SELECT set_config('vairas.school_id',@school,true); UPDATE training_document SET revision=revision+1 WHERE document_id=@id",
                db,
                transaction
            );
            command.Parameters.AddWithValue("school", Env.School.ToString("D"));
            command.Parameters.AddWithValue("id", document.DocumentId);
            await command.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
        });

        Assert.That((await DocumentAsync(document.DocumentId)).Revision, Is.EqualTo(document.Revision));
    }
}
