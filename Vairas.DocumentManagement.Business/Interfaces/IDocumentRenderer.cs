namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Checks DOCX templates and renders documents from them.</summary>
public interface IDocumentRenderer
{
    /// <summary>
    /// Throws <see cref="BadRequestException"/> when the file is not a safe template. With a kind it also has to
    /// contain the fields that kind of document requires.
    /// </summary>
    void ValidateTemplate(byte[] docx, DocumentKind? kind);
    Task<RenderOutput> RenderAsync(byte[] template, RenderBasis basis, CancellationToken ct);
}
