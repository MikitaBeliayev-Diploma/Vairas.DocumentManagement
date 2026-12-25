namespace Vairas.DocumentManagement.Business.Constants;

/// <summary>The formats every generated document exists in. The names are stored and used in download requests.</summary>
public static class ArtifactFormats
{
    public const string Pdf = "pdf";
    public const string Docx = "docx";

    public static bool IsKnown(string format)
    {
        return format is Pdf or Docx;
    }
}
