namespace Vairas.DocumentManagement.Tests.Rendering;

/// <summary>The DOCX renderer: which templates it accepts and what it writes into them.</summary>
[TestFixture, Category("Unit")]
public sealed class DocxRendererTests
{
    [TestCase(DocumentKind.TrainingContract)]
    [TestCase(DocumentKind.PracticalJournal)]
    [TestCase(DocumentKind.CompletionReport)]
    public void Demo_templates_are_valid_and_fill_exact_unicode_inputs(DocumentKind kind)
    {
        var renderer = new DocxRenderer(new(), new());
        var template = DemoTemplates.Create(kind);
        renderer.ValidateTemplate(template, kind);
        var school = Guid.NewGuid();
        var enrollment = Guid.NewGuid();
        var snapshot = Guid.NewGuid();
        var evidence =
            kind == DocumentKind.TrainingContract
                ? null
                : new EvidencePayload(
                    school,
                    enrollment,
                    snapshot,
                    kind.ToString(),
                    1,
                    1,
                    "Ready",
                    true,
                    true,
                    DocumentRules.SourceVersion(snapshot, 1),
                    "fixture-v1",
                    DateTimeOffset.UtcNow,
                    [
                        new(
                            "Practical",
                            Guid.NewGuid(),
                            Guid.NewGuid(),
                            "Confirmed",
                            45,
                            DateTimeOffset.UtcNow.AddHours(-2),
                            DateTimeOffset.UtcNow.AddHours(-1),
                            12.5m,
                            ["Urban driving"],
                            ["Instructor Confirm", "Student Confirm"],
                            null,
                            null
                        ),
                    ],
                    []
                );
        var basis = new RenderBasis(
            "v1",
            kind,
            school,
            enrollment,
            Guid.NewGuid(),
            "Škola <B>",
            "B",
            "Микита Learner",
            1,
            1,
            1,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            evidence
        );
        var result = renderer.Fill(template, basis);
        using var doc = WordprocessingDocument.Open(new MemoryStream(result), false);
        Assert.That(doc.MainDocumentPart!.Document.InnerText, Does.Contain("Микита Learner"));
        Assert.That(doc.MainDocumentPart.Document.InnerText, Does.Contain("Škola <B>"));
        Assert.That(doc.MainDocumentPart.Document.InnerText, Does.Contain("DEMO"));
        Assert.That(new OpenXmlValidator().Validate(doc), Is.Empty);
    }

    [Test]
    public void A_completion_report_names_preparer_time_and_confirmed_training_even_when_the_template_omits_them()
    {
        // AC-040. A journal template has none of the three fields; used for a completion report it must still state them.
        var renderer = new DocxRenderer(new(), new());
        byte[] template;
        using (var buffer = new MemoryStream())
        {
            var demo = DemoTemplates.Create(DocumentKind.CompletionReport);
            buffer.Write(demo);
            buffer.Position = 0;
            using (var edit = WordprocessingDocument.Open(buffer, true))
            {
                foreach (
                    var control in edit.MainDocumentPart!.Document.Descendants<SdtBlock>()
                        .Where(x =>
                            x.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value
                                is "preparedBy"
                                    or "preparedAt"
                                    or "confirmedTraining"
                        )
                        .ToArray()
                )
                {
                    control.Remove();
                }

                edit.MainDocumentPart.Document.Save();
            }
            template = buffer.ToArray();
        }
        var school = Guid.NewGuid();
        var enrollment = Guid.NewGuid();
        var snapshot = Guid.NewGuid();
        var preparer = Guid.NewGuid();
        var prepared = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        var evidence = new EvidencePayload(
            school,
            enrollment,
            snapshot,
            "CompletionReport",
            1,
            1,
            "Ready",
            true,
            true,
            DocumentRules.SourceVersion(snapshot, 1),
            "fixture-v1",
            prepared,
            [],
            [],
            PreparedBy: preparer,
            ConfirmedTheoryMinutes: 600,
            ConfirmedPracticalMinutes: 1350
        );
        var basis = new RenderBasis(
            "v1",
            DocumentKind.CompletionReport,
            school,
            enrollment,
            Guid.NewGuid(),
            "School",
            "B",
            "Learner",
            1,
            1,
            1,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            evidence,
            PreparedByName: "Ona Administratorė"
        );
        using var doc = WordprocessingDocument.Open(new MemoryStream(renderer.Fill(template, basis)), false);
        var text = doc.MainDocumentPart!.Document.InnerText;
        Assert.That(text, Does.Contain(preparer.ToString("D")));
        Assert.That(text, Does.Contain($"Ona Administratorė (user {preparer:D})"));
        Assert.That(text, Does.Contain("Theory 600 min; practical 1350 min"));
        Assert.That(text, Does.Contain("2026-12-01T09:00:00"));
        Assert.That(new OpenXmlValidator().Validate(doc), Is.Empty);
    }

