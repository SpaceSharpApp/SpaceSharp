using System.Globalization;
using SpaceSharp.Models;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>Gathers what a drive report says from a scanned tree: the figures the Statistics, Insights and Changes views already
/// work out, picked and worded for a reader who was not at the PC. Everything is computed here so the page layout only places
/// text.</summary>
public static class DriveReportBuilder
{
    /// <summary>How many items directly under the root get a line of their own.</summary>
    public const int MostItems = 8;
    /// <summary>How many file types get a line of their own.</summary>
    public const int MostTypes = 8;
    /// <summary>How many extensions are listed.</summary>
    public const int MostExtensions = 8;
    /// <summary>How many of the largest files are listed.</summary>
    public const int MostFiles = 15;
    /// <summary>How many notes are listed.</summary>
    public const int MostNotes = 20;

    /// <summary>How many boxes the map has at its top level, the folded one not counted.</summary>
    private const int MapItems = 12;
    /// <summary>How many boxes a folder on the map has inside it, the folded one not counted.</summary>
    private const int MapChildren = 8;
    /// <summary>A top-level box under this share of the scan is folded with the other small ones.</summary>
    private const double MapItemShare = 0.012;
    /// <summary>A box inside a folder under this share of the folder is folded with the other small ones.</summary>
    private const double MapChildShare = 0.05;
    /// <summary>A folder under this share of the scan is drawn as one box, without its contents.</summary>
    private const double MapOpenShare = 0.06;
    /// <summary>How many changes are listed on each side, grown and shrunk.</summary>
    private const int MostChanges = 4;

    /// <summary>Builds the report.</summary>
    /// <param name="source">The scan and what is known around it.</param>
    /// <param name="zone">The time zone dates are written in; null for the PC's own.</param>
    /// <returns>The report, with every section filled whether or not it will be printed.</returns>
    public static DriveReport Build(ReportSource source, TimeZoneInfo? zone = null)
    {
        TimeZoneInfo local = zone ?? TimeZoneInfo.Local;
        FsNode root = source.Root;
        SizeMeasure measure = source.Measure;
        var items = root.Children.Where(child => child.IsReal).OrderByDescending(child => child.SizeFor(measure)).ToList();
        long bytes = items.Sum(child => child.SizeFor(measure));
        var statistics = StatisticsReport.Compute(root, measure, source.NowUtc, source.Comparison, MostExtensions);
        string rootPath = root.FullPath;
        bool isDrive = IsDriveRoot(rootPath);
        ReportDrive? drive = isDrive ? source.Drive : null;
        string title = TitleOf(rootPath, isDrive, source.Drive?.Label);

        // The places counted in the total come first, so the lines that are only explained sit together under them.
        var cleanup = DriveInsights.Cleanup(root, measure, source.NowUtc).Select(CleanupLine)
            .OrderBy(line => line.Kind == ReportCleanupKind.Clearable ? 0 : 1)
            .ThenByDescending(line => line.Bytes)
            .ToList();
        long clearable = cleanup.Where(line => line.Kind == ReportCleanupKind.Clearable).Sum(line => line.Bytes);
        ReportChanges? changes = ChangesOf(source, local);
        List<ReportRow> itemRows = ItemRows(items, measure, bytes);
        var notes = source.Notes.Take(MostNotes).ToList();

        return new DriveReport
        {
            Title = title,
            IsDrive = isDrive,
            RootPath = rootPath,
            Scanned = ToLocal(source.ScannedUtc, local),
            Method = source.Method.StartsWith("MFT", StringComparison.OrdinalIgnoreCase) ? "file table" : "folder walk",
            AppVersion = AppInfo.Version,
            Bytes = bytes,
            Files = statistics.Files,
            Folders = statistics.Folders,
            DriveTotal = drive?.Total,
            DriveFree = drive?.Free,
            FileSystem = drive?.Format ?? string.Empty,
            Unreadable = root.AccessDenied,
            Headline = Headline(title, bytes, drive),
            Lead = Lead(statistics, bytes, drive, itemRows.Count > 0 && items.Count > 0 ? itemRows[0] : null, clearable),
            Figures = Figures(statistics, measure, changes),
            Map = MapOf(items, measure, bytes),
            Items = itemRows,
            Types = TypeRows(statistics),
            Extensions = statistics.Extensions
                .Select(extension => new ReportRow(ExtensionName(extension.Extension), extension.Bytes, Share(extension.Bytes, statistics.Bytes), extension.Files))
                .ToList(),
            Ages = statistics.Ages.Select(age => new ReportRow(AgeName(age.Age), age.Bytes, Share(age.Bytes, statistics.Bytes), age.Files)).ToList(),
            LargestFiles = LargestFiles(root, measure, local),
            Cleanup = cleanup,
            ClearableBytes = clearable,
            Changes = changes,
            Notes = notes.Select(note => NoteLine(note, root, measure)).ToList(),
            NotesLeftOut = source.Notes.Count - notes.Count
        };
    }

