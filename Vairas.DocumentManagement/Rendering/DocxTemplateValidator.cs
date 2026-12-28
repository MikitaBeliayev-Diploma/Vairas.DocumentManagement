namespace Vairas.DocumentManagement.Rendering;

/// <summary>
/// Decides whether a DOCX file may serve as a template: it must open safely, contain nothing that runs or reaches
/// outside the file, and keep all its fields in the body.
/// </summary>
public sealed class DocxTemplateValidator(DocumentOptions options)
{
    /// <summary>A DOCX file is a ZIP archive; no honest document has this many entries.</summary>
    private const int MostArchiveEntries = 2000;

    /// <summary>
    /// Checks a template. With <paramref name="kind"/> the fields this kind of document cannot do without must be
    /// present; without it only the safety of the file and the names of the fields are checked.
    /// </summary>
    public void Validate(byte[] docx, DocumentKind? kind)
    {
        if (docx.LongLength is 0 || docx.LongLength > options.MaxUploadBytes)
        {
            throw new BadRequestException(ErrorMessages.TemplateSizeNotValid);
        }

        try
        {
            RequireSafeArchive(docx);
            using var document = WordprocessingDocument.Open(new MemoryStream(docx), false);
            if (
                document.DocumentType != WordprocessingDocumentType.Document
                || document.MainDocumentPart?.Document.Body is null
            )
            {
                throw new BadRequestException(ErrorMessages.DocxRequired);
            }

            var body = document.MainDocumentPart.Document.Body;
            RequirePassiveContent(document, body);
            RequireKnownFields(body, kind);
            if (new OpenXmlValidator().Validate(document).Take(1).Any())
            {
                throw new BadRequestException(ErrorMessages.DocxStructureNotValid);
            }
        }
        catch (Exception e)
            when (e
                    is InvalidDataException
                        or IOException
                        or OpenXmlPackageException
                        or XmlException
                        or OverflowException
            )
        {
            throw new BadRequestException(ErrorMessages.DocxNotValid, e);
        }
    }

    /// <summary>The archive is looked at before it is opened as a document: its size when unpacked and what it holds.</summary>
    private void RequireSafeArchive(byte[] docx)
    {
        using var zip = new ZipArchive(new MemoryStream(docx), ZipArchiveMode.Read);
        if (
            zip.Entries.Count > MostArchiveEntries
            || zip.Entries.Sum(x => x.Length) > options.MaxExpandedDocxBytes
            || zip.Entries.Any(x =>
                x.FullName.Contains("..", StringComparison.Ordinal)
                || x.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase)
                || x.FullName.Contains("embeddings/", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            throw new BadRequestException(ErrorMessages.TemplateUnsafe);
        }
    }

    /// <summary>
    /// A template may not refer to anything outside the file, may not contain fields that Word computes or content
    /// it pulls in, and may keep content controls only in the body.
    /// </summary>
    private static void RequirePassiveContent(WordprocessingDocument document, Body body)
    {
        var parts = ListParts(document).ToArray();
        if (
            parts.Any(p => p.ExternalRelationships.Any() || p.HyperlinkRelationships.Any(r => r.IsExternal))
            || document.ExternalRelationships.Any()
        )
        {
            throw new BadRequestException(ErrorMessages.ExternalRelationshipForbidden);
        }

        if (parts.Any(p => p.RootElement is not null && HasActiveContent(p.RootElement)))
        {
            throw new BadRequestException(ErrorMessages.ActiveContentForbidden);
        }

        if (
            parts
                .Where(p => p != document.MainDocumentPart)
                .Any(p => p.RootElement?.Descendants<SdtElement>().Any() == true)
        )
        {
            throw new BadRequestException(ErrorMessages.BodyContentControlsRequired);
        }

        if (HasActiveContent(body))
        {
            throw new BadRequestException(ErrorMessages.ActiveContentForbidden);
        }
    }

    private static void RequireKnownFields(Body body, DocumentKind? kind)
    {
        var tags = body.Descendants<SdtElement>()
            .Select(x => x.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value)
            .ToArray();
        if (tags.Length == 0 || tags.Any(x => x is null || !TemplateFields.All.Contains(x)))
        {
            throw new BadRequestException(ErrorMessages.TemplateFieldUnknown);
        }

        // The filler replaces a whole paragraph: a field inside a line or a table cell could not be filled later.
        if (body.Descendants<SdtElement>().Any(x => x is not SdtBlock))
        {
            throw new BadRequestException(ErrorMessages.BlockContentControlRequired);
        }

        if (body.Descendants<SdtBlock>().Any(x => x.GetFirstChild<SdtContentBlock>() is null))
        {
            throw new BadRequestException(ErrorMessages.ContentControlNotValid);
        }

        if (kind is null)
        {
            return;
        }

        // Every document names the school and the student; a journal and a report also list the training records.
        if (
            !tags.Contains(TemplateFields.SchoolName)
            || !tags.Contains(TemplateFields.StudentName)
            || kind != DocumentKind.TrainingContract && !tags.Contains(TemplateFields.EvidenceRows)
        )
        {
            throw new BadRequestException(ErrorMessages.RequiredTemplateFieldsMissing);
        }
    }

    private static bool HasActiveContent(OpenXmlElement element)
    {
        return element.Descendants<FieldCode>().Any()
            || element.Descendants<SimpleField>().Any()
            || element.Descendants<AltChunk>().Any();
    }

    /// <summary>Every part of the document, however deep, each one once.</summary>
    private static IEnumerable<OpenXmlPart> ListParts(OpenXmlPartContainer container)
    {
        var visited = new HashSet<Uri>();
        var pending = new Stack<OpenXmlPart>(container.Parts.Select(x => x.OpenXmlPart));
        while (pending.TryPop(out var part))
        {
            if (!visited.Add(part.Uri))
            {
                continue;
            }

            yield return part;
            foreach (var child in part.Parts)
            {
                pending.Push(child.OpenXmlPart);
            }
        }
    }
}
