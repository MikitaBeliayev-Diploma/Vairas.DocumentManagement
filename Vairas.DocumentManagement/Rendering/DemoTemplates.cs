namespace Vairas.DocumentManagement.Rendering;

/// <summary>Synthetic templates for demonstrations and tests. They are marked as such and approved for nothing.</summary>
public static class DemoTemplates
{
    /// <summary>The fields of every demonstration template and the caption printed above each.</summary>
    private static readonly IReadOnlyList<(string Field, string Label)> CommonFields =
    [
        (TemplateFields.SchoolName, "School"),
        (TemplateFields.StudentName, "Student"),
        (TemplateFields.Category, "Category"),
        (TemplateFields.EnrollmentId, "Enrollment reference"),
        (TemplateFields.GeneratedAt, "Generated at"),
        (TemplateFields.Readiness, "Readiness"),
        (TemplateFields.SnapshotVersion, "Evidence reference"),
        (TemplateFields.MissingItems, "Outstanding requirements"),
    ];

    /// <summary>What a journal and a report show in addition to a contract.</summary>
    private static readonly IReadOnlyList<(string Field, string Label)> EvidenceFields =
    [
        (TemplateFields.ProgramVersion, "Programme version"),
        (TemplateFields.ChecklistVersion, "Checklist version"),
        (TemplateFields.RuleSources, "Applicable rule editions"),
        (TemplateFields.ConfirmedTraining, "Confirmed training"),
        (TemplateFields.PreparedBy, "Prepared by (user reference)"),
        (TemplateFields.PreparedAt, "Prepared at"),
    ];

    public static byte[] Create(DocumentKind kind)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document();
            var body = main.Document.AppendChild(new Body());
            body.Append(CreateTitle(kind));
            body.Append(DocxText.CreateParagraph("DEMO — Synthetic template. Not approved for official use."));
            var withEvidence = kind != DocumentKind.TrainingContract;
            foreach (var (field, label) in withEvidence ? [.. CommonFields, .. EvidenceFields] : CommonFields)
            {
                body.Append(DocxText.CreateParagraph(label, true));
                body.Append(CreateField(field, "DEMO " + label));
            }

            if (withEvidence)
            {
                body.Append(CreateField(TemplateFields.EvidenceRows, "Evidence rows"));
            }

            body.Append(CreateA4Section());
            main.Document.Save();
        }

        return stream.ToArray();
    }

    private static Paragraph CreateTitle(DocumentKind kind)
    {
        var title = kind switch
        {
            DocumentKind.TrainingContract => "Training contract",
            DocumentKind.PracticalJournal => "Practical training journal",
            _ => "Training completion report",
        };
        return new Paragraph(
            new ParagraphProperties(new ParagraphStyleId { Val = "Title" }),
            new Run(
                new RunProperties(new Bold(), new Color { Val = "000000" }, new FontSize { Val = "32" }),
                new Text("Vairas " + title.ToLowerInvariant() + " demonstration")
            )
        );
    }

    /// <summary>A content control in a paragraph of its own, tagged with the name of the field.</summary>
    private static SdtBlock CreateField(string field, string placeholder)
    {
        return new SdtBlock(
            new SdtProperties(new Tag { Val = field }),
            new SdtContentBlock(DocxText.CreateParagraph(placeholder))
        );
    }

    /// <summary>An A4 page with 2 cm margins; sizes are in twentieths of a point.</summary>
    private static SectionProperties CreateA4Section()
    {
        return new SectionProperties(
            new PageSize { Width = 11906, Height = 16838 },
            new PageMargin
            {
                Top = 1134,
                Bottom = 1134,
                Left = 1134,
                Right = 1134,
                Header = 567,
                Footer = 567,
                Gutter = 0,
            }
        );
    }
}