    /// <summary>Whether a path is a drive's root, by its text alone.</summary>
    /// <param name="path">A full path.</param>
    /// <returns>True for "C:" and "C:\", whatever the letter.</returns>
    public static bool IsDriveRoot(string path)
    {
        string trimmed = path.TrimEnd('\\', '/');
        return trimmed.Length == 2 && trimmed[1] == ':' && char.IsAsciiLetter(trimmed[0]);
    }

    /// <summary>What the report calls the scanned place.</summary>
    /// <param name="rootPath">The scanned path.</param>
    /// <param name="isDrive">Whether the path is a drive's root.</param>
    /// <param name="label">The drive's volume label; null or empty when there is none.</param>
    /// <returns>"Local Disk (C:)" or "Drive C:" for a drive; a folder's own name, or the whole path when it has none.</returns>
    private static string TitleOf(string rootPath, bool isDrive, string? label)
    {
        string trimmed = rootPath.TrimEnd('\\', '/');
        if (isDrive)
        {
            return string.IsNullOrWhiteSpace(label) ? "Drive " + trimmed.ToUpperInvariant() : $"{label.Trim()} ({trimmed.ToUpperInvariant()})";
        }

        int cut = trimmed.LastIndexOfAny(new[] { '\\', '/' });
        string name = cut >= 0 ? trimmed[(cut + 1)..] : trimmed;
        return name.Length > 0 ? name : rootPath;
    }

    /// <summary>The sentence the report opens with.</summary>
    /// <param name="title">What the scanned place is called.</param>
    /// <param name="bytes">What the scan holds.</param>
    /// <param name="drive">The drive, when the scan is of a whole drive whose size is known.</param>
    /// <returns>How full the drive is, or how much the folder holds.</returns>
    private static string Headline(string title, long bytes, ReportDrive? drive)
    {
        if (drive is { Total: > 0 })
        {
            double full = Math.Clamp(1 - (double)drive.Free / drive.Total, 0, 1);
            return $"{title} is {DriveReportText.Percent(full)} full.";
        }

        return $"{title} holds {DriveReportText.Size(bytes)}.";
    }

    /// <summary>The sentences under the headline: the totals, where most of it is, and what could be cleared.</summary>
    /// <param name="statistics">The scan's counts.</param>
    /// <param name="bytes">What the scan holds.</param>
    /// <param name="drive">The drive, when the scan is of a whole drive whose size is known.</param>
    /// <param name="largest">The largest item directly under the root; null for an empty scan.</param>
    /// <param name="clearable">The bytes in places that are usually safe to clear.</param>
    /// <returns>One to three sentences, separated by spaces.</returns>
    private static string Lead(StatisticsReport statistics, long bytes, ReportDrive? drive, ReportRow? largest, long clearable)
    {
        var sentences = new List<string>();
        if (drive is { Total: > 0 })
        {
            long used = Math.Max(0, drive.Total - drive.Free);
            sentences.Add($"{DriveReportText.Size(used)} of {DriveReportText.Size(drive.Total)} is in use and {DriveReportText.Size(drive.Free)} is free.");
        }
        else
        {
            sentences.Add($"It has {DriveReportText.Counted(statistics.Files, "file", "files")} in {DriveReportText.Counted(statistics.Folders, "folder", "folders")}.");
        }

        if (largest is not null && bytes > 0)
        {
            string? where = largest.Share >= 0.75 ? "Most of it is in"
                : largest.Share >= 0.5 ? "More than half of it is in"
                : largest.Share >= 0.4 ? "Almost half of it is in"
                : null;
            if (where is not null)
            {
                sentences.Add($"{where} {largest.Name}.");
            }
            else if (largest.Share >= 0.15)
            {
                sentences.Add($"The largest part, {DriveReportText.Percent(largest.Share)}, is in {largest.Name}.");
            }
        }

        if (clearable >= DriveInsights.MinSuggestionBytes)
        {
            sentences.Add($"About {DriveReportText.Size(clearable)} is in places that are usually safe to clear.");
        }

        return string.Join(" ", sentences);
    }

