using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>Lays a <see cref="DriveReport"/> out on pages: an optional dark cover, the opening page with the answer and the map,
/// then the sections as plain tables. The result is a list of rectangles and text lines, so the layout can be tested without a
/// drawing surface and drawn by anything that can fill a rectangle and set a line of text.</summary>
/// <remarks>The pages are white whatever theme the app is in, since a report is printed and passed on. Amber is used as a fill only;
/// amber text on white is too faint to read.</remarks>
public sealed partial class DriveReportLayout
{
    /// <summary>The space kept clear at every edge of a page, in points.</summary>
    public const double Margin = 42;

    private const uint Paper = 0xFFFFFF;
    private const uint Ink = 0x1B1F24;
    private const uint Dim = 0x5A6068;
    private const uint Rule = 0xC9CED4;
    private const uint RowRule = 0xE1E4E8;
    private const uint Track = 0xECEEF0;
    private const uint Amber = 0xF5B82E;

    private const double BodySize = 9.75;
    private const double SmallSize = 9;
    private const double HeadingSize = 13.5;
    private const double LineHeight = 13;
    /// <summary>The height of a capital letter as a part of the font size, for centering a line in a row.</summary>
    private const double CapHeight = 0.72;
    /// <summary>The room the running head takes below the top margin.</summary>
    private const double HeadHeight = 30;
    /// <summary>The room the footer takes above the bottom margin.</summary>
    private const double FootHeight = 22;
    private const double SectionGap = 26;

    private readonly DriveReport _report;
    private readonly ReportOptions _options;
    private readonly IReportTextMeasure _measure;
    private readonly double _pageWidth;
    private readonly double _pageHeight;
    private readonly List<List<ReportShape>> _pages = new();
    private List<ReportShape> _page = new();
    private double _y;

    /// <summary>Prepares a layout; <see cref="Compose"/> is the way in.</summary>
    /// <param name="report">The report to lay out.</param>
    /// <param name="options">The paper, the cover and the sections.</param>
    /// <param name="measure">Measures text in the fonts the pages are drawn with.</param>
    private DriveReportLayout(DriveReport report, ReportOptions options, IReportTextMeasure measure)
    {
        _report = report;
        _options = options;
        _measure = measure;
        (_pageWidth, _pageHeight) = PageSize(options.Paper);
    }

    /// <summary>The left edge of the content.</summary>
    private static double Left => Margin;

    /// <summary>The width of the content.</summary>
    private double ContentWidth => _pageWidth - 2 * Margin;

    /// <summary>The right edge of the content.</summary>
    private double Right => _pageWidth - Margin;

    /// <summary>The lowest y the content may reach before the footer.</summary>
    private double Bottom => _pageHeight - Margin - FootHeight;

    /// <summary>A paper's size in points.</summary>
    /// <param name="paper">The paper.</param>
    /// <returns>The width and height, portrait.</returns>
    public static (double Width, double Height) PageSize(ReportPaper paper) =>
        paper == ReportPaper.Letter ? (612, 792) : (595.28, 841.89);

    /// <summary>Lays a report out.</summary>
    /// <param name="report">The report.</param>
    /// <param name="options">The paper, whether there is a cover, and the sections to include.</param>
    /// <param name="measure">Measures text in the fonts the pages will be drawn with.</param>
    /// <returns>The pages: the cover when asked for, then at least one page of content, each with its running head and footer.</returns>
    public static ReportDocument Compose(DriveReport report, ReportOptions options, IReportTextMeasure measure)
    {
        var layout = new DriveReportLayout(report, options, measure);
        var pages = new List<ReportPage>();
        if (options.Cover)
        {
            pages.Add(new ReportPage(layout._pageWidth, layout._pageHeight, layout.Cover()));
        }

        layout.Content();
        pages.AddRange(layout._pages.Select(shapes => new ReportPage(layout._pageWidth, layout._pageHeight, shapes)));
        return new ReportDocument($"{report.Kind}: {report.Title}", pages);
    }

    /// <summary>Lays out every content page and then numbers them.</summary>
    private void Content()
    {
        StartPage();
        Answer();
        if (_options.Sections.HasFlag(ReportSections.Items))
        {
            Items();
        }
        if (_options.Sections.HasFlag(ReportSections.Types))
        {
            Types();
        }
        if (_options.Sections.HasFlag(ReportSections.Ages))
        {
            Ages();
        }
        if (_options.Sections.HasFlag(ReportSections.LargestFiles))
        {
            LargestFiles();
        }
        if (_options.Sections.HasFlag(ReportSections.Cleanup))
        {
            Cleanup();
        }
        if (_options.Sections.HasFlag(ReportSections.Changes))
        {
            Changes();
        }
        if (_options.Sections.HasFlag(ReportSections.Notes))
        {
            Notes();
        }

        // The footer names the page count, which is only known now.
        for (int index = 0; index < _pages.Count; index++)
        {
            Foot(_pages[index], index + 1, _pages.Count);
        }
    }

