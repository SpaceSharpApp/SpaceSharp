namespace SpaceSharp.Services;

/// <summary>The typefaces a report is set in.</summary>
public enum ReportFont
{
    /// <summary>Running text.</summary>
    Regular,
    /// <summary>Names in tables and on the map.</summary>
    SemiBold,
    /// <summary>Headings and figures.</summary>
    Bold,
    /// <summary>The product's name and nothing else: the wordmark's typeface has Basic Latin only.</summary>
    Wordmark
}

/// <summary>Measures text for the layout, with the fonts the pages will be drawn in.</summary>
public interface IReportTextMeasure
{
    /// <summary>The width a text takes on one line.</summary>
    /// <param name="text">The text; may be empty.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size in points.</param>
    /// <returns>The advance width in points; 0 for an empty text.</returns>
    double Width(string text, ReportFont font, double size);
}

/// <summary>Something drawn on a report page. Positions are in points from the page's top left corner, y growing downward.</summary>
public abstract record ReportShape;

/// <summary>A filled rectangle.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
/// <param name="Color">The fill as 0xRRGGBB.</param>
/// <param name="Radius">The corner radius; 0 for square corners.</param>
public sealed record ReportBox(double X, double Y, double Width, double Height, uint Color, double Radius = 0) : ReportShape;

/// <summary>One line of text.</summary>
/// <param name="X">The left edge of the first glyph.</param>
/// <param name="Baseline">The baseline's y.</param>
/// <param name="Text">The text.</param>
/// <param name="Font">The typeface.</param>
/// <param name="Size">The font size in points.</param>
/// <param name="Color">The text color as 0xRRGGBB.</param>
public sealed record ReportLabel(double X, double Baseline, string Text, ReportFont Font, double Size, uint Color) : ReportShape;

/// <summary>One page of a report.</summary>
/// <param name="Width">The page width in points.</param>
/// <param name="Height">The page height in points.</param>
/// <param name="Shapes">What is drawn on it, in drawing order.</param>
public sealed record ReportPage(double Width, double Height, IReadOnlyList<ReportShape> Shapes);

/// <summary>A laid-out report: pages of rectangles and text that any drawing surface can replay.</summary>
/// <param name="Title">The document's title, for the file's properties.</param>
/// <param name="Pages">The pages in order, the cover first when there is one.</param>
public sealed record ReportDocument(string Title, IReadOnlyList<ReportPage> Pages);
