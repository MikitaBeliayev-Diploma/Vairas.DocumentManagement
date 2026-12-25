namespace Vairas.DocumentManagement.Rendering;

/// <summary>Puts the data of one document into a template that has already passed <see cref="DocxTemplateValidator"/>.</summary>
public static class DocxTemplateFiller
{
    private const string NotSupplied = "Not supplied";
    private const string NotApplicable = "Not applicable";

    /// <summary>
    /// The fields every journal and report must show, whatever the template says: the enrollment, the requirement
    /// version, the readiness label and the missing items (AC-038, AC-041).
    /// </summary>
    private static readonly IReadOnlyList<(string Field, string Label)> EvidenceLines =
    [
        (TemplateFields.EnrollmentId, "Enrollment"),
        (TemplateFields.ProgramVersion, "Programme version"),
        (TemplateFields.Readiness, "Readiness"),
        (TemplateFields.MissingItems, "Missing or unresolved items"),
    ];

    /// <summary>What a completion report must show in addition: its preparer, the time and the confirmed training (AC-040).</summary>
    private static readonly IReadOnlyList<(string Field, string Label)> CompletionReportLines =
    [
        (TemplateFields.ConfirmedTraining, "Confirmed training"),
        (TemplateFields.PreparedBy, "Prepared by"),
        (TemplateFields.PreparedAt, "Prepared at"),
    ];

    public static byte[] Fill(byte[] template, RenderBasis basis)
    {
        using var stream = new MemoryStream();
        stream.Write(template);
        stream.Position = 0;
        using (var document = WordprocessingDocument.Open(stream, true))
        {
            var body = document.MainDocumentPart!.Document.Body!;
            var values = CreateValues(basis);
            FillContentControls(body, values, basis);
            AppendRequiredLines(body, values, basis);
            AppendBeforeSection(body, DocxText.CreateParagraph(DescribeProvenance(basis)));
            document.MainDocumentPart.Document.Save();
        }

        return stream.ToArray();
    }

    /// <summary>The text of every field except the table of training records.</summary>
    private static Dictionary<string, string> CreateValues(RenderBasis basis)
    {
        var evidence = basis.Evidence;
        return new Dictionary<string, string>
        {
            [TemplateFields.SchoolName] = basis.SchoolName,
            [TemplateFields.StudentName] = basis.StudentName,
            [TemplateFields.SchoolId] = basis.SchoolId.ToString("D"),
            [TemplateFields.EnrollmentId] = basis.EnrollmentId.ToString("D"),
            [TemplateFields.Category] = basis.Category,
            [TemplateFields.Kind] = basis.Kind.ToString(),
            [TemplateFields.GeneratedAt] = basis.GeneratedAt.ToString("O", CultureInfo.InvariantCulture),
            [TemplateFields.SnapshotVersion] = evidence?.SourceSnapshotVersion ?? NotApplicable,
            [TemplateFields.Readiness] = evidence?.Status ?? "External signature required",
            [TemplateFields.ProgramVersion] = evidence?.ProgramVersionId?.ToString("D") ?? NotSupplied,
            [TemplateFields.ChecklistVersion] = evidence?.ChecklistVersionId?.ToString("D") ?? NotSupplied,
            [TemplateFields.PreparedBy] = DescribePreparer(basis),
            [TemplateFields.PreparedAt] = evidence?.PreparedAt.ToString("O", CultureInfo.InvariantCulture)
                ?? NotApplicable,
            [TemplateFields.ConfirmedTraining] = evidence
                is { ConfirmedTheoryMinutes: int theory, ConfirmedPracticalMinutes: int practical }
                ? $"Theory {theory} min; practical {practical} min"
                : NotSupplied,
            [TemplateFields.RuleSources] = evidence?.RuleSources is { Length: > 0 } rules
                ? string.Join("; ", rules.Select(x => $"{x.Code}: {x.Edition} ({x.SourceUri}); {x.Applicability}"))
                : NotSupplied,
            [TemplateFields.MissingItems] = evidence is null
                ? "No signature validity is asserted."
                : string.Join(
                    "; ",
                    evidence
                        .Checks.Where(x => x.Outcome != EvidenceCheckOutcomes.Satisfied)
                        .Select(x => $"{x.Code}/{x.Field}: {x.Explanation}")
                ),
        };
    }

    private static string DescribePreparer(RenderBasis basis)
    {
        if (basis.Evidence?.PreparedBy is not Guid preparedBy)
        {
            return NotSupplied;
        }

        return basis.PreparedByName is { Length: > 0 } name
            ? $"{name} (user {preparedBy:D})"
            : preparedBy.ToString("D");
    }

    private static void FillContentControls(Body body, Dictionary<string, string> values, RenderBasis basis)
    {
        foreach (var control in body.Descendants<SdtElement>().ToArray())
        {
            var field = control.SdtProperties!.GetFirstChild<Tag>()!.Val!.Value!;
            if (control is not SdtBlock block)
            {
                throw new BadRequestException(ErrorMessages.BlockContentControlRequired);
            }

            var content = block.GetFirstChild<SdtContentBlock>()
                ?? throw new BadRequestException(ErrorMessages.ContentControlNotValid);
            content.RemoveAllChildren();
            if (field == TemplateFields.EvidenceRows)
            {
                content.Append(EvidenceTable.Create(basis.Evidence?.Rows ?? []));
            }
            else
            {
                content.Append(DocxText.CreateParagraph(values[field]));
            }
        }
    }

    /// <summary>
    /// A school template may place the required fields itself; whatever it leaves out is added at the end, so that
    /// no template can omit them.
    /// </summary>
    private static void AppendRequiredLines(Body body, Dictionary<string, string> values, RenderBasis basis)
    {
        if (basis.Kind == DocumentKind.TrainingContract || basis.Evidence is null)
        {
            return;
        }

        var placed = body.Descendants<SdtElement>()
            .Select(x => x.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value)
            .ToHashSet();
        var required = new List<(string Field, string Label)>(EvidenceLines);
        if (basis.Kind == DocumentKind.CompletionReport)
        {
            required.AddRange(CompletionReportLines);
        }

        foreach (var (field, label) in required)
        {
            if (!placed.Contains(field))
            {
                AppendBeforeSection(body, DocxText.CreateParagraph($"{label}: {values[field]}"));
            }
        }
    }

    /// <summary>The closing line that says what the file is and that only the service knows whether it is still current.</summary>
    private static string DescribeProvenance(RenderBasis basis)
    {
        return $"Generated artifact {basis.GenerationId?.ToString("D") ?? "demonstration"}. Template version {basis.TemplateVersionId:D}. Generated {basis.GeneratedAt:O}. Evidence {basis.Evidence?.SourceSnapshotVersion ?? "not applicable"}. Current publication and readiness must be checked in Vairas; external copies cannot be recalled.";
    }

    /// <summary>The section properties must stay the last element of the body, so new text goes before them.</summary>
    private static void AppendBeforeSection(Body body, Paragraph paragraph)
    {
        var section = body.GetFirstChild<SectionProperties>();
        if (section is null)
        {
            body.Append(paragraph);
        }
        else
        {
            body.InsertBefore(paragraph, section);
        }
    }
}