    [Test]
    public void A_journal_names_the_version_and_source_of_each_fact_and_keeps_required_fields_a_template_left_out()
    {
        // AC-037/038: every row says which record version and lesson source it rests on; enrollment, programme version,
        // readiness and missing items are printed even when the school's template has no place for them.
        var renderer = new DocxRenderer(new(), new());
        byte[] template;
        using (var buffer = new MemoryStream())
        {
            var demo = DemoTemplates.Create(DocumentKind.PracticalJournal);
            buffer.Write(demo);
            buffer.Position = 0;
            using (var edit = WordprocessingDocument.Open(buffer, true))
            {
                foreach (
                    var control in edit.MainDocumentPart!.Document.Descendants<SdtBlock>()
                        .Where(x =>
                            x.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value
                                is "enrollmentId"
                                    or "programVersion"
                                    or "readiness"
                                    or "missingItems"
                        )
                        .ToArray()
                )
                {
                    control.Remove();
                }

                edit.MainDocumentPart.Document.Save();
            }
            template = buffer.ToArray();
        }
        var school = Guid.NewGuid();
        var enrollment = Guid.NewGuid();
        var snapshot = Guid.NewGuid();
        var fact = Guid.NewGuid();
        var source = Guid.NewGuid();
        var evidence = new EvidencePayload(
            school,
            enrollment,
            snapshot,
            "PracticalJournal",
            1,
            1,
            "Incomplete",
            false,
            true,
            DocumentRules.SourceVersion(snapshot, 1),
            "fixture-v1",
            DateTimeOffset.UtcNow,
            [
                new(
                    "Practical",
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "AwaitingConfirmation",
                    0,
                    DateTimeOffset.UtcNow.AddHours(-2),
                    DateTimeOffset.UtcNow.AddHours(-1),
                    12.5m,
                    ["Urban driving"],
                    ["Instructor Confirm"],
                    null,
                    null,
                    null,
                    fact,
                    source
                ),
            ],
            [new("StudentConfirmation", "confirmations", "Unsatisfied", "The learner has not confirmed the record.")]
        );
        var basis = new RenderBasis(
            "v1",
            DocumentKind.PracticalJournal,
            school,
            enrollment,
            Guid.NewGuid(),
            "School",
            "B",
            "Learner",
            1,
            1,
            1,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            evidence
        );
        using var doc = WordprocessingDocument.Open(new MemoryStream(renderer.Fill(template, basis)), false);
        var text = doc.MainDocumentPart!.Document.InnerText;
        Assert.That(text, Does.Contain($"record version {fact:D}"));
        Assert.That(text, Does.Contain($"lesson source {source:D}"));
        Assert.That(text, Does.Contain(enrollment.ToString("D")));
        Assert.That(text, Does.Contain("Readiness:"));
        Assert.That(text, Does.Contain("Missing or unresolved items:"));
        Assert.That(text, Does.Contain("StudentConfirmation"));
        Assert.That(new OpenXmlValidator().Validate(doc), Is.Empty);
    }

    [Test]
    public void A_field_inside_a_line_is_rejected_when_the_template_is_checked_and_not_when_a_document_is_rendered()
    {
        var renderer = new DocxRenderer(new(), new());
        using var buffer = new MemoryStream();
        buffer.Write(DemoTemplates.Create(DocumentKind.TrainingContract));
        buffer.Position = 0;
        using (var document = WordprocessingDocument.Open(buffer, true))
        {
            var inline = new DocumentFormat.OpenXml.Wordprocessing.SdtRun(
                new DocumentFormat.OpenXml.Wordprocessing.SdtProperties(new Tag { Val = "schoolName" }),
                new DocumentFormat.OpenXml.Wordprocessing.SdtContentRun(
                    new DocumentFormat.OpenXml.Wordprocessing.Run(new DocumentFormat.OpenXml.Wordprocessing.Text("x"))
                )
            );
            document.MainDocumentPart!.Document.Body!.PrependChild(
                new DocumentFormat.OpenXml.Wordprocessing.Paragraph(inline)
            );
            document.MainDocumentPart.Document.Save();
        }

        var refusal = Assert.Throws<BadRequestException>(() =>
            renderer.ValidateTemplate(buffer.ToArray(), DocumentKind.TrainingContract)
        );
        Assert.That(refusal!.Message, Is.EqualTo(ErrorMessages.BlockContentControlRequired));
    }

    [Test]
    public void Unknown_fields_and_external_relationships_are_rejected_before_conversion()
    {
        var renderer = new DocxRenderer(new(), new());
        var bytes = DemoTemplates.Create(DocumentKind.TrainingContract);
        using var buffer = new MemoryStream();
        buffer.Write(bytes);
        buffer.Position = 0;
        using (var document = WordprocessingDocument.Open(buffer, true))
        {
            document.MainDocumentPart!.Document.Descendants<Tag>().First().Val = "execute";
            document.MainDocumentPart.Document.Save();
        }
        Assert.Catch<VairasBaseException>(() =>
            renderer.ValidateTemplate(buffer.ToArray(), DocumentKind.TrainingContract)
        );
        using var other = new MemoryStream();
        other.Write(bytes);
        other.Position = 0;
        using (var document = WordprocessingDocument.Open(other, true))
        {
            document.MainDocumentPart!.AddExternalRelationship(
                "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image",
                new Uri("https://example.test/private")
            );
        }

        Assert.Catch<VairasBaseException>(() =>
            renderer.ValidateTemplate(other.ToArray(), DocumentKind.TrainingContract)
        );
    }
}
