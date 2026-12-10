namespace SpaceSharp.Services;

/// <summary>The report's content pages: the answer, then one method per section.</summary>
public sealed partial class DriveReportLayout
{
    private const double MapHeight = 185;

    /// <summary>The top of the first page: the headline, the lead, the drive's fill and the four figures.</summary>
    private void Answer()
    {
        const double headlineSize = 30;
        const double headlineLine = 35;
        _y += 14;
        foreach (string line in Wrap(_report.Headline, ReportFont.Bold, headlineSize, ContentWidth))
        {
            Label(Left, _y + (headlineLine + headlineSize * CapHeight) / 2, line, ReportFont.Bold, headlineSize, Ink);
            _y += headlineLine;
        }

        _y += 8;
        Paragraph(_report.Lead, ReportFont.Regular, 12, Ink, Math.Min(ContentWidth, 450), 18);
        _y += 16;

        if (_report.FullShare is { } full && _report.DriveTotal is { } total && _report.DriveFree is { } free)
        {
            Gauge(full, total, free);
        }

        Figures();
    }

    /// <summary>The drive's fill as one framed bar, with used on its left and free on its right.</summary>
    /// <param name="full">The used part of the drive, 0 to 1.</param>
    /// <param name="total">The drive's capacity in bytes.</param>
    /// <param name="free">The drive's free bytes.</param>
    private void Gauge(double full, long total, long free)
    {
        const double height = 15;
        const double frame = 0.75;
        _page.Add(new ReportBox(Left, _y, ContentWidth, height, Ink));
        _page.Add(new ReportBox(Left + frame, _y + frame, ContentWidth - 2 * frame, height - 2 * frame, Track));
        double filled = (ContentWidth - 2 * frame) * full;
        if (filled > 0)
        {
            _page.Add(new ReportBox(Left + frame, _y + frame, filled, height - 2 * frame, Amber));
            _page.Add(new ReportBox(Left + frame + filled - frame, _y, frame, height, Ink));
        }

        _y += height + 5;
        double baseline = _y + 9;
        string used = DriveReportText.Size(Math.Max(0, total - free));
        Label(Left, baseline, used, ReportFont.Bold, SmallSize, Ink);
        Label(Left + Width(used + " ", ReportFont.Bold, SmallSize), baseline, "used", ReportFont.Regular, SmallSize, Ink);
        string rest = $"{DriveReportText.Size(free)} free of {DriveReportText.Size(total)}" + (_report.FileSystem.Length > 0 ? "  ·  " + _report.FileSystem : string.Empty);
        LabelRight(Right, baseline, rest, ReportFont.Regular, SmallSize, Ink);
        _y += 14 + 16;
    }

    /// <summary>The large figures, side by side, each behind a short rule.</summary>
    private void Figures()
    {
        if (_report.Figures.Count == 0)
        {
            return;
        }

        const double height = 34;
        double column = ContentWidth / 4;
        for (int index = 0; index < _report.Figures.Count && index < 4; index++)
        {
            ReportFigure figure = _report.Figures[index];
            double x = Left + index * column;
            _page.Add(new ReportBox(x, _y, 1.5, height, Ink));
            Label(x + 8, _y + 13, Fit(figure.Value, ReportFont.Bold, 15, column - 14), ReportFont.Bold, 15, Ink);
            Label(x + 8, _y + 29, Fit(figure.Label, ReportFont.Regular, SmallSize, column - 14), ReportFont.Regular, SmallSize, Dim);
        }

        _y += height;
    }