    /// <summary>The four figures on the opening page.</summary>
    /// <param name="statistics">The scan's counts.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="changes">The change since the compared scan; null without one.</param>
    /// <returns>Files, folders, the largest file, and the change since the older scan or else the number of extensions.</returns>
    private static List<ReportFigure> Figures(StatisticsReport statistics, SizeMeasure measure, ReportChanges? changes)
    {
        var figures = new List<ReportFigure>
        {
            new(DriveReportText.Count(statistics.Files), statistics.Files == 1 ? "file" : "files"),
            new(DriveReportText.Count(statistics.Folders), statistics.Folders == 1 ? "folder" : "folders")
        };
        if (statistics.Largest is { } largest)
        {
            figures.Add(new ReportFigure(DriveReportText.Size(largest.SizeFor(measure)), "largest file"));
        }

        figures.Add(changes is not null
            ? new ReportFigure(DriveReportText.Signed(changes.Net), "since " + DriveReportText.ShortDay(changes.Compared))
            : new ReportFigure(DriveReportText.Count(statistics.ExtensionCount), statistics.ExtensionCount == 1 ? "file extension" : "file extensions"));
        return figures;
    }

    /// <summary>The lines for the items directly under the root.</summary>
    /// <param name="items">The real items under the root, largest first.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="bytes">What the scan holds, for the shares.</param>
    /// <returns>The largest <see cref="MostItems"/>, then one line for the rest when there are more.</returns>
    private static List<ReportRow> ItemRows(List<FsNode> items, SizeMeasure measure, long bytes)
    {
        var rows = items.Take(MostItems)
            .Select(item => new ReportRow(item.Name, item.SizeFor(measure), Share(item.SizeFor(measure), bytes), item.FileCount))
            .ToList();
        if (items.Count > MostItems)
        {
            var rest = items.Skip(MostItems).ToList();
            long restBytes = rest.Sum(item => item.SizeFor(measure));
            rows.Add(new ReportRow(DriveReportText.Counted(rest.Count, "smaller item", "smaller items"), restBytes, Share(restBytes, bytes), rest.Sum(item => item.FileCount)));
        }

        return rows;
    }

    /// <summary>The lines for the file types.</summary>
    /// <param name="statistics">The scan's counts.</param>
    /// <returns>The largest <see cref="MostTypes"/> types, then one line for the rest when there are more.</returns>
    private static List<ReportRow> TypeRows(StatisticsReport statistics)
    {
        var rows = statistics.Kinds.Take(MostTypes)
            .Select(kind => new ReportRow(CategoryName(kind.Category), kind.Bytes, Share(kind.Bytes, statistics.Bytes), kind.Files))
            .ToList();
        if (statistics.Kinds.Count > MostTypes)
        {
            var rest = statistics.Kinds.Skip(MostTypes).ToList();
            long restBytes = rest.Sum(kind => kind.Bytes);
            rows.Add(new ReportRow("Everything else", restBytes, Share(restBytes, statistics.Bytes), rest.Sum(kind => kind.Files)));
        }

        return rows;
    }

