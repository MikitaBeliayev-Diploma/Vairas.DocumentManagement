namespace Vairas.DocumentManagement.Startup;

/// <summary>
/// Operator commands that run instead of the web host. Offline commands need no configuration; the host commands use the
/// built application and run the same startup validation as a normal start first.
/// </summary>
public static class StartupCommands
{
    private const string WriteDemoTemplatesArgument = "--write-demo-templates";
    private const string RenderFixturesArgument = "--render-fixtures";
    private const string MigrateArgument = "--migrate";
    private const string GrantRuntimeArgument = "--grant-runtime";
    private const string ProvisionStorageArgument = "--provision-storage";
    private const string SeedDemoArgument = "--seed-demo";

    /// <summary>Runs an offline command (`--write-demo-templates`, `--render-fixtures`, `--migrate`, `--grant-runtime`).</summary>
    public static async Task<bool> TryRunOfflineAsync(string[] args)
    {
        if (args.Contains(WriteDemoTemplatesArgument))
        {
            await DemoFiles.WriteDemoTemplatesAsync();
            return true;
        }

        if (args.Contains(RenderFixturesArgument))
        {
            await DemoFiles.RenderFixturesAsync();
            return true;
        }

        var migrate = args.Contains(MigrateArgument);
        var grantRuntime = args.Contains(GrantRuntimeArgument);
        if (migrate || grantRuntime)
        {
            await DatabaseCommands.RunAsync(migrate, grantRuntime);
            return true;
        }

        return false;
    }

    /// <summary>Runs a command that needs the configured services (`--provision-storage`, `--seed-demo`).</summary>
    public static async Task<bool> TryRunWithHostAsync(WebApplication app, string[] args)
    {
        var provisionStorage = args.Contains(ProvisionStorageArgument);
        if (!provisionStorage && !args.Contains(SeedDemoArgument))
        {
            return false;
        }

        app.Services.GetRequiredService<IStartupValidator>().Validate();
        if (provisionStorage)
        {
            await app.Services.GetRequiredService<BlobContainerClient>().CreateIfNotExistsAsync();
        }
        else
        {
            await DemoSeed.RunAsync(app);
        }

        return true;
    }
}
