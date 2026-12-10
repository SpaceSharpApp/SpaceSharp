using System.IO;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>The saved scans the start screen lists: the featured scan, the strip, the rows under it, and opening and deleting one.</summary>
public partial class MainWindow
{
    /// <summary>A saved scan on the start screen; Total is 0 when the drive is unknown.</summary>
    /// <param name="Info">The scan file's header.</param>
    /// <param name="IsDrive">True when the scanned path is a volume root, so usage can be shown.</param>
    /// <param name="Label">The drive's volume label now, or null for a folder or a drive that is not ready.</param>
    /// <param name="Free">Free bytes on the drive now; 0 when unknown.</param>
    /// <param name="Total">The drive's size in bytes; 0 for a folder or a drive that is not ready.</param>
    private sealed record RecentScan(ScanFileInfo Info, bool IsDrive, string? Label, long Free, long Total)
    {
        /// <summary>Used share of the drive now, 0..1; NaN for a folder or an unknown drive.</summary>
        public double Fraction => IsDrive && Total > 0 ? 1 - (double)Free / Total : double.NaN;
        /// <summary>True when the drive is 85% full or more, which turns the ring and the usage text red.</summary>
        public bool NearlyFull => IsDrive && !double.IsNaN(Fraction) && Fraction >= 0.85;
        /// <summary>Bytes the drive filled since the scan (negative when it emptied), when that is worth a word.</summary>
        public long? DriftSince
        {
            get
            {
                if (!IsDrive)
                {
                    return null;
                }
                (long filled, bool notable) = DriveInsights.DriftSince(Info.FreeBytes, Free, Total);
                return notable ? filled : null;
            }
        }
    }

    /// <summary>The sentence for a drive that changed since its scan.</summary>
    /// <param name="filled">Bytes the drive filled since the scan; negative when it freed space.</param>
    /// <returns>The localized "filled ... since" or "freed ... since" sentence with the size formatted.</returns>
    private static string DriftText(long filled) => filled >= 0
        ? Strings.Format("Start_FilledSince", SizeFormatter.Format(filled))
        : Strings.Format("Start_FreedSince", SizeFormatter.Format(-filled));

    /// <summary>Rebuilds the start screen after Settings deleted the saved scans, so the list no longer offers them, and closes a comparison whose baseline file went with them.</summary>
    /// <returns>True when a comparison was closed.</returns>
    public bool SavedScansChanged()
    {
        BuildRecentScans();
        if (_baselineInfo is { } baseline && baseline.Path.Length > 0 && !File.Exists(baseline.Path))
        {
            // The comparison on screen was made against a file that is gone; the change marks would outlive their source.
            StopComparing();
            return true;
        }
        return false;
    }

    /// <summary>How many saved scans the start screen lists.</summary>
    private const int StartScreenScans = 5;

    /// <summary>The automatic saves with their drives' state now, newest first; on the pretend PC, its scans.</summary>
    /// <param name="max">How many to return at most.</param>
    /// <returns>The entries; empty when nothing was scanned yet.</returns>
    private List<RecentScan> SavedScans(int max) => _mock
        ? MockSystem.RecentScans().Take(max).Select(mockScan => new RecentScan(mockScan.Info, mockScan.IsDrive, mockScan.Label, mockScan.Free, mockScan.Total)).ToList()
        : ScanFile.RecentAutoSaves(max).Select(Describe).ToList();