    /// <summary>The largest files of the scan.</summary>
    /// <param name="root">The scan root.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="zone">The time zone the dates are written in.</param>
    /// <returns>At most <see cref="MostFiles"/> files, largest first; files of no size are left out.</returns>
    private static List<ReportFile> LargestFiles(FsNode root, SizeMeasure measure, TimeZoneInfo zone)
    {
        // A heap of the largest so far, smallest on top: one pass, and no sort of a million files.
        var largest = new PriorityQueue<FsNode, long>();
        foreach (FsNode file in root.DescendantFiles())
        {
            long size = file.SizeFor(measure);
            if (size <= 0)
            {
                continue;
            }

            if (largest.Count < MostFiles)
            {
                largest.Enqueue(file, size);
            }
            else if (largest.TryPeek(out _, out long smallest) && size > smallest)
            {
                largest.DequeueEnqueue(file, size);
            }
        }

        var files = new List<FsNode>(largest.Count);
        while (largest.TryDequeue(out FsNode? file, out _))
        {
            files.Add(file);
        }

        return files
            .OrderByDescending(file => file.SizeFor(measure))
            .ThenBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .Select(file => new ReportFile(
                file.Name,
                file.Parent is null ? string.Empty : InspectSummary.RelativeName(root, file.Parent),
                file.SizeFor(measure),
                file.LastWriteUtc > DateTime.MinValue ? ToLocal(file.LastWriteUtc, zone) : null))
            .ToList();
    }

    /// <summary>The map's boxes.</summary>
    /// <param name="items">The real items under the root, largest first.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="bytes">What the scan holds.</param>
    /// <returns>The largest items with their own largest items inside, the small ones at each level folded into one box.</returns>
    private static List<ReportMapItem> MapOf(List<FsNode> items, SizeMeasure measure, long bytes)
    {
        if (bytes <= 0)
        {
            return new List<ReportMapItem>();
        }

        return Fold(items, measure, bytes, MapItems, MapItemShare, item =>
        {
            if (!item.IsDirectory || Share(item.SizeFor(measure), bytes) < MapOpenShare)
            {
                return Array.Empty<ReportMapItem>();
            }

            // "Users" holding only "User" says nothing; the boxes show what is inside the folder that has the contents.
            FsNode folder = Unwrapped(item, measure);
            var children = folder.Children.Where(child => child.IsReal).OrderByDescending(child => child.SizeFor(measure)).ToList();
            return Fold(children, measure, folder.SizeFor(measure), MapChildren, MapChildShare, _ => Array.Empty<ReportMapItem>());
        });
    }

    /// <summary>Follows a folder down while it is only a wrapper around one other folder.</summary>
    /// <param name="folder">The folder to start from.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <returns>The first folder on the way down whose space is not almost all in a single subfolder; the folder itself when it is no wrapper.</returns>
    private static FsNode Unwrapped(FsNode folder, SizeMeasure measure)
    {
        const double wrapper = 0.9;
        const int deepest = 6;
        FsNode current = folder;
        for (int level = 0; level < deepest; level++)
        {
            long size = current.SizeFor(measure);
            FsNode? only = current.Children.FirstOrDefault(child => child.IsDirectory && size > 0 && child.SizeFor(measure) >= size * wrapper);
            if (only is null)
            {
                break;
            }

            current = only;
        }

        return current;
    }

    /// <summary>Turns one folder's items into boxes, folding the small ones together.</summary>
    /// <param name="items">The items, largest first.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="whole">The bytes the shares are taken of.</param>
    /// <param name="most">How many items get a box of their own.</param>
    /// <param name="least">An item under this share of <paramref name="whole"/> is folded.</param>
    /// <param name="inside">Gives the boxes inside an item that keeps its own box.</param>
    /// <returns>The boxes, largest first, the folded one last when anything was folded and has a size.</returns>
    private static List<ReportMapItem> Fold(
        List<FsNode> items, SizeMeasure measure, long whole, int most, double least, Func<FsNode, IReadOnlyList<ReportMapItem>> inside)
    {
        var boxes = new List<ReportMapItem>();
        long folded = 0;
        int foldedCount = 0;
        foreach (FsNode item in items)
        {
            long size = item.SizeFor(measure);
            if (boxes.Count < most && Share(size, whole) >= least)
            {
                boxes.Add(new ReportMapItem(item.Name, size, inside(item)));
            }
            else
            {
                folded += size;
                foldedCount++;
            }
        }

        if (folded > 0)
        {
            boxes.Add(new ReportMapItem(DriveReportText.Count(foldedCount) + " more", folded, Array.Empty<ReportMapItem>()));
        }

        return boxes;
    }