    // ---------------------------------------------------------------- pages

    /// <summary>Starts a new content page with its running head and puts the cursor under it.</summary>
    private void StartPage()
    {
        _page = new List<ReportShape> { new ReportBox(0, 0, _pageWidth, _pageHeight, Paper) };
        _pages.Add(_page);

        const double markSize = 9;
        const double wordSize = 12.5;
        double baseline = Margin + 11;
        _page.Add(new ReportBox(Left, baseline - markSize, markSize, markSize, Amber));
        double wordLeft = Left + markSize + 6;
        Label(wordLeft, baseline, "Space", ReportFont.Wordmark, wordSize, 0x0D1117);
        Label(wordLeft + Width("Space", ReportFont.Wordmark, wordSize), baseline, "Sharp", ReportFont.Wordmark, wordSize, 0x8A5A00);

        double used = markSize + 6 + Width("SpaceSharp", ReportFont.Wordmark, wordSize) + 24;
        string title = Fit($"{_report.Kind}  ·  {_report.Title}", ReportFont.Regular, SmallSize, ContentWidth - used);
        LabelRight(Right, baseline, title, ReportFont.Regular, SmallSize, Dim);
        _page.Add(new ReportBox(Left, Margin + 20, ContentWidth, 0.75, Rule));
        _y = Margin + HeadHeight;
    }

    /// <summary>Starts a new page when the current one has no room for what comes next.</summary>
    /// <param name="height">The height that must fit below the cursor.</param>
    /// <returns>True when a new page was started.</returns>
    private bool Need(double height)
    {
        if (_y + height <= Bottom)
        {
            return false;
        }

        StartPage();
        return true;
    }

    /// <summary>Adds the footer to a finished page: what was scanned and when on the left, the page number on the right.</summary>
    /// <param name="page">The page's shapes.</param>
    /// <param name="number">The page's number, from 1.</param>
    /// <param name="count">How many content pages there are.</param>
    private void Foot(List<ReportShape> page, int number, int count)
    {
        _page = page;
        double top = _pageHeight - Margin - 13;
        double baseline = _pageHeight - Margin;
        page.Add(new ReportBox(Left, top, ContentWidth, 0.75, Rule));
        string pageText = $"Page {number} of {count}";
        double pageWidth = Width(pageText, ReportFont.Regular, SmallSize);
        LabelRight(Right, baseline, pageText, ReportFont.Regular, SmallSize, Dim);
        string source = $"{_report.RootPath}  ·  scanned {DriveReportText.DayAndTime(_report.Scanned)} ({_report.Method})  ·  SpaceSharp {_report.AppVersion}";
        Label(Left, baseline, Fit(source, ReportFont.Regular, SmallSize, ContentWidth - pageWidth - 18), ReportFont.Regular, SmallSize, Dim);
    }

    // ---------------------------------------------------------------- text

    /// <summary>The width of a text on one line.</summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <returns>The width in points.</returns>
    private double Width(string text, ReportFont font, double size) => text.Length == 0 ? 0 : _measure.Width(text, font, size);

    /// <summary>Puts a line of text on the current page, starting at a left edge.</summary>
    /// <param name="x">The left edge.</param>
    /// <param name="baseline">The baseline.</param>
    /// <param name="text">The text; nothing is added for an empty one.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="color">The color as 0xRRGGBB.</param>
    private void Label(double x, double baseline, string text, ReportFont font, double size, uint color)
    {
        if (text.Length > 0)
        {
            _page.Add(new ReportLabel(x, baseline, text, font, size, color));
        }
    }

    /// <summary>Puts a line of text on the current page, ending at a right edge.</summary>
    /// <param name="right">The right edge.</param>
    /// <param name="baseline">The baseline.</param>
    /// <param name="text">The text.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="color">The color as 0xRRGGBB.</param>
    private void LabelRight(double right, double baseline, string text, ReportFont font, double size, uint color) =>
        Label(right - Width(text, font, size), baseline, text, font, size, color);

