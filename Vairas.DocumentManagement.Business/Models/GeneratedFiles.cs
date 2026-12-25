namespace Vairas.DocumentManagement.Business.Models;

/// <summary>The stored files of one generated document: both formats and the frozen data it was rendered from.</summary>
public sealed record GeneratedFiles(FileObject Docx, FileObject Pdf, FileObject Basis);
