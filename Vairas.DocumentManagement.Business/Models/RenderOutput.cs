namespace Vairas.DocumentManagement.Business.Models;

/// <summary>A rendered document in both formats, with the version of the renderer that produced it.</summary>
public sealed record RenderOutput(byte[] Docx, byte[] Pdf, string RendererVersion);