    /// <summary>Where the space is: the map, then the largest items directly under the root.</summary>
    private void Items()
    {
        if (_report.Items.Count == 0)
        {
            Section("Where the space is", "Nothing was found here.", 0);
            return;
        }

        bool hasMap = _report.Map.Count > 0;
        Section("Where the space is", null, hasMap ? MapHeight + 10 : TableHeadHeight + 3 * PlainRowHeight);
        if (hasMap)
        {
            Map(Left, _y, ContentWidth, MapHeight);
            _y += MapHeight + 10;
        }

        Column name = new("Largest items", 170);
        Column size = new("Size", 62, true);
        Column share = new("Share", 44, true);
        Column files = new("Files", 66, true);
        Column bar = new(string.Empty, ContentWidth - name.Width - size.Width - share.Width - files.Width);
        Column[] columns = { name, bar, size, share, files };
        Table(columns, _report.Items.Select(row => (IReadOnlyList<Cell>)new[]
        {
            One(row.Name, name, ReportFont.SemiBold),
            ScaledBar(row, _report.Items),
            One(DriveReportText.Size(row.Bytes), size),
            One(DriveReportText.Percent(row.Share), share, ReportFont.Regular, Dim),
            One(DriveReportText.Count(row.Files), files, ReportFont.Regular, Dim)
        }).ToList());

        if (_report.Unreadable)
        {
            Need(LineHeight + 6);
            _y += 6;
            Paragraph("Some folders could not be read, so the real figures are a little higher.", ReportFont.Regular, SmallSize, Dim, ContentWidth, LineHeight);
        }
    }

    /// <summary>What the scan is made of: file types on the left, extensions on the right.</summary>
    private void Types()
    {
        if (_report.Types.Count == 0)
        {
            return;
        }

        const double between = 24;
        double half = (ContentWidth - between) / 2;
        int rows = Math.Max(_report.Types.Count, _report.Extensions.Count);
        Section("What it is made of", "File types on the left, the largest extensions on the right.", TableHeadHeight + rows * PlainRowHeight);

        Column type = new("Type", 96);
        Column typeSize = new("Size", 56, true);
        Column typeShare = new("Share", 38, true);
        Column typeBar = new(string.Empty, half - type.Width - typeSize.Width - typeShare.Width);
        double typesEnd = TableAt(Left, _y, new[] { type, typeBar, typeSize, typeShare }, _report.Types.Select(row => (IReadOnlyList<Cell>)new[]
        {
            One(row.Name, type, ReportFont.SemiBold),
            ScaledBar(row, _report.Types),
            One(DriveReportText.Size(row.Bytes), typeSize),
            One(DriveReportText.Percent(row.Share), typeShare, ReportFont.Regular, Dim)
        }).ToList());

        double extensionsEnd = _y;
        if (_report.Extensions.Count > 0)
        {
            Column extension = new("Extension", 82);
            Column extensionSize = new("Size", 56, true);
            Column extensionFiles = new("Files", 54, true);
            Column extensionBar = new(string.Empty, half - extension.Width - extensionSize.Width - extensionFiles.Width);
            extensionsEnd = TableAt(Left + half + between, _y, new[] { extension, extensionBar, extensionSize, extensionFiles }, _report.Extensions.Select(row => (IReadOnlyList<Cell>)new[]
            {
                One(row.Name, extension, ReportFont.SemiBold),
                ScaledBar(row, _report.Extensions),
                One(DriveReportText.Size(row.Bytes), extensionSize),
                One(DriveReportText.Count(row.Files), extensionFiles, ReportFont.Regular, Dim)
            }).ToList());
        }

        _y = Math.Max(typesEnd, extensionsEnd);
    }

    /// <summary>How old the files are, by when they were last changed.</summary>
    private void Ages()
    {
        if (_report.Ages.Count == 0 || _report.Ages.All(row => row.Files == 0))
        {
            return;
        }

        Section("How old it is", "By when the files were last changed.", TableHeadHeight + _report.Ages.Count * PlainRowHeight);
        Column name = new("Last changed", 130);
        Column size = new("Size", 62, true);
        Column share = new("Share", 44, true);
        Column files = new("Files", 66, true);
        Column bar = new(string.Empty, ContentWidth - name.Width - size.Width - share.Width - files.Width);
        Table(new[] { name, bar, size, share, files }, _report.Ages.Select(row => (IReadOnlyList<Cell>)new[]
        {
            One(row.Name, name, ReportFont.SemiBold),
            ScaledBar(row, _report.Ages),
            One(DriveReportText.Size(row.Bytes), size),
            One(DriveReportText.Percent(row.Share), share, ReportFont.Regular, Dim),
            One(DriveReportText.Count(row.Files), files, ReportFont.Regular, Dim)
        }).ToList());
    }

