namespace Vairas.DocumentManagement.Rendering;

/// <summary>
/// Makes the two files of a generated document: the template filled with the data of the document, and its PDF.
/// The steps are in the classes next to this one: <see cref="DocxTemplateValidator"/>,
/// <see cref="DocxTemplateFiller"/> and <see cref="PdfConverter"/>.
/// </summary>
public sealed class DocxRenderer(DocumentOptions options, RendererOptions rendererOptions) : IDocumentRenderer
{
    /// <summary>Stored with every generated document: which libraries and which layout made its files.</summary>
    public const string RendererVersion = "openxml-3.3.0-libreoffice-v1";

    private readonly DocxTemplateValidator validator = new(options);
    private readonly PdfConverter converter = new(options, rendererOptions);

    public void ValidateTemplate(byte[] docx, DocumentKind? kind)
    {
        validator.Validate(docx, kind);
    }

    /// <summary>Checks the template once more and fills it; the result is the DOCX file of the document.</summary>
    public byte[] Fill(byte[] template, RenderBasis basis)
    {
        validator.Validate(template, basis.Kind);
        return DocxTemplateFiller.Fill(template, basis);
    }

    public async Task<RenderOutput> RenderAsync(byte[] template, RenderBasis basis, CancellationToken ct)
    {
        var docx = Fill(template, basis);
        var pdf = await converter.ConvertAsync(docx, ct);
        return new(docx, pdf, RendererVersion);
    }
}