    /// <summary>Shortens a text to a width with one ellipsis in its middle, so both ends of a path stay readable.</summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="width">The width it must fit in.</param>
    /// <returns>The text itself when it fits, otherwise the shortened one.</returns>
    private string Fit(string text, ReportFont font, double size, double width) =>
        MiddleEllipsis.Shorten(text, candidate => Width(candidate, font, size) <= width);

    /// <summary>Breaks a text into lines no wider than a width. Lines break at spaces; a word that is too wide on its own, such as
    /// a long path, breaks after a backslash where it can and between any two characters where it cannot.</summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="width">The widest a line may be.</param>
    /// <returns>The lines, at least one; a single empty line for an empty text.</returns>
    private List<string> Wrap(string text, ReportFont font, double size, double width)
    {
        var lines = new List<string>();
        string line = string.Empty;
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = line.Length == 0 ? word : line + " " + word;
            if (Width(candidate, font, size) <= width)
            {
                line = candidate;
                continue;
            }

            if (line.Length > 0)
            {
                lines.Add(line);
            }

            line = word;
            while (Width(line, font, size) > width && line.Length > 1)
            {
                int cut = BreakPoint(line, font, size, width);
                lines.Add(line[..cut]);
                line = line[cut..];
            }
        }

        lines.Add(line);
        return lines;
    }

    /// <summary>Where to break a word that is wider than a line.</summary>
    /// <param name="word">The word, wider than <paramref name="width"/>.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="width">The widest a line may be.</param>
    /// <returns>How many characters stay on the line, at least 1: up to the last backslash that fits, or as many characters as fit.</returns>
    private int BreakPoint(string word, ReportFont font, double size, double width)
    {
        int fits = 1;
        while (fits < word.Length - 1 && Width(word[..(fits + 1)], font, size) <= width)
        {
            fits++;
        }

        // A surrogate pair must stay whole.
        if (fits > 1 && char.IsHighSurrogate(word[fits - 1]))
        {
            fits--;
        }

        int slash = word.LastIndexOf('\\', fits - 1);
        return slash > 0 ? slash + 1 : fits;
    }

    /// <summary>Sets a paragraph at the cursor and moves the cursor below it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <param name="width">The widest a line may be.</param>
    /// <param name="lineHeight">The distance from one baseline to the next.</param>
    private void Paragraph(string text, ReportFont font, double size, uint color, double width, double lineHeight)
    {
        foreach (string line in Wrap(text, font, size, width))
        {
            Label(Left, _y + (lineHeight + size * CapHeight) / 2, line, font, size, color);
            _y += lineHeight;
        }
    }

    /// <summary>Starts a section: makes sure the heading is not left alone at the foot of a page, then sets the heading and an
    /// optional sentence under it.</summary>
    /// <param name="title">The heading.</param>
    /// <param name="intro">The sentence under the heading; null or empty for none.</param>
    /// <param name="keep">The height of what must stay on the heading's page: usually the table's head and its first rows.</param>
    private void Section(string title, string? intro, double keep)
    {
        double introHeight = string.IsNullOrEmpty(intro) ? 0 : Wrap(intro, ReportFont.Regular, BodySize, ContentWidth).Count * LineHeight + 6;
        bool fresh = _y <= Margin + HeadHeight;
        double gap = fresh ? 6 : SectionGap;
        if (Need(gap + 20 + introHeight + keep))
        {
            gap = 6;
        }

        _y += gap;
        Label(Left, _y + HeadingSize * CapHeight + 2, title, ReportFont.Bold, HeadingSize, Ink);
        _y += 22;
        if (!string.IsNullOrEmpty(intro))
        {
            Paragraph(intro, ReportFont.Regular, BodySize, Ink, ContentWidth, LineHeight);
            _y += 6;
        }
    }

    /// <summary>A bar that shows a share of its track.</summary>
    /// <param name="x">The track's left edge.</param>
    /// <param name="y">The track's top.</param>
    /// <param name="width">The track's width.</param>
    /// <param name="height">The bar's height.</param>
    /// <param name="share">The filled part, 0 to 1.</param>
    /// <param name="color">The fill as 0xRRGGBB.</param>
    private void Bar(double x, double y, double width, double height, double share, uint color)
    {
        _page.Add(new ReportBox(x, y, width, height, Track));
        double filled = width * Math.Clamp(share, 0, 1);
        if (filled > 0)
        {
            // A share too small to see still gets a sliver, so "something" never reads as "nothing".
            _page.Add(new ReportBox(x, y, Math.Max(filled, 0.75), height, color));
        }
    }
}
