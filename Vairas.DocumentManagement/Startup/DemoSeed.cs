namespace Vairas.DocumentManagement.Startup;

/// <summary>Development-only installation of DEMO templates; requires VAIRAS_DEMO=on.</summary>
public static class DemoSeed
{
    private const string ActivationReason = "Explicit DEMO installation.";

    /// <summary>
    /// Creates, for every kind of document, a template with one active version, acting as the administrator named
    /// in the environment. The operation IDs are derived from the school and the kind, so running the command again
    /// repeats nothing.
    /// </summary>
    public static async Task RunAsync(WebApplication app)
    {
        if (
            !app.Environment.IsDevelopment()
            || Environment.GetEnvironmentVariable(ConfigurationConstants.DemoVariable)
                != ConfigurationConstants.DemoEnabledValue
        )
        {
            throw new InvalidOperationException(
                $"Demo seed requires Development and {ConfigurationConstants.DemoVariable}={ConfigurationConstants.DemoEnabledValue}."
            );
        }

        var schoolId = ReadRequiredId(ConfigurationConstants.DemoSchoolVariable);
        var actor = new DocumentActor(
            ReadRequiredId(ConfigurationConstants.DemoIdentityVariable),
            ReadRequiredId(ConfigurationConstants.DemoSessionVariable),
            ReadRequiredId(ConfigurationConstants.DemoUserVariable),
            null,
            null,
            DateTimeOffset.UtcNow.AddSeconds(IntegrationConstants.ActorTrustSeconds),
            Guid.NewGuid().ToString("D")
        );
        using var scope = app.Services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IDocumentAuthorizationService>();
        var templates = scope.ServiceProvider.GetRequiredService<IDocumentTemplateService>();
        var files = scope.ServiceProvider.GetRequiredService<IDocumentFileService>();
        var ct = CancellationToken.None;
        foreach (var kind in Enum.GetValues<DocumentKind>())
        {
            actor = await authorization.ReadmitAsync(actor, ct);
            var created = await templates.CreateTemplateAsync(
                new()
                {
                    SchoolId = schoolId,
                    OperationId = DeriveOperationId(schoolId, kind, "template"),
                    Kind = kind.ToString(),
                    Name = "DEMO " + kind,
                },
                actor,
                ct
            );
            var uploaded = await files.UploadFileAsync(
                new()
                {
                    SchoolId = schoolId,
                    OperationId = DeriveOperationId(schoolId, kind, "upload"),
                    Purpose = nameof(FilePurpose.Template),
                    Content = DemoTemplates.Create(kind),
                },
                actor,
                ct
            );
            var file = await files.GetFileAsync(schoolId, uploaded.Value.FileId, actor, ct);
            if (file.ScanStatus != ScanStatus.Clean)
            {
                throw new InvalidOperationException("Wait for scanner recovery and rerun the same seed command.");
            }

            var withVersion = await templates.AddVersionAsync(
                new()
                {
                    SchoolId = schoolId,
                    TemplateId = created.Value.TemplateId,
                    OperationId = DeriveOperationId(schoolId, kind, "version"),
                    FileId = file.FileId,
                    ExpectedRevision = created.Value.Revision,
                },
                actor,
                ct
            );
            await templates.ActivateVersionAsync(
                new()
                {
                    SchoolId = schoolId,
                    TemplateId = created.Value.TemplateId,
                    VersionId = withVersion.Value.Versions[^1].TemplateVersionId,
                    OperationId = DeriveOperationId(schoolId, kind, "activate"),
                    ExpectedRevision = withVersion.Value.Revision,
                    Reason = ActivationReason,
                },
                actor,
                ct
            );
        }
    }

    private static Guid ReadRequiredId(string variable)
    {
        return Guid.Parse(
            Environment.GetEnvironmentVariable(variable) ?? throw new InvalidOperationException("Missing " + variable)
        );
    }

    /// <summary>The same school, kind and step always give the same operation ID.</summary>
    private static Guid DeriveOperationId(Guid schoolId, DocumentKind kind, string step)
    {
        var name = Encoding.UTF8.GetBytes($"{schoolId:D}:{kind}:{step}:v1");
        return new Guid(SHA256.HashData(name).AsSpan(0, 16));
    }
}
