namespace Vairas.DocumentManagement.Startup;

/// <summary>`--migrate` and `--grant-runtime`: run as the migration role, then exit.</summary>
public static class DatabaseCommands
{
    private const string RuntimeGrantsScript = "runtime-grants.sql";

    public static async Task RunAsync(bool migrate, bool grantRuntime)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConfigurationConstants.MigrationConnectionVariable)
            ?? throw new InvalidOperationException(
                $"Supply {ConfigurationConstants.MigrationConnectionVariable} externally."
            );
        if (migrate)
        {
            await using var db = new DocumentDbContext(
                new DbContextOptionsBuilder<DocumentDbContext>().UseNpgsql(connectionString).Options
            );
            await db.Database.MigrateAsync();
        }

        if (grantRuntime)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(SqlScripts.Read(RuntimeGrantsScript), connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}