    /// <summary>Rebuilds the start screen's list: the hint texts, the totals line, the newest scan as a featured panel and the rest as rows.</summary>
    private void BuildRecentScans()
    {
        RecentHost.Children.Clear();
        List<RecentScan> recent = SavedScans(StartScreenScans);
        bool hasScans = recent.Count > 0;
        EmptyTitle.Text = Strings.Get(hasScans ? "Start_PickADriveOrContinue" : "Start_YourScans");
        EmptyText.Text = hasScans ? Strings.Get("Start_RecentHint") : KeptHint();
        EmptyFastLine.Text = OperatingSystem.IsWindows() ? Strings.Get("Start_FastTitle") : string.Empty;
        EmptyActions.IsVisible = hasScans;   // before the first scan the slot below carries the actions

        // The totals line sums the drives whose size is known.
        long usedAll = 0;
        long totalAll = 0;
        foreach (RecentScan scan in recent)
        {
            if (scan.Total > 0)
            {
                usedAll += scan.Total - scan.Free;
                totalAll += scan.Total;
            }
        }
        EmptyTotalsUsed.Text = Strings.Format("Start_TotalsUsed", SizeFormatter.Format(usedAll));
        EmptyTotals.Text = Strings.Format("Start_TotalsOf", SizeFormatter.Format(totalAll));
        EmptyTotalsPanel.IsVisible = totalAll > 0;

        if (!hasScans)
        {
            RecentHost.Children.Add(FirstScanSlot());
            return;
        }
        RecentHost.Children.Add(FeaturedScan(recent[0]));
        if (recent.Count == 1)
        {
            return;
        }

        RecentHost.Children.Add(EarlierScansHeader(recent.Count - 1));

        var rows = new StackPanel();
        for (int i = 1; i < recent.Count; i++)
        {
            if (i > 1)
            {
                rows.Children.Add(new Border { Height = 1, Classes = { "rule" } });
            }
            rows.Children.Add(ScanRow(recent[i]));
        }
        RecentHost.Children.Add(new Border { Child = rows, CornerRadius = new CornerRadius(10), Classes = { "start-panel" } });
    }

    /// <summary>The hint under the start screen's title before the first scan: how long scans are kept, and why.</summary>
    /// <returns>The sentence with the keep period in words, or the one without a period when scans are kept forever.</returns>
    private string KeptHint() => _settings.KeepScansDays <= 0
        ? Strings.Get("Start_KeptForever")
        : Strings.Format("Start_KeptFor", SettingsWindow.KeepScansText(_settings.KeepScansDays));

