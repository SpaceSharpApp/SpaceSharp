using System.Text;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>The drive report as a PDF file: the Skia fonts that measure and draw it, and the file <see cref="ReportPdf"/> writes.</summary>
public class ReportPdfTests
{
    /// <summary>The report's fonts with no font files given, so every typeface is the system's stand-in and the test needs no app resources.</summary>
    /// <returns>The fonts; the caller disposes them.</returns>
    private static ReportFonts SystemFonts() => new(_ => null);

    /// <summary>The smallest report there is: a folder with one file and no sections filled.</summary>
    /// <returns>The report.</returns>
    private static DriveReport SmallReport() => new()
    {
        Title = "Projects",
        RootPath = @"C:\Projects",
        Scanned = new DateTime(2026, 12, 8, 10, 42, 0),
        Method = "folder walk",
        AppVersion = "3.1.0",
        Bytes = 1024,
        Files = 1,
        Folders = 0,
        Headline = "Projects holds 1 KB.",
        Lead = "It has 1 file in 0 folders."
    };

    [Fact]
    public void AReportIsWrittenAsAPdfAndTheStreamIsLeftOpen()
    {
        using ReportFonts fonts = SystemFonts();
        ReportDocument document = DriveReportLayout.Compose(SmallReport(), ReportOptions.Default, fonts);
        using var output = new MemoryStream();

        ReportPdf.Write(output, document, fonts);

        byte[] bytes = output.ToArray();
        Assert.True(bytes.Length > 1000, "the file is too small to hold two pages");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.Contains("%%EOF", Encoding.ASCII.GetString(bytes, bytes.Length - 32, 32));
        Assert.True(output.CanWrite);
    }

    [Fact]
    public void TextTwiceAsLargeIsTwiceAsWide()
    {
        using ReportFonts fonts = SystemFonts();

        double small = fonts.Width("Local Disk (C:)", ReportFont.Regular, 10);
        double large = fonts.Width("Local Disk (C:)", ReportFont.Regular, 20);

        Assert.True(small > 0);
        Assert.Equal(2 * small, large, 2);   // no hinting, so the width scales with the size
        Assert.Equal(0, fonts.Width(string.Empty, ReportFont.Regular, 10));
    }

    [Fact]
    public void TextInAScriptTheFontLacksStillHasAWidth()
    {
        using ReportFonts fonts = SystemFonts();

        // The wordmark's typeface has Basic Latin only; a name in another script is set in whatever system font has it.
        Assert.True(fonts.Width("写真 2026", ReportFont.Wordmark, 10) > fonts.Width(" 2026", ReportFont.Wordmark, 10));
    }
}
