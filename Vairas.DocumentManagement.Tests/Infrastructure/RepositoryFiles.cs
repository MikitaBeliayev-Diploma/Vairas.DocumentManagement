namespace Vairas.DocumentManagement.Tests.Infrastructure;

/// <summary>Files of the repository the tests read, found from the folder of the test assembly.</summary>
public static class RepositoryFiles
{
    public static string Root { get; } = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));

    /// <summary>The grants of the runtime and delivery roles, as the deployment applies them.</summary>
    public static string RuntimeGrants { get; } =
        Path.Combine(Root, "Vairas.DocumentManagement.Persistence/Migrations/Sql/runtime-grants.sql");
}