    /// <summary>The largest files, each with the folder it is in.</summary>
    private void LargestFiles()
    {
        if (_report.LargestFiles.Count == 0)
        {
            return;
        }

        Column changed = new("Last changed", 84, true);
        Column size = new("Size", 66, true);
        Column name = new("File", ContentWidth - changed.Width - size.Width);
        double firstRows = TableHeadHeight + 3 * (PlainRowHeight + UnderLineHeight);
        Section("Largest files", null, firstRows);
        Table(new[] { name, changed, size }, _report.LargestFiles.Select(file => (IReadOnlyList<Cell>)new[]
        {
            new Cell(
                new[] { Fit(file.Name, ReportFont.SemiBold, BodySize, name.TextWidth) },
                ReportFont.SemiBold,
                Ink,
                new[] { Fit(file.Folder.Length > 0 ? file.Folder : _report.RootPath, ReportFont.Regular, SmallSize, name.TextWidth) }),
            One(file.Modified is { } modified ? DriveReportText.ShortDay(modified) : string.Empty, changed, ReportFont.Regular, Dim),
            One(DriveReportText.Size(file.Bytes), size)
        }).ToList());
    }

    /// <summary>What could be cleared: the places, why each is there, and the drive before and after.</summary>
    private void Cleanup()
    {
        if (_report.Cleanup.Count == 0)
        {
            Section("What could be cleared", "Nothing stands out as usually safe to clear.", 0);
            return;
        }

        string intro = _report.ClearableBytes > 0
            ? $"{DriveReportText.Size(_report.ClearableBytes)} is in places that are usually safe to clear."
            : "None of these places is counted as safe to clear; they are listed so the space is explained.";
        if (_report.ClearableBytes > 0 && _report.FullShare is { } now && _report.FullShareAfterClearing is { } after)
        {
            intro += $" Clearing them would take the drive from {DriveReportText.Percent(now)} to {DriveReportText.Percent(after)} full.";
        }

        Column what = new("What", 150);
        Column size = new("Size", 66, true);
        Column why = new("Why it is there", ContentWidth - what.Width - size.Width);
        Column[] columns = { what, why, size };
        var rows = new List<IReadOnlyList<Cell>>();
        foreach (ReportCleanup line in _report.Cleanup)
        {
            // The total closes the lines it adds up; what follows it is explained, not counted.
            if (line.Kind != ReportCleanupKind.Clearable && rows.Count > 0 && rows.Count == _report.Cleanup.Count(counted => counted.Kind == ReportCleanupKind.Clearable))
            {
                rows.Add(new[] { One("Usually safe to clear", what, ReportFont.Bold), Blank, One(DriveReportText.Size(_report.ClearableBytes), size, ReportFont.Bold) });
            }

            rows.Add(new[]
            {
                Wrapped(line.Title, what, ReportFont.SemiBold),
                Wrapped(line.Why, why),
                One(DriveReportText.Size(line.Bytes), size, ReportFont.Regular, line.Kind == ReportCleanupKind.Clearable ? Ink : Dim)
            });
        }
        if (_report.ClearableBytes > 0 && _report.Cleanup.All(line => line.Kind == ReportCleanupKind.Clearable))
        {
            rows.Add(new[] { One("Usually safe to clear", what, ReportFont.Bold), Blank, One(DriveReportText.Size(_report.ClearableBytes), size, ReportFont.Bold) });
        }

        Section("What could be cleared", intro, TableHeadHeight + 2 * PlainRowHeight);
        Table(columns, rows);

        if (_report.ClearableBytes > 0 && _report.FullShare is { } fullNow && _report.FullShareAfterClearing is { } fullAfter)
        {
            Need(2 * 16 + 10);
            _y += 10;
            FillLine("Now", fullNow);
            FillLine("After", fullAfter);
        }
    }