    /// <summary>One cleanup suggestion as a line of the report.</summary>
    /// <param name="suggestion">A suggestion from <see cref="DriveInsights.Cleanup"/>.</param>
    /// <returns>The line, with its title in English whatever language the app is in.</returns>
    private static ReportCleanup CleanupLine(CleanupSuggestion suggestion)
    {
        string title = Strings.Manager.GetString("Cleanup_" + suggestion.Key, CultureInfo.InvariantCulture) ?? suggestion.Key;
        ReportCleanupKind kind = suggestion.Action switch
        {
            CleanupAction.Explain => ReportCleanupKind.Managed,
            CleanupAction.Review => ReportCleanupKind.Review,
            _ => ReportCleanupKind.Clearable
        };
        return new ReportCleanup(title, CleanupReason(suggestion.Key), suggestion.Bytes, kind);
    }

    /// <summary>Why a cleanup place is there and what clearing it means, in one sentence.</summary>
    /// <param name="key">One of <see cref="DriveInsights.SuggestionKeys"/>.</param>
    /// <returns>The sentence; empty for a key this report does not know.</returns>
    private static string CleanupReason(string key) => key switch
    {
        "WindowsOld" => "The previous Windows, kept after an upgrade. Not needed once the new one runs well.",
        "RecycleBin" => "Already deleted, but not yet emptied.",
        "SystemFiles" => "Paging and hibernation files. Windows manages them, so they are not counted.",
        "Temp" => "Left behind by Windows and programs.",
        "PackageCaches" => "Developer package caches. They are downloaded again when needed.",
        "BrowserCaches" => "Saved copies of web pages. They build up again as you browse.",
        "ShaderCaches" => "Rebuilt by games and drivers on the next launch.",
        "WindowsUpdate" => "Installers that Windows Update has already applied.",
        "OldDownloads" => "Your own files, untouched for a year. Worth a look, but not counted.",
        _ => string.Empty
    };

    /// <summary>The change since the compared scan.</summary>
    /// <param name="source">The scan and its comparison.</param>
    /// <param name="zone">The time zone the date is written in.</param>
    /// <returns>The totals and the few items that explain them; null when the scan is not compared with an older one.</returns>
    private static ReportChanges? ChangesOf(ReportSource source, TimeZoneInfo zone)
    {
        if (!source.Root.HasBaseline || source.ComparedUtc is not { } comparedUtc)
        {
            return null;
        }

        ChangeSummary summary = ChangeDigest.Summarize(source.Root, source.Measure, source.Comparison, MostChanges);
        var rows = summary.Grew.Concat(summary.Shrank)
            .Select(driver => new ReportChange(ChangePath(source.Root, driver), ChangeDetail(driver), driver.Change))
            .ToList();
        return new ReportChanges(ToLocal(comparedUtc, zone), summary.Totals.Grew, summary.Totals.Shrank, rows);
    }

    /// <summary>Where a change happened, below the scan root.</summary>
    /// <param name="root">The scan root.</param>
    /// <param name="driver">The change.</param>
    /// <returns>The item's path below the root; the root's own name for a change that is the whole scan.</returns>
    private static string ChangePath(FsNode root, ChangeDriver driver)
    {
        string folder = InspectSummary.RelativeName(root, driver.Folder);
        string path = driver.Node is { } node && driver.Gone is null
            ? InspectSummary.RelativeName(root, node)
            : folder.Length > 0 ? folder + "\\" + driver.Name : driver.Name;
        return path.Length > 0 ? path : root.Name;
    }

