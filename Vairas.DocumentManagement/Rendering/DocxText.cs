namespace Vairas.DocumentManagement.Rendering;

/// <summary>The one look of the text the renderer writes into a document.</summary>
public static class DocxText
{
    private const string FontName = "Liberation Sans";
    private const string Black = "000000";

    /// <summary>The font size in half-points: 10 pt.</summary>
    private const string FontSizeHalfPoints = "20";

    /// <summary>Creates a paragraph of plain text; every line break of the text becomes a line break of the paragraph.</summary>
    public static Paragraph CreateParagraph(string text, bool bold = false)
    {
        var run = new Run(
            new RunProperties
            {
                RunFonts = new RunFonts { Ascii = FontName, HighAnsi = FontName },
                Bold = new Bold { Val = bold },
                Color = new Color { Val = Black },
                FontSize = new FontSize { Val = FontSizeHalfPoints },
            }
        );
        foreach (var line in text.Split('\n'))
        {
            if (run.Elements<Text>().Any())
            {
                run.Append(new Break());
            }

            run.Append(new Text(line) { Space = SpaceProcessingModeValues.Preserve });
        }

        return new Paragraph(run);
    }
}
