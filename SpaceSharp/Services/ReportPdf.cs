using SkiaSharp;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>Writes a laid-out report as a PDF with Skia, which the app already draws with: the pages' rectangles and text go in
/// as vectors, with the fonts embedded, so the file is small, sharp at any zoom and its text can be selected and searched.</summary>
public static class ReportPdf
{
    /// <summary>Writes a report to a file, replacing one that is there.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="document">The laid-out report.</param>
    /// <param name="fonts">The fonts the report was laid out with.</param>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The place is not writable for this user.</exception>
    public static void Save(string path, ReportDocument document, ReportFonts fonts)
    {
        using FileStream file = File.Create(path);
        Write(file, document, fonts);
    }

    /// <summary>Writes a report to a stream.</summary>
    /// <param name="output">The stream the PDF is written to; left open.</param>
    /// <param name="document">The laid-out report.</param>
    /// <param name="fonts">The fonts the report was laid out with.</param>
    public static void Write(Stream output, ReportDocument document, ReportFonts fonts)
    {
        DateTime now = DateTime.Now;
        var metadata = new SKDocumentPdfMetadata(SKDocumentPdfMetadata.DefaultRasterDpi)
        {
            Title = document.Title,
            Creator = AppInfo.Title,
            Producer = AppInfo.Title,
            Creation = now,
            Modified = now
        };
        using var pdf = SKDocument.CreatePdf(output, metadata);
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
        foreach (ReportPage page in document.Pages)
        {
            // The canvas belongs to the document and is gone after EndPage, so it is not disposed here.
            SKCanvas canvas = pdf.BeginPage((float)page.Width, (float)page.Height);
            foreach (ReportShape shape in page.Shapes)
            {
                Draw(canvas, shape, paint, fonts);
            }

            pdf.EndPage();
        }

        pdf.Close();
    }

    /// <summary>Draws one shape.</summary>
    /// <param name="canvas">The page.</param>
    /// <param name="shape">A rectangle or a line of text.</param>
    /// <param name="paint">The paint every shape is drawn with; its color is set here.</param>
    /// <param name="fonts">The report's fonts.</param>
    private static void Draw(SKCanvas canvas, ReportShape shape, SKPaint paint, ReportFonts fonts)
    {
        switch (shape)
        {
            case ReportBox box:
                paint.Color = ColorOf(box.Color);
                var rect = SKRect.Create((float)box.X, (float)box.Y, (float)box.Width, (float)box.Height);
                if (box.Radius > 0)
                {
                    canvas.DrawRoundRect(rect, (float)box.Radius, (float)box.Radius, paint);
                }
                else
                {
                    canvas.DrawRect(rect, paint);
                }
                break;

            case ReportLabel label:
                paint.Color = ColorOf(label.Color);
                fonts.Draw(canvas, label, paint);
                break;
        }
    }

    /// <summary>A Skia color from the layout's 0xRRGGBB.</summary>
    /// <param name="rgb">The color as 0xRRGGBB.</param>
    /// <returns>The opaque color.</returns>
    private static SKColor ColorOf(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
