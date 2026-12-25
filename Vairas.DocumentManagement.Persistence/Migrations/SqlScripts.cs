namespace Vairas.DocumentManagement.Persistence.Migrations;

/// <summary>The SQL scripts that are built into the assembly: the schema of the first migration and the grants.</summary>
public static class SqlScripts
{
    public static string Read(string file)
    {
        var assembly = typeof(SqlScripts).Assembly;
        var name = assembly
            .GetManifestResourceNames()
            .Single(resource => resource.EndsWith("." + file, StringComparison.Ordinal));
        using var stream =
            assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The SQL script '{file}' is not built into the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