    /// <summary>The dashed panel that stands where the first scan will be listed: an empty ring, what a scan is, and the ways to start one.</summary>
    /// <returns>The panel, ready to add to the recent list.</returns>
    private Grid FirstScanSlot()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 32 };
        grid.Children.Add(EmptyRing(132, 9));

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(text, 1);
        text.Children.Add(new TextBlock { Text = Strings.Get("Start_FirstScanHere"), FontSize = FontSizes.Display, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock
        {
            Text = Strings.Get("Start_FirstScanText"),
            FontSize = FontSizes.Emphasis,
            LineHeight = 19,
            MaxWidth = 560,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 6, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Classes = { "dim" }
        });

        // The buttons wrap onto a second line when the window is narrow, so no label is ever cut.
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 10, Margin = new Thickness(0, 16, 0, 0) };
        string systemRoot = SystemDriveRoot();
        var scanNowButton = new Button
        {
            Content = Icons.WithText("Drive", Strings.Format("Start_ScanDriveNow", DisplayName(systemRoot))),
            Classes = { "primary" },
            Height = 36,
            Padding = new Thickness(16, 0)
        };
        scanNowButton.Click += (_, _) => _ = ScanAsync(systemRoot);
        buttons.Children.Add(scanNowButton);
        var scanFolderButton = new Button { Content = Icons.WithText("ScanFolder", Strings.Get("Start_ScanAFolder")), Classes = { "action" }, Height = 36 };
        scanFolderButton.Click += ScanFolder_Click;
        buttons.Children.Add(scanFolderButton);
        var openButton = new Button { Content = Icons.WithText("Open", Strings.Get("Start_OpenASavedScan")), Classes = { "action" }, Height = 36 };
        openButton.Click += (_, _) => _ = OpenScanAsync();
        buttons.Children.Add(openButton);
        text.Children.Add(buttons);
        grid.Children.Add(text);

        // A dashed outline instead of the panels' solid one: this is a placeholder, not a scan.
        var outline = new Avalonia.Controls.Shapes.Rectangle { StrokeThickness = 1, StrokeDashArray = new AvaloniaList<double> { 4, 3 }, RadiusX = 12, RadiusY = 12 };
        outline.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, this.GetResourceObservable("Stroke"));
        var slot = new Grid();
        slot.Children.Add(outline);
        slot.Children.Add(new Border { Child = grid, Padding = new Thickness(36, 30) });
        return slot;
    }

    /// <summary>The ring of the first-scan slot: a track with "0 scans" in the middle, in the dim color.</summary>
    /// <param name="size">Outer diameter in device-independent pixels.</param>
    /// <param name="thickness">Stroke width of the ring in pixels.</param>
    /// <returns>A square grid of the given size.</returns>
    private Grid EmptyRing(double size, double thickness)
    {
        var grid = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        var track = new Avalonia.Controls.Shapes.Ellipse { StrokeThickness = thickness };
        track.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, this.GetResourceObservable("Control"));
        grid.Children.Add(track);

        var words = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = "0", FontSize = 26, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Classes = { "dim" } });
        words.Children.Add(new TextBlock { Text = Strings.Get("Start_ScansWord"), FontSize = FontSizes.Detail, HorizontalAlignment = HorizontalAlignment.Center, Classes = { "dim" } });
        grid.Children.Add(words);
        return grid;
    }

    /// <summary>The root of the drive the system runs from, the natural first scan.</summary>
    /// <returns>"C:\" on Windows (whatever letter holds the system folder), "/" elsewhere.</returns>
    private static string SystemDriveRoot()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "/";
        }
        return Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
    }

    /// <summary>The "Earlier scans" line over the list, with the count and the sort order.</summary>
    /// <param name="earlierCount">How many scans the list below holds, not counting the featured one; at least 1.</param>
    /// <returns>The header row, title at the left and "newest first" docked right.</returns>
    private static DockPanel EarlierScansHeader(int earlierCount)
    {
        var head = new DockPanel { Margin = new Thickness(2, 6, 2, 0) };
        var newest = new TextBlock { Text = Strings.Get("Start_NewestFirst"), FontSize = FontSizes.Body, VerticalAlignment = VerticalAlignment.Bottom, Classes = { "dim" } };
        DockPanel.SetDock(newest, Dock.Right);
        head.Children.Add(newest);

        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        title.Children.Add(new TextBlock
        {
            Text = Strings.Get("Start_EarlierScans").ToUpper(System.Globalization.CultureInfo.CurrentCulture),
            FontSize = FontSizes.Small,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.4,
            VerticalAlignment = VerticalAlignment.Bottom,
            Classes = { "dim" }
        });
        title.Children.Add(new TextBlock { Text = ScanCount(earlierCount), FontSize = FontSizes.Body, VerticalAlignment = VerticalAlignment.Bottom, Classes = { "dim" } });
        head.Children.Add(title);
        return head;
    }

    /// <summary>Pairs a saved scan with the drive's state now, for the usage ring.</summary>
    /// <param name="info">The scan file's header; its root path decides whether it is a drive.</param>
    /// <returns>The entry with label, free and total filled in for a ready drive; zeros and a null label for a folder or a drive that is gone.</returns>
    private static RecentScan Describe(ScanFileInfo info)
    {
        bool isDrive = PlatformFiles.Current.IsVolumeRoot(info.RootPath);
        DriveInfo? readyDrive = null;
        if (isDrive)
        {
            try
            {
                var drive = new DriveInfo(info.RootPath);
                if (drive.IsReady)
                {
                    readyDrive = drive;
                }
            }
            catch (Exception ex) when (ex.IsFileSystemFailure() || ex is ArgumentException)
            {
                // A drive that is gone or unreadable is listed without its usage ring.
            }
        }
        return new RecentScan(info, isDrive, readyDrive?.VolumeLabel, readyDrive?.AvailableFreeSpace ?? 0, readyDrive?.TotalSize ?? 0);
    }

    /// <summary>"1 scan" or "n scans", localized.</summary>
    /// <param name="count">The number of earlier scans, 1 or more.</param>
    /// <returns>The singular text for 1, the plural format otherwise.</returns>
    private static string ScanCount(int count) => count == 1 ? Strings.Get("Start_ScanCountOne") : Strings.Format("Start_ScanCount", count);

    /// <summary>The two texts of a recent scan's name line.</summary>
    /// <param name="scan">The entry to name.</param>
    /// <returns>
    /// Name is the drive letter or folder name; Detail is the full path for a folder, the volume label for a drive, or the drive kind
    /// when the label is blank (empty when even that is unknown).
    /// </returns>
    private (string Name, string Detail) Names(RecentScan scan)
    {
        string name = DisplayName(scan.Info.RootPath);
        if (!scan.IsDrive)
        {
            return (name, scan.Info.RootPath);
        }
        string? volumeLabel = scan.Label;
        if (string.IsNullOrWhiteSpace(volumeLabel))
        {
            return (name, DriveKinds.Label(DriveKinds.Detect(scan.Info.RootPath)) ?? string.Empty);
        }
        return (name, volumeLabel);
    }

    /// <summary>The usage text under a recent scan.</summary>
    /// <param name="scan">The entry; a Total of 0 means the drive's size is unknown or it is a folder.</param>
    /// <returns>"n% used · x free" for a drive with a known size, "Not connected · n files" for a drive that is not plugged in, and "Folder · n files" for a folder.</returns>
    private static string Usage(RecentScan scan) => scan.Total > 0
        ? Strings.Format("Start_UsedFree", (int)Math.Round(Math.Clamp(scan.Fraction, 0, 1) * 100), SizeFormatter.Format(scan.Free))
        // No capacity to show: a folder scan says so, and a drive that is not plugged in is not called a folder.
        : Strings.Format(scan.IsDrive ? "Start_AwayFiles" : "Start_FolderFiles", scan.Info.FileCount.ToString("N0"));

    /// <summary>The name in semibold with the detail dimmed after it, on one trimmed line.</summary>
    /// <param name="scan">The entry whose <see cref="Names"/> are shown.</param>
    /// <param name="nameSize">Font size of the name in points.</param>
    /// <param name="detailSize">Font size of the detail in points, usually smaller.</param>
    /// <returns>The text block; the detail run is left out when there is none.</returns>
    private TextBlock NameLine(RecentScan scan, double nameSize, double detailSize)
    {
        (string name, string detail) = Names(scan);
        var block = new TextBlock { FontSize = nameSize, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        block.Inlines!.Add(new Run(name));
        if (detail.Length > 0)
        {
            var run = new Run("  " + detail) { FontSize = detailSize, FontWeight = FontWeight.Normal };
            run.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("TextDim"));
            block.Inlines.Add(run);
        }
        return block;
    }

    /// <summary>The newest scan as the start screen's featured panel: a large cube tile, the name, size and usage, a drift note, Open and Scan again buttons,
    /// and along the foot a strip of the drive's largest top-level items by size.</summary>
    /// <param name="scan">The most recent entry.</param>
    /// <returns>The panel, ready to add to the recent list.</returns>
    private Control FeaturedScan(RecentScan scan)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = FeaturedSpacing };
        Grid ring = ScanTile(scan, FeaturedTile);
        ToolTip.SetTip(ring, scan.Info.RootPath);
        grid.Children.Add(ring);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(text, 1);
        text.Children.Add(new TextBlock
        {
            Text = Strings.Format("Start_LastScan", Ago(scan.Info.ScannedUtc)).ToUpper(System.Globalization.CultureInfo.CurrentCulture),
            FontSize = FontSizes.Detail,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.4,
            Classes = { "accent" }
        });
        TextBlock name = NameLine(scan, 24, 18);
        name.Margin = new Thickness(0, 4, 0, 0);
        text.Children.Add(name);
        text.Children.Add(new TextBlock
        {
            Text = WholeFacts(Strings.Format("Start_ScannedSize", SizeFormatter.Format(scan.Info.Bytes)) + FactSeparator + Usage(scan)),
            FontSize = FontSizes.Lead,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Classes = { scan.NearlyFull ? "danger" : "dim" }
        });
        if (scan.DriftSince is { } drift)
        {
            // The drive moved on since the scan: say by how much, next to the button that scans it again.
            var line = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            Icon icon = Icons.Make(drift >= 0 ? "Warning" : "Info", 15, drift >= 0 ? "Warn" : "TextDim");
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 1, 7, 0);
            line.Children.Add(icon);
            var words = new TextBlock { Text = DriftText(drift), FontSize = FontSizes.Body, TextWrapping = TextWrapping.Wrap, LineHeight = 17 };
            words.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(drift >= 0 ? "Warn" : "TextDim"));
            line.Children.Add(words);
            text.Children.Add(line);
        }

        grid.Children.Add(text);

        // A wrap panel, so in a narrow window the buttons go onto a second line instead of running out of the panel.
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 8, VerticalAlignment = VerticalAlignment.Center };
        PlaceFeaturedButtons(buttons, beside: true);
        var openButton = new Button
        {
            Content = Icons.WithText("Treemap", Strings.Get("Start_OpenTheMap")),
            Classes = { "primary" },
            Height = 36,
            Padding = new Thickness(16, 0)
        };
        openButton.Click += (_, _) => _ = OpenRecentAsync(scan.Info);
        buttons.Children.Add(openButton);
        var scanAgainButton = new Button { Content = Icons.WithText("Refresh", Strings.Get("Start_ScanAgainCompare")), Classes = { "action" }, Height = 36 };
        ToolTip.SetTip(scanAgainButton, Strings.Get("Start_RecentHint"));
        // Made the way that scan was, so the two can be compared, and straight to what changed.
        scanAgainButton.Click += (_, _) => _ = ScanAsync(scan.Info.RootPath, scan.Info.Method, openChanges: true);
        buttons.Children.Add(scanAgainButton);
        buttons.Children.Add(DeleteScanButton(scan, 36));
        grid.Children.Add(buttons);

        var body = new DockPanel();
        if (StartStrip(scan.Info) is { } strip)
        {
            DockPanel.SetDock(strip, Dock.Bottom);
            body.Children.Add(strip);
        }
        body.Children.Add(new Border { Child = grid, Padding = new Thickness(FeaturedPadding, 22) });
        var panel = new Border { Child = body, Classes = { "start-panel" }, ContextMenu = ScanMenu(scan) };
        // The buttons stand beside the text while the text keeps room for its line of facts, and under it when the window is narrower.
        panel.SizeChanged += (_, e) =>
        {
            double buttonsWidth = buttons.Children.Sum(button => button.DesiredSize.Width) + Math.Max(0, buttons.Children.Count - 1) * buttons.ItemSpacing;
            double textRoom = e.NewSize.Width - 2 * FeaturedPadding - FeaturedTile - 3 * FeaturedSpacing - buttonsWidth;
            PlaceFeaturedButtons(buttons, beside: textRoom >= FeaturedTextRoom);
        };
        return panel;
    }

    /// <summary>The side of the featured scan's cube tile.</summary>
    private const double FeaturedTile = 104;
    /// <summary>The space between the featured scan's tile, text and buttons.</summary>
    private const double FeaturedSpacing = 26;
    /// <summary>The featured panel's padding at its left and right.</summary>
    private const double FeaturedPadding = 28;
    /// <summary>The width the featured scan's text needs for its line of facts; with less, the buttons move under the text.</summary>
    private const double FeaturedTextRoom = 310;
    /// <summary>What stands between two facts on one line.</summary>
    private const string FactSeparator = " · ";

    /// <summary>Puts the featured scan's buttons beside its text or on a row of their own under it.</summary>
    /// <param name="buttons">The buttons' panel, a child of the featured scan's grid.</param>
    /// <param name="beside">True for the third column, centered on the text; false for a second row across the whole panel.</param>
    private static void PlaceFeaturedButtons(WrapPanel buttons, bool beside)
    {
        Grid.SetRow(buttons, beside ? 0 : 1);
        Grid.SetColumn(buttons, beside ? 2 : 0);
        Grid.SetColumnSpan(buttons, beside ? 1 : 3);
        buttons.Margin = beside ? new Thickness(FeaturedSpacing, 0, 0, 0) : new Thickness(0, 18, 0, 0);
    }

    /// <summary>Keeps each fact of a line on one line: the line may break between two facts and never inside one, so "59.56 GB free"
    /// is not left with "GB free" alone on a second line.</summary>
    /// <param name="facts">Facts joined by <see cref="FactSeparator"/>.</param>
    /// <returns>The same text with the spaces inside each fact made non-breaking.</returns>
    private static string WholeFacts(string facts) =>
        string.Join(FactSeparator, facts.Split(FactSeparator).Select(fact => fact.Replace(' ', '\u00A0')));

    /// <summary>The panel's foot: the drive's largest top-level items as one strip, left to right by size, from the header when the save stored
    /// them, otherwise from the file in the background.</summary>
    /// <param name="info">The header; a save from before the items were stored is loaded off the UI thread and the strip filled when it is in.</param>
    /// <returns>The strip, or null when the scan holds nothing or the save cannot be read.</returns>
    private Control? StartStrip(ScanFileInfo info)
    {
        if (info.Bytes <= 0)
        {
            return null;
        }
        // Grid gaps show the strip's own background as the lines between segments.
        var strip = new Grid { Height = 40, ColumnSpacing = 1 };
        strip.Bind(Panel.BackgroundProperty, this.GetResourceObservable("Stroke"));
        var frame = new Border { Child = strip, BorderThickness = new Thickness(0, 1, 0, 0) };
        frame.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
        if (info.Top.Count > 0)
        {
            FillStartStrip(strip, info.Top, info.Bytes);
            return frame;
        }

        // An older save has no items in its header: read the tree once, in the background, and fill the strip when it is in. The pretend PC's
        // scans have no file at all, and get no strip.
        if (info.Path.Length == 0 || !File.Exists(info.Path))
        {
            return null;
        }
        frame.IsVisible = false;
        _ = Task.Run(() =>
        {
            try
            {
                FsNode root = ScanFile.Load(info.Path, addFreeSpace: false).Root;
                var top = root.Children.Where(child => child.IsReal && child.Size > 0).OrderByDescending(child => child.Size).Take(16)
                    .Select(child => new ScanTopItem(child.Name, child.IsDirectory, child.Size, child.Allocated)).ToList();
                Dispatcher.UIThread.Post(() =>
                {
                    FillStartStrip(strip, top, info.Bytes);
                    frame.IsVisible = true;
                });
            }
            catch (Exception ex) when (ex.IsFileSystemFailure() || ex is InvalidDataException)
            {
                // A save that cannot be read just leaves the panel without its foot.
            }
        });
        return frame;
    }

    /// <summary>Fills the strip: one segment per item, its width the item's share by the current size mode, the palette's folder colors in turn for
    /// folders and the type color for files, then one grey segment for whatever the root holds beyond them. A segment shows its name, and its size
    /// too, when it is wide enough.</summary>
    /// <param name="strip">The grid the segments go in.</param>
    /// <param name="top">The largest top-level items.</param>
    /// <param name="bytes">The root's logical size, so the rest segment is what the items leave over.</param>
    private void FillStartStrip(Grid strip, IReadOnlyList<ScanTopItem> top, long bytes)
    {
        SizeMeasure measure = Treemap.SizeMode;
        ColorScheme scheme = Treemap.Scheme;
        var categoryBrushes = scheme.Categories.ToDictionary(entry => entry.Category, entry => entry.Brush);
        IReadOnlyList<Color> folderColors = scheme.FolderColors;
        int folderIndex = 0;
        var items = top
            .Select(item => new FsNode(item.Name, item.IsDirectory ? NodeKind.Directory : NodeKind.File, null) { Size = item.Size, Allocated = item.Allocated })
            .Where(node => node.SizeFor(measure) > 0)
            .OrderByDescending(node => node.SizeFor(measure))
            .ToList();
        long rest = bytes - items.Sum(node => node.Size);
        if (rest > 0)
        {
            items.Add(new FsNode(Strings.Get("Start_MapRest"), NodeKind.Group, null) { Size = rest, Allocated = rest });
        }
        strip.Children.Clear();
        strip.ColumnDefinitions.Clear();
        if (items.Count == 0)
        {
            return;
        }
        double total = items.Sum(node => (double)node.SizeFor(measure));
        for (int i = 0; i < items.Count; i++)
        {
            FsNode node = items[i];
            IBrush fill = node.IsGroup ? Palette.UnchangedBrush
                : node.IsDirectory ? Palette.Freeze(folderColors[folderIndex++ % folderColors.Count])
                : categoryBrushes.TryGetValue(FileCategories.Categorize(node.Extension), out IBrush? typeBrush) ? typeBrush : Palette.UnchangedBrush;
            strip.ColumnDefinitions.Add(new ColumnDefinition(node.SizeFor(measure) / total, GridUnitType.Star));
            // The panel clips to its rectangle, so the end segments round the panel's bottom corners themselves.
            var segment = new Border
            {
                Background = fill,
                CornerRadius = new CornerRadius(0, 0, i == items.Count - 1 ? 11 : 0, i == 0 ? 11 : 0),
                Padding = new Thickness(8, 0),
                ClipToBounds = true
            };
            Color color = TreemapControl.ColorOf(fill);
            bool light = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B > 150;
            string size = SizeFormatter.Format(node.SizeFor(measure));
            var label = new TextBlock
            {
                FontSize = FontSizes.Detail,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = light ? Brushes.Black : Brushes.White,
                Opacity = node.IsGroup ? 0.7 : 0.85
            };
            segment.Child = label;
            segment.SizeChanged += (_, e) =>
            {
                // Name and size when both fit, the name alone when it does, nothing on a sliver.
                double room = e.NewSize.Width - 16;
                label.Text = room >= (node.Name.Length + size.Length + 2) * 6.4 ? node.Name + "  " + size : room >= node.Name.Length * 6.4 ? node.Name : string.Empty;
            };
            ToolTip.SetTip(segment, node.Name + "  ·  " + size);
            Grid.SetColumn(segment, i);
            strip.Children.Add(segment);
        }
    }

    /// <summary>One earlier scan as a clickable row: small cube tile, name, size, age and usage, with a chevron.</summary>
    /// <param name="scan">The entry; a drift since the scan is marked with an icon whose tooltip has the sentence.</param>
    /// <returns>A row-styled button that opens the scan when clicked.</returns>
    private Button ScanRow(RecentScan scan)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("36,*,110,110,220,16,Auto"), ColumnSpacing = 16 };
        grid.Children.Add(ScanTile(scan, 36));
        TextBlock name = NameLine(scan, 14, 14);
        Grid.SetColumn(name, 1);
        grid.Children.Add(name);
        var size = new TextBlock { Text = SizeFormatter.Format(scan.Info.Bytes), FontSize = FontSizes.Emphasis, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(size, 2);
        grid.Children.Add(size);
        var ago = new TextBlock
        {
            Text = Ago(scan.Info.ScannedUtc),
            FontSize = FontSizes.Emphasis,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Classes = { "dim" }
        };
        Grid.SetColumn(ago, 3);
        grid.Children.Add(ago);

        var usage = new TextBlock
        {
            Text = Usage(scan),
            FontSize = FontSizes.Body,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Classes = { scan.NearlyFull ? "danger" : "dim" }
        };
        if (scan.DriftSince is { } drift)
        {
            // A mark for a drive that moved on since the scan; the sentence is in the tooltip.
            var marked = new DockPanel();
            Icon icon = Icons.Make(drift >= 0 ? "Warning" : "Info", 14, drift >= 0 ? "Warn" : "TextDim");
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.Margin = new Thickness(0, 0, 6, 0);
            ToolTip.SetTip(icon, DriftText(drift));
            marked.Children.Add(icon);
            marked.Children.Add(usage);
            Grid.SetColumn(marked, 4);
            grid.Children.Add(marked);
        }
        else
        {
            Grid.SetColumn(usage, 4);
            grid.Children.Add(usage);
        }
        Icon chevron = Icons.Make("ChevronRight", 16, "TextDim");
        Grid.SetColumn(chevron, 5);
        grid.Children.Add(chevron);
        Button delete = DeleteScanButton(scan, 30);
        Grid.SetColumn(delete, 6);
        grid.Children.Add(delete);

        var row = new Button { Content = grid, Classes = { "row" }, ContextMenu = ScanMenu(scan) };
        ToolTip.SetTip(row, scan.Info.RootPath);
        row.Click += (_, _) => _ = OpenRecentAsync(scan.Info);
        return row;
    }

    /// <summary>The bin button beside a saved scan on the start screen.</summary>
    /// <param name="scan">The entry the button deletes, after asking.</param>
    /// <param name="height">The button's height, to match its neighbors.</param>
    /// <returns>An icon button named and tipped "Delete this saved scan".</returns>
    private Button DeleteScanButton(RecentScan scan, double height)
    {
        var button = new Button
        {
            Content = Icons.Make("Delete", 15, "TextDim"),
            Classes = { "tool" },
            Height = height,
            MinHeight = height,
            Width = height,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(button, Strings.Get("Start_DeleteScan"));
        Avalonia.Automation.AutomationProperties.SetName(button, Strings.Get("Start_DeleteScan"));
        button.Click += (_, e) =>
        {
            // Inside a row that is itself a button: the click is this button's alone.
            e.Handled = true;
            DeleteRecentAsync(scan).Detach();
        };
        return button;
    }

    /// <summary>The right-click menu of a saved scan on the start screen.</summary>
    /// <param name="scan">The entry the menu is for.</param>
    /// <returns>A menu with Open the map and Delete this saved scan.</returns>
    private ContextMenu ScanMenu(RecentScan scan)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MenuRow("Start_OpenTheMap", null, () => OpenRecentAsync(scan.Info).Detach(), "Treemap"));
        menu.Items.Add(MenuRow("Start_DeleteScan", null, () => DeleteRecentAsync(scan).Detach(), "Delete", "Danger"));
        return menu;
    }

    /// <summary>Asks, then deletes one saved scan and the earlier copy kept for comparing, and rebuilds the start screen.</summary>
    /// <param name="scan">The entry to delete; nothing on the scanned drive or folder is touched.</param>
    private async Task DeleteRecentAsync(RecentScan scan)
    {
        if (_mock)
        {
            return;   // the pretend PC has no files to delete
        }

        (long bytes, DateTime? earlierUtc) = ScanFile.Weigh(scan.Info.Path);
        string message = Strings.Format("Start_DeleteScanText", Ago(scan.Info.ScannedUtc), SizeFormatter.Format(bytes));
        if (earlierUtc is { } earlier)
        {
            message += " " + Strings.Format("Start_DeleteScanEarlier", Ago(earlier));
        }

        bool confirmed = await Dialog.Confirm(this,
            Strings.Format("Start_DeleteScanTitle", scan.Info.RootPath),
            message,
            Strings.Get("Start_DeleteScanYes"),
            Strings.Get("Start_DeleteScanNo"),
            danger: true);
        if (!confirmed)
        {
            return;
        }

        (int _, long _, int left) = ScanFile.Delete(scan.Info.Path);
        SavedScansChanged();
        if (left > 0)
        {
            await Dialog.Info(this, Strings.Get("Start_DeleteScan"), Strings.Get("Start_DeleteScanLocked"));
        }
    }

    /// <summary>Opens a recent scan from the start screen; on the pretend PC it loads the mock drive instead.</summary>
    /// <param name="info">The scan file's header; its path is loaded off the UI thread.</param>
    private async Task OpenRecentAsync(ScanFileInfo info)
    {
        if (_mock)
        {
            LoadMock(info.RootPath);
            return;
        }
        await OpenScanFileAsync(info.Path);
    }

    /// <summary>The mark beside a saved scan: for a drive, the same cube tile the side panel draws, in the drive kind's color with the
    /// small cube sized to how full the drive is now; for a folder or a drive that is not connected, an icon.</summary>
    /// <param name="scan">The entry; its <see cref="RecentScan.Fraction"/> sizes the small cube, NaN gives the icon instead.</param>
    /// <param name="size">The mark's width and height in device-independent pixels; the icon is drawn at about half of it.</param>
    /// <returns>A square grid of the given size holding the tile or the icon.</returns>
    private Grid ScanTile(RecentScan scan, double size)
    {
        var grid = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (!scan.IsDrive || double.IsNaN(scan.Fraction))
        {
            Control icon = scan.IsDrive
                ? DriveKindIcon(DriveKinds.Detect(scan.Info.RootPath), Math.Round(size * 0.5))
                : Icons.Make("Folder", Math.Round(size * 0.55), "TextDim");
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(icon);
            return grid;
        }

        double fraction = Math.Clamp(scan.Fraction, 0, 1);
        grid.Children.Add(DriveTile(DriveKinds.TintColor(DriveKinds.Detect(scan.Info.RootPath)), fraction, FullnessAlarm(fraction), size));
        return grid;
    }
}