    /// <summary>One line of the before-and-after pair: a word, the drive's fill as a bar, and the percentage.</summary>
    /// <param name="word">"Now" or "After".</param>
    /// <param name="full">The used part of the drive, 0 to 1.</param>
    private void FillLine(string word, double full)
    {
        const double wordWidth = 44;
        const double textWidth = 60;
        double baseline = _y + (16 + SmallSize * CapHeight) / 2;
        Label(Left, baseline, word, ReportFont.Regular, SmallSize, Ink);
        Bar(Left + wordWidth, _y + (16 - BarHeight) / 2, ContentWidth - wordWidth - textWidth, BarHeight, full, Amber);
        LabelRight(Right, baseline, DriveReportText.Percent(full) + " full", ReportFont.Regular, SmallSize, Ink);
        _y += 16;
    }

    /// <summary>What changed since the compared scan; nothing without one.</summary>
    private void Changes()
    {
        if (_report.Changes is not { } changes)
        {
            return;
        }

        string day = DriveReportText.Day(changes.Compared);
        string sentence = changes.Net > 0 ? $"Compared with the scan from {day}, it holds {DriveReportText.Size(changes.Net)} more."
            : changes.Net < 0 ? $"Compared with the scan from {day}, it holds {DriveReportText.Size(-changes.Net)} less."
            : $"Compared with the scan from {day}, it holds the same amount.";
        if (changes.Grew > 0 || changes.Shrank > 0)
        {
            sentence += $" {DriveReportText.Size(changes.Grew)} was added and {DriveReportText.Size(changes.Shrank)} went away.";
        }

        Section("Since the last scan", sentence, changes.Rows.Count == 0 ? 0 : TableHeadHeight + 2 * PlainRowHeight);
        if (changes.Rows.Count == 0)
        {
            return;
        }

        Column what = new("What happened", 160);
        Column change = new("Change", 70, true);
        Column where = new("Where", ContentWidth - what.Width - change.Width);
        Table(new[] { where, what, change }, changes.Rows.Select(row => (IReadOnlyList<Cell>)new[]
        {
            Wrapped(row.Path, where, ReportFont.SemiBold),
            Wrapped(row.Detail, what),
            One(DriveReportText.Signed(row.Change), change)
        }).ToList());
    }

    /// <summary>The user's notes: the tag, what it is on, and the words.</summary>
    private void Notes()
    {
        if (_report.Notes.Count == 0)
        {
            return;
        }

        Column tag = new("Tag", 62);
        Column on = new("On", 190);
        Column text = new("Note", ContentWidth - tag.Width - on.Width);
        Section("Notes", null, TableHeadHeight + 2 * PlainRowHeight);
        Table(new[] { tag, on, text }, _report.Notes.Select(note => (IReadOnlyList<Cell>)new[]
        {
            One(note.Tag, tag, ReportFont.Bold),
            new Cell(
                Wrap(note.Path, ReportFont.SemiBold, BodySize, on.TextWidth),
                ReportFont.SemiBold,
                Ink,
                new[] { note.Bytes is { } bytes ? DriveReportText.Size(bytes) : "not in this scan" }),
            Wrapped(note.Text, text)
        }).ToList());

        if (_report.NotesLeftOut > 0)
        {
            Need(LineHeight + 6);
            _y += 6;
            Paragraph($"And {DriveReportText.Counted(_report.NotesLeftOut, "more note", "more notes")}.", ReportFont.Regular, SmallSize, Dim, ContentWidth, LineHeight);
        }
    }
}