    /// <summary>What happened inside a changed item, as a few words.</summary>
    /// <param name="driver">The change.</param>
    /// <returns>The two largest kinds of change, such as "14 new files, 2 files grew"; "grew" or "shrank" when no file counts are known.</returns>
    private static string ChangeDetail(ChangeDriver driver)
    {
        var parts = new List<(int Count, string Text)>();
        if (driver.NewFiles > 0)
        {
            parts.Add((driver.NewFiles, DriveReportText.Counted(driver.NewFiles, "new file", "new files")));
        }
        if (driver.GoneFiles > 0)
        {
            parts.Add((driver.GoneFiles, DriveReportText.Counted(driver.GoneFiles, "file", "files") + " gone"));
        }
        if (driver.GrewFiles > 0)
        {
            parts.Add((driver.GrewFiles, DriveReportText.Counted(driver.GrewFiles, "file", "files") + " grew"));
        }
        if (driver.ShrankFiles > 0)
        {
            parts.Add((driver.ShrankFiles, DriveReportText.Counted(driver.ShrankFiles, "file", "files") + " shrank"));
        }

        if (parts.Count == 0)
        {
            return driver.Change >= 0 ? "grew" : "shrank";
        }

        return string.Join(", ", parts.OrderByDescending(part => part.Count).Take(2).Select(part => part.Text));
    }

    /// <summary>One note as a line of the report.</summary>
    /// <param name="note">The note.</param>
    /// <param name="root">The scan root, to find the item's size and shorten its path.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <returns>The line; the size is null when the scan no longer has the item.</returns>
    private static ReportNote NoteLine(FolderNote note, FsNode root, SizeMeasure measure)
    {
        FsNode? node = NoteBook.Find(root, note.Path);
        string path = node is null ? note.Path : InspectSummary.RelativeName(root, node);
        string tag = note.Tag switch
        {
            NoteTag.Keep => "Keep",
            NoteTag.CanGo => "Can go",
            _ => "Ask first"
        };
        return new ReportNote(tag, path.Length > 0 ? path : root.Name, note.Text.Trim(), node?.SizeFor(measure));
    }

    /// <summary>A file type's English name.</summary>
    /// <param name="category">The type.</param>
    /// <returns>The name from the English strings, whatever language the app is in.</returns>
    private static string CategoryName(FileCategory category) =>
        Strings.Manager.GetString("Category_" + category, CultureInfo.InvariantCulture) ?? category.ToString();

    /// <summary>An extension as the report writes it.</summary>
    /// <param name="extension">The extension with its dot; empty or "(none)" for files without one.</param>
    /// <returns>The extension, or "no extension".</returns>
    private static string ExtensionName(string extension) =>
        extension.Length == 0 || extension.StartsWith('(') ? "no extension" : extension;

    /// <summary>An age class in words.</summary>
    /// <param name="age">The class.</param>
    /// <returns>The span of time the class covers.</returns>
    private static string AgeName(StatAge age) => age switch
    {
        StatAge.Today => "Past 24 hours",
        StatAge.ThisWeek => "Past week",
        StatAge.ThisMonth => "Past month",
        StatAge.ThisYear => "Past year",
        StatAge.OneToTwoYears => "1 to 2 years ago",
        StatAge.TwoToFiveYears => "2 to 5 years ago",
        _ => "Over 5 years ago"
    };

    /// <summary>A part of a whole as a fraction.</summary>
    /// <param name="part">The part.</param>
    /// <param name="whole">The whole.</param>
    /// <returns>The fraction clamped to 0..1; 0 for an empty whole.</returns>
    private static double Share(long part, long whole) => whole <= 0 ? 0 : Math.Clamp((double)part / whole, 0, 1);

    /// <summary>A UTC moment in the reader's time zone.</summary>
    /// <param name="utc">The moment; its kind is ignored and read as UTC.</param>
    /// <param name="zone">The time zone.</param>
    /// <returns>The local moment.</returns>
    private static DateTime ToLocal(DateTime utc, TimeZoneInfo zone) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
}
