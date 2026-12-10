using System.Text;
using SkiaSharp;

namespace SpaceSharp.Services;

/// <summary>The report's typefaces as Skia fonts: measures text for the layout and draws it on the PDF's pages, both with the
/// same fonts and the same settings, so a line is exactly as wide on the page as the layout was told.</summary>
/// <remarks>Inter and the wordmark's typeface do not have every script. Text they cannot set, such as a folder named in Japanese,
/// is split into runs and each run is set in a system font that has it, so a name is never a row of empty boxes.</remarks>
public sealed class ReportFonts : IReportTextMeasure, IDisposable
{
    private readonly Dictionary<ReportFont, SKTypeface> _faces = new();
    private readonly Dictionary<(IntPtr Face, float Size), SKFont> _fonts = new();
    private readonly Dictionary<int, SKTypeface?> _fallbacks = new();

    /// <summary>Loads the typefaces.</summary>
    /// <param name="open">Gives a typeface's font file as a stream, which is read to its end and closed here; null when the file
    /// is not there, in which case a system font of the same weight stands in.</param>
    public ReportFonts(Func<ReportFont, Stream?> open)
    {
        foreach (ReportFont font in Enum.GetValues<ReportFont>())
        {
            _faces[font] = Load(open(font)) ?? SystemFace(font);
        }
    }

    /// <summary>The width a text takes on one line.</summary>
    /// <param name="text">The text; may be empty.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size in points.</param>
    /// <returns>The advance width in points; 0 for an empty text.</returns>
    public double Width(string text, ReportFont font, double size)
    {
        double width = 0;
        foreach ((string run, SKTypeface face) in Runs(text, font))
        {
            width += FontOf(face, size).MeasureText(run);
        }

        return width;
    }

    /// <summary>Draws one line of text.</summary>
    /// <param name="canvas">The page.</param>
    /// <param name="label">The line: where it starts, its baseline, typeface and size.</param>
    /// <param name="paint">The paint, already set to the line's color.</param>
    public void Draw(SKCanvas canvas, ReportLabel label, SKPaint paint)
    {
        float x = (float)label.X;
        foreach ((string run, SKTypeface face) in Runs(label.Text, label.Font))
        {
            SKFont font = FontOf(face, label.Size);
            canvas.DrawText(run, x, (float)label.Baseline, font, paint);
            x += font.MeasureText(run);
        }
    }

    /// <summary>Releases the fonts and the typefaces loaded from files.</summary>
    public void Dispose()
    {
        foreach (SKFont font in _fonts.Values)
        {
            font.Dispose();
        }

        _fonts.Clear();
        foreach (SKTypeface face in _faces.Values)
        {
            face.Dispose();
        }

        _faces.Clear();
        _fallbacks.Clear();
    }

    /// <summary>Splits a text into runs that one typeface can set each.</summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The typeface the text is meant to be in.</param>
    /// <returns>The runs in reading order with the typeface for each; one run in the meant typeface for the usual case of text it
    /// has every character of, and nothing for an empty text.</returns>
    private List<(string Run, SKTypeface Face)> Runs(string text, ReportFont font)
    {
        var runs = new List<(string Run, SKTypeface Face)>();
        if (text.Length == 0)
        {
            return runs;
        }

        SKTypeface primary = _faces[font];
        if (primary.ContainsGlyphs(text))
        {
            runs.Add((text, primary));
            return runs;
        }

        var run = new StringBuilder();
        SKTypeface current = primary;
        foreach (Rune rune in text.EnumerateRunes())
        {
            SKTypeface face = primary.ContainsGlyph(rune.Value) ? primary : Fallback(rune.Value) ?? primary;
            if (!ReferenceEquals(face, current) && run.Length > 0)
            {
                runs.Add((run.ToString(), current));
                run.Clear();
            }

            current = face;
            run.Append(rune);
        }

        if (run.Length > 0)
        {
            runs.Add((run.ToString(), current));
        }

        return runs;
    }

    /// <summary>A system typeface that has a character the report's own fonts lack.</summary>
    /// <param name="codepoint">The character's Unicode code point.</param>
    /// <returns>The typeface, remembered for the next time the character comes up; null when the system has none for it.</returns>
    private SKTypeface? Fallback(int codepoint)
    {
        if (!_fallbacks.TryGetValue(codepoint, out SKTypeface? face))
        {
            face = SKFontManager.Default.MatchCharacter(codepoint);
            _fallbacks[codepoint] = face;
        }

        return face;
    }

    /// <summary>The Skia font for a typeface at a size, made once and kept.</summary>
    /// <param name="face">The typeface.</param>
    /// <param name="size">The font size in points.</param>
    /// <returns>The font, set to measure and draw without hinting so widths scale exactly with the size.</returns>
    private SKFont FontOf(SKTypeface face, double size)
    {
        (IntPtr, float) key = (face.Handle, (float)size);
        if (!_fonts.TryGetValue(key, out SKFont? font))
        {
            font = new SKFont(face, (float)size)
            {
                Subpixel = true,
                LinearMetrics = true,
                Hinting = SKFontHinting.None,
                Edging = SKFontEdging.Antialias
            };
            _fonts[key] = font;
        }

        return font;
    }

    /// <summary>Reads a typeface from a font file.</summary>
    /// <param name="stream">The file's stream, closed here; null for a missing file.</param>
    /// <returns>The typeface; null when there is no file or it is not a font Skia can read.</returns>
    private static SKTypeface? Load(Stream? stream)
    {
        if (stream is null)
        {
            return null;
        }

        using (stream)
        {
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            using var data = SKData.CreateCopy(copy.ToArray());
            return SKTypeface.FromData(data);
        }
    }

    /// <summary>A system typeface that stands in for one of the report's own.</summary>
    /// <param name="font">The typeface that could not be loaded.</param>
    /// <returns>The system's default family in the matching weight.</returns>
    private static SKTypeface SystemFace(ReportFont font)
    {
        SKFontStyleWeight weight = font switch
        {
            ReportFont.Regular => SKFontStyleWeight.Normal,
            ReportFont.SemiBold => SKFontStyleWeight.SemiBold,
            ReportFont.Bold => SKFontStyleWeight.Bold,
            _ => SKFontStyleWeight.ExtraBold
        };
        return SKTypeface.FromFamilyName(SKTypeface.Default.FamilyName, weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? SKTypeface.Default;
    }
}
