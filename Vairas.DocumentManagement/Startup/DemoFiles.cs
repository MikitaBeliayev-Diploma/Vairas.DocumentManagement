namespace Vairas.DocumentManagement.Startup;

/// <summary>Writes synthetic DEMO templates and renders fixture documents to VAIRAS_ARTIFACT_DIRECTORY.</summary>
public static class DemoFiles
{
    private const string FixtureSchemaVersion = "fixture-v1";
    private const long FixtureRevision = 7;
    private const int FixtureRowCount = 55;

    private static readonly Guid FixtureSchoolId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid FixtureEnrollmentId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid FixtureSnapshotId = Guid.Parse("33333333-3333-4333-8333-333333333333");

    public static async Task WriteDemoTemplatesAsync()
    {
        var directory = CreateArtifactDirectory();
        foreach (var kind in Enum.GetValues<DocumentKind>())
        {
            await File.WriteAllBytesAsync(Path.Combine(directory, kind + ".docx"), DemoTemplates.Create(kind));
        }
    }

    /// <summary>
    /// Renders one document of every kind from invented data. The results are looked at by people and compared by
    /// the layout checks; a long table is included to show how it breaks across pages.
    /// </summary>
    public static async Task RenderFixturesAsync()
    {
        var directory = CreateArtifactDirectory();
        var renderer = new DocxRenderer(new(), new());
        foreach (var kind in Enum.GetValues<DocumentKind>())
        {
            var basis = new RenderBasis(
                FixtureSchemaVersion,
                kind,
                FixtureSchoolId,
                FixtureEnrollmentId,
                Guid.NewGuid(),
                "Vairas Synthetic Driving School",
                "B",
                "Микита Šynthetic Learner",
                1,
                1,
                1,
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                kind == DocumentKind.TrainingContract ? null : CreateFixtureEvidence(kind)
            );
            var result = await renderer.RenderAsync(DemoTemplates.Create(kind), basis, CancellationToken.None);
            await File.WriteAllBytesAsync(Path.Combine(directory, kind + ".docx"), result.Docx);
            await File.WriteAllBytesAsync(Path.Combine(directory, kind + ".pdf"), result.Pdf);
        }
    }

    private static string CreateArtifactDirectory()
    {
        var directory = Environment.GetEnvironmentVariable(ConfigurationConstants.ArtifactDirectoryVariable)
            ?? throw new InvalidOperationException($"Set {ConfigurationConstants.ArtifactDirectoryVariable}.");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static EvidencePayload CreateFixtureEvidence(DocumentKind kind)
    {
        var firstLessonStart = DateTimeOffset.Parse("2026-09-01T10:00:00+02:00", CultureInfo.InvariantCulture);
        var firstLessonEnd = DateTimeOffset.Parse("2026-09-01T11:00:00+02:00", CultureInfo.InvariantCulture);
        var rows = Enumerable
            .Range(1, FixtureRowCount)
            .Select(i => new EvidenceRow(
                i % 3 == 0 ? "Theory" : "Practical",
                Guid.NewGuid(),
                Guid.NewGuid(),
                "Confirmed",
                45,
                firstLessonStart.AddDays(i),
                firstLessonEnd.AddDays(i),
                12.5m,
                ["Urban driving", "Road safety"],
                ["Instructor Confirm", "Student Confirm"],
                null,
                null
            ))
            .ToArray();
        return new EvidencePayload(
            FixtureSchoolId,
            FixtureEnrollmentId,
            FixtureSnapshotId,
            kind.ToString(),
            FixtureRevision,
            FixtureRevision,
            "Incomplete",
            false,
            true,
            DocumentRules.SourceVersion(FixtureSnapshotId, FixtureRevision),
            FixtureSchemaVersion,
            DateTimeOffset.UtcNow,
            rows,
            [new("DEMO_POLICY", "Authority", "Unverified", "This demonstration has no approved legal policy.")]
        );
    }
}
