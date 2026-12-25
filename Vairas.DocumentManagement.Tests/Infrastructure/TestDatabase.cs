namespace Vairas.DocumentManagement.Tests.Infrastructure;

/// <summary>
/// The PostgreSQL database of a test run: a Docker container by default, or a database in a disposable cluster
/// given in <c>VAIRAS_TEST_ADMIN_CONNECTION</c>. The schema belongs to a migration role; the service connects
/// with a restricted runtime role and its workers find their work with a delivery role, as in production.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    private PostgreSqlContainer? container;
    private string adminConnection = "";
    private string database = "";
    private string ownerRole = "";
    private string runtimeRole = "";
    private string deliveryRole = "";

    public string OwnerConnection { get; private set; } = "";

    public string RuntimeConnection { get; private set; } = "";

    public string DeliveryConnection { get; private set; } = "";

    public async Task StartAsync()
    {
        adminConnection = Environment.GetEnvironmentVariable("VAIRAS_TEST_ADMIN_CONNECTION") ?? "";
        if (adminConnection.Length == 0)
        {
            container = new PostgreSqlBuilder("postgres:17").WithPassword(password).Build();
            await container.StartAsync();
            adminConnection = container.GetConnectionString();
        }

        var suffix = Guid.NewGuid().ToString("N");
        database = "dm_test_" + suffix;
        ownerRole = "dm_owner_" + suffix;
        runtimeRole = "dm_runtime_" + suffix;
        deliveryRole = "dm_delivery_" + suffix;
        foreach (var role in new[] { ownerRole, runtimeRole, deliveryRole })
        {
            await ExecuteAsync(
                adminConnection,
                $"CREATE ROLE {role} LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS"
            );
        }

        await ExecuteAsync(adminConnection, $"CREATE DATABASE {database} OWNER {ownerRole}");
        OwnerConnection = new NpgsqlConnectionStringBuilder(adminConnection)
        {
            Database = database,
            Username = ownerRole,
            Password = password,
            Pooling = false,
        }.ConnectionString;
        RuntimeConnection = new NpgsqlConnectionStringBuilder(OwnerConnection)
        {
            Username = runtimeRole,
        }.ConnectionString;
        DeliveryConnection = new NpgsqlConnectionStringBuilder(OwnerConnection)
        {
            Username = deliveryRole,
        }.ConnectionString;
        await using (var db = OwnerDb())
        {
            await db.Database.MigrateAsync();
            // A second run finds nothing to do: the migrations can be applied to an existing database.
            await db.Database.MigrateAsync();
        }

        await ApplyGrantsAsync();
    }

    /// <summary>A context of the schema owner. Row-level security does not hide rows from it.</summary>
    public DocumentDbContext OwnerDb()
    {
        return new(new DbContextOptionsBuilder<DocumentDbContext>().UseNpgsql(OwnerConnection).Options);
    }

    /// <summary>Applies <c>runtime-grants.sql</c> with the role names of this run.</summary>
    public async Task ApplyGrantsAsync()
    {
        var grants = await File.ReadAllTextAsync(RepositoryFiles.RuntimeGrants);
        await ExecuteAsync(
            OwnerConnection,
            grants
                .Replace("v_document_management_runtime", runtimeRole)
                .Replace("v_document_management_delivery", deliveryRole)
                .Replace("v_document_management_migration", ownerRole)
        );
    }

    /// <summary>Empties every table, so the next test does not see the rows of the previous one.</summary>
    public Task ClearAsync()
    {
        return ExecuteAsync(
            OwnerConnection,
            "TRUNCATE document_review,inbox_message,download_grant,publication_decision,rendered_artifact,operation_outcome,document_job,evidence_checkpoint,state_event,operation_receipt,document_version,training_document,contract_signed_copy,training_contract,template_version,document_template,file_object"
        );
    }

    public static async Task ExecuteAsync(string connection, string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>The first column of every row the query returns, as text.</summary>
    public static async Task<List<string?>> ColumnAsync(string connection, string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        await using var reader = await command.ExecuteReaderAsync();
        var values = new List<string?>();
        while (await reader.ReadAsync())
        {
            values.Add(await reader.IsDBNullAsync(0) ? null : reader.GetValue(0).ToString());
        }

        return values;
    }

    public static async Task<string> ScalarAsync(string connection, string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        return (await command.ExecuteScalarAsync())?.ToString() ?? "";
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        if (database.Length > 0)
        {
            await ExecuteAsync(adminConnection, $"DROP DATABASE IF EXISTS {database} WITH (FORCE)");
        }

        if (ownerRole.Length > 0)
        {
            await ExecuteAsync(
                adminConnection,
                $"DROP ROLE IF EXISTS {runtimeRole}; DROP ROLE IF EXISTS {deliveryRole}; DROP ROLE IF EXISTS {ownerRole}"
            );
        }

        if (container is not null)
        {
            await container.DisposeAsync();
        }
    }
}
