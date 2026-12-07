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

/// <summary>Saving a scan, opening one, and comparing with an earlier one. The start screen's list is in MainWindow.RecentScans.cs.</summary>
public partial class MainWindow
{
    private ScanFileInfo? _baselineInfo;

    /// <summary>The signature of a scan opened from a file, since <see cref="ScanSignature"/> describes only a scan made here.</summary>
    private string? _openedScanMethod;

    /// <summary>How the tree on screen was made: the opened file's record, or the live scan's signature.</summary>
    /// <returns>A signature in the form <see cref="ScanSignature"/> produces, comparable with a saved scan's method.</returns>
    private string CurrentSignature() => _openedScanMethod ?? ScanSignature();
    private DateTime _scanTimeUtc;

    /// <summary>True while a previous scan is loaded as the baseline, so change colors and the Changes view apply.</summary>
    private bool HasBaseline => _baselineInfo is not null;

    /// <summary>The scan method signature; scans are only compared when it matches.</summary>
    /// <returns>A short text such as "MFT, links once, no hidden" from the method and the settings that change what a scan counts; stored in the scan file.</returns>
    private string ScanSignature()
    {
        (bool linksOnce, bool includeHidden, bool useExclusions) = _scanHow
            ?? (_settings.DetectHardLinks, _settings.IncludeHidden, !string.IsNullOrWhiteSpace(_settings.ExcludePatterns));
        return (_scanMethod == "MFT" ? "MFT" : "folder walk") +
            (_scanMethod == "MFT" || linksOnce ? ", links once" : string.Empty) +
            (includeHidden ? string.Empty : ", no hidden") +
            (useExclusions ? ", exclusions" : string.Empty);
    }

    /// <summary>What the last scan started counted: hard links once, hidden files, exclusions. Settings at its start, or the saved
    /// scan it repeated; null before the first scan of the session, when Settings stand in.</summary>
    private (bool LinksOnce, bool IncludeHidden, bool UseExclusions)? _scanHow;

    /// <summary>Whether two scans were made the same way, so their sizes mean the same thing.</summary>
    /// <param name="firstSignature">A signature as <see cref="ScanSignature"/> builds it.</param>
    /// <param name="secondSignature">The other signature; compared ordinally, so the order of the parts matters.</param>
    /// <returns>True when the two texts are identical.</returns>
    internal static bool Comparable(string firstSignature, string secondSignature) =>
        string.Equals(firstSignature, secondSignature, StringComparison.Ordinal);

    /// <summary>Compares a finished scan with the previous autosave, then saves it.</summary>
    /// <param name="root">The finished tree; the result is dropped if another scan has replaced it by the time the comparison ends.</param>
    /// <param name="rootPath">The scanned path, which names the autosave file.</param>
    /// <param name="openChanges">True opens the Changes view when there was an earlier scan to compare with.</param>
    private async Task SaveAndCompareAsync(FsNode root, string rootPath, bool openChanges = false)
    {
        string autoSavePath = ScanFile.AutoPathFor(rootPath);
        string previousSavePath = ScanFile.PreviousPathFor(rootPath);
        DateTime scannedUtc = DateTime.UtcNow;
        string method = ScanSignature();
        _openedScanMethod = null;
        _scanTimeUtc = scannedUtc;

        try
        {
            (ScanFileInfo? baseline, string? skippedReason, ScanComparison? comparison) = await Task.Run(() =>
                CompareWithAutoSaveAndSave(root, autoSavePath, previousSavePath, scannedUtc, method));

            // The scan may have been replaced while the comparison ran, or its tab left for another.
            if (!ReferenceEquals(_root, root))
            {
                KeepComparisonFor(root, baseline, comparison);
                return;
            }

            _baselineInfo = baseline;
            _comparison = baseline is null ? null : comparison;
            UpdateCompareUi();
            if (baseline is not null)
            {
                if (comparison is not null)
                {
                    JudgeComparison(root, baseline, comparison);
                }
                StatusText.Text += Strings.Format("Status_ComparedWithSuffix", Ago(baseline.ScannedUtc));
                Treemap.Refresh();
                RefreshTopList();
                InvalidateInsights();
                RefreshInsights();
                ChangesView.DropRows();
                ChangesView.Refresh();
                if (openChanges && comparison is not null)
                {
                    ShowView(MainView.Changes);
                }
            }
            else if (skippedReason is not null)
            {
                StatusText.Text += "  ·  " + skippedReason;
            }
            BuildRecentScans();
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            StatusText.Text = ex.Message;
        }
    }

    /// <summary>
    /// Off the UI thread: compares the tree with the autosave when both were made the same way, keeps the autosave as
    /// the previous one, and writes the new autosave. Returns the baseline, or why it was skipped, and the comparison.
    /// </summary>
    /// <param name="root">The new tree; <see cref="ScanCompare.Apply"/> marks its nodes with baseline sizes in place.</param>
    /// <param name="autoSavePath">The autosave for this root; read as the baseline if present, then overwritten with the new scan.</param>
    /// <param name="previousSavePath">Where the old autosave is copied before it is overwritten.</param>
    /// <param name="scannedUtc">When the scan finished, in UTC, stored in the new file.</param>
    /// <param name="method">The new scan's <see cref="ScanSignature"/>; a baseline with a different one is skipped.</param>
    /// <returns>
    /// Baseline is the previous scan's info when it was comparable and readable, otherwise null; SkippedReason is the localized sentence
    /// when the methods differed (null otherwise, including for an unreadable file); Comparison is set only with a baseline.
    /// </returns>
    private static (ScanFileInfo? Baseline, string? SkippedReason, ScanComparison? Comparison) CompareWithAutoSaveAndSave(
        FsNode root, string autoSavePath, string previousSavePath, DateTime scannedUtc, string method)
    {
        ScanFileInfo? baseline = null;
        string? skippedReason = null;
        ScanComparison? comparison = null;
        if (File.Exists(autoSavePath))
        {
            ScanFileInfo? previousInfo = ScanFile.Peek(autoSavePath);
            if (previousInfo is not null && !Comparable(previousInfo.Method, method))
            {
                skippedReason = Strings.Format("Status_PreviousScanDifferent", previousInfo.Method, method);
            }
            else
            {
                try
                {
                    (FsNode previousRoot, ScanFileInfo previousScanInfo) = ScanFile.Load(autoSavePath, addFreeSpace: false);
                    comparison = ScanCompare.Apply(root, previousRoot);
                    baseline = previousScanInfo;
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or EndOfStreamException)
                {
                    // A previous scan that cannot be read is overwritten below; the new scan stands alone.
                }
            }
            // The scan before the previous one moves to the older scans, where the timeline can still compare with it.
            if (File.Exists(previousSavePath) && ScanFile.Peek(previousSavePath) is { } displaced)
            {
                ScanArchive.Keep(previousSavePath, autoSavePath, displaced.ScannedUtc, scannedUtc);
            }
            File.Copy(autoSavePath, previousSavePath, overwrite: true);
        }
        ScanFile.Save(root, autoSavePath, scannedUtc, method);
        // One line per scan for the Changes view's timeline. The scan before this one goes in too, so a history starts with two points.
        long free = root.FreeSpaceNode?.Size ?? 0;
        var point = new ScanPoint(scannedUtc, root.Size - free, free, root.FileCount);
        string historyPath = Path.ChangeExtension(autoSavePath, ScanHistory.Extension);
        if (baseline is null)
        {
            ScanHistory.Add(historyPath, point);
        }
        else
        {
            ScanHistory.Add(historyPath, new ScanPoint(baseline.ScannedUtc, baseline.Bytes, baseline.FreeBytes, baseline.FileCount), point);
        }
        return (baseline, skippedReason, comparison);
    }

    /// <summary>Shows a tree read from a scan file as the current scan and says so in the status bar.</summary>
    /// <param name="root">The tree to show on the map.</param>
    /// <param name="info">The file's header: root path, scan time and byte total, which become the current scan's.</param>
    /// <param name="baseline">A baseline to compare against, or null for none.</param>
    /// <param name="comparison">The comparison that goes with <paramref name="baseline"/>; ignored when the baseline is null.</param>
    /// <param name="verb">The localized opening word of the status line ("Opened the scan from", for instance).</param>
    private void ShowLoadedScan(FsNode root, ScanFileInfo info, ScanFileInfo? baseline, ScanComparison? comparison, string verb)
    {
        _scanRoot = info.RootPath;
        _scanTimeUtc = info.ScannedUtc;
        NoteOpenedScanForAchievements(info);
        _openedScanMethod = info.Method;
        _baselineInfo = baseline;
        _comparison = baseline is null ? null : comparison;
        ShowTree(root);
        UpdateCompareUi();

        string opened = Strings.Format("Status_OpenedScan", verb, Ago(info.ScannedUtc), root.FileCount, SizeFormatter.Format(info.Bytes));
        string compared = baseline is not null ? Strings.Format("Status_ComparedWith", Ago(baseline.ScannedUtc)) : string.Empty;
        StatusText.Text = opened + compared;
    }

    /// <summary>Shows or hides what only makes sense while a scan is compared: the Changes tab of the side panel, the Changes view.</summary>
    private void UpdateCompareUi()
    {
        _building = true;
        var colorModeNames = new List<string> { Strings.Get("Main_TopFolder"), Strings.Get("Main_Depth"), Strings.Get("Main_FileType") };
        ColorCombo.ItemsSource = colorModeNames;
        Fit.Combo(ColorCombo, colorModeNames, 130);
        ColorCombo.SelectedIndex = _settings.ColorMode switch
        {
            "ByDepth" => 1,
            "ByFileType" => 2,
            _ => 0
        };
        _building = false;
        Treemap.ColorMode = _settings.ColorMode switch
        {
            "ByDepth" => ColorMode.ByDepth,
            "ByFileType" => ColorMode.ByFileType,
            _ => ColorMode.ByBranch
        };

        if (!HasBaseline && _changesShowing && _root is not null)
        {
            _changesShowing = false;
            ApplyView();
        }
    }

    // ---------------------------------------------------------------- open, save as, compare

    /// <summary>The file picker filter for scan files.</summary>
    private FilePickerFileType ScanFileType => new("SpaceSharp scan") { Patterns = new[] { "*" + ScanFile.Extension, "*" + ScanFile.LegacyExtension } };

    /// <summary>Open scan: picks a scan file and shows it; nothing while a scan runs.</summary>
    private async Task OpenScanAsync()
    {
        if (_scanCts is not null)
        {
            return;
        }
        string? scanFilePath = await PickScanFileAsync(Strings.Get("Dialog_OpenScan"));
        if (scanFilePath is null)
        {
            return;
        }
        await OpenScanFileAsync(scanFilePath);
    }

    /// <summary>Lets the user pick a saved scan; null when the picker is cancelled.</summary>
    /// <param name="title">The picker's localized title.</param>
    /// <returns>The local path of the chosen file, or null when the picker was cancelled or the file has no local path.</returns>
    private async Task<string?> PickScanFileAsync(string title)
    {
        IReadOnlyList<IStorageFile> picked = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new[] { ScanFileType },
            SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(ScanFile.Folder)
        });
        return picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
    }

    /// <summary>Loads a scan file off the UI thread and shows it, with a card saying so while it loads and a dialog when it cannot be
    /// read; nothing while a scan runs or another scan is being opened.</summary>
    /// <param name="scanFilePath">A scan file, from the picker or the command line.</param>
    private async Task OpenScanFileAsync(string scanFilePath)
    {
        if (_scanCts is not null || _opening)
        {
            return;
        }
        string? problem = null;
        ScanFileInfo? header = ScanFile.Peek(scanFilePath);
        int total = header?.FileCount ?? 0;
        using var openCts = new CancellationTokenSource();
        _openCts = openCts;
        ShowOpening(true, header);
        try
        {
            CancellationToken cancel = openCts.Token;
            (FsNode root, ScanFileInfo info) = await Task.Run(() => ScanFile.Load(
                scanFilePath, addFreeSpace: true, files => Dispatcher.UIThread.Post(() => ShowOpeningProgress(files, total)), cancel));
            ShowLoadedScan(root, info, null, null, Strings.Get("Status_OpenedVerb"));
        }
        catch (OperationCanceledException)
        {
            // Cancelled from the card: the screen behind it is as it was.
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is InvalidDataException)
        {
            problem = ex.Message;
        }
        finally
        {
            _openCts = null;
            ShowOpening(false);
        }
        if (problem is not null)
        {
            await Dialog.Error(this, Strings.Get("Dialog_CouldNotOpenScan"), problem);
        }
    }

    private Grid? _openBusy;   // the dim and the card over the window while a saved scan is read
    private Border? _openTile;
    private TextBlock? _openTitle, _openDetail, _openPercent, _openFiles, _openLeft;
    private ProgressBar? _openBar;
    private CancellationTokenSource? _openCts;
    private readonly System.Diagnostics.Stopwatch _openClock = new();
    private bool _opening;

    /// <summary>Shows or hides the card that says a saved scan is being opened, over a dim that keeps the screen behind it out of reach.
    /// Reading a big scan takes seconds, and the card says how far along it is: a percentage, the files read of the files the scan
    /// holds, and roughly how long is left, with a way to cancel.</summary>
    /// <param name="on">True shows the card and a wait cursor and refuses a second open; false puts things back.</param>
    /// <param name="info">The header of the scan being opened, which names it and says how many files to expect; null when it could not be read.</param>
    private void ShowOpening(bool on, ScanFileInfo? info = null)
    {
        if (_openBusy is null)
        {
            _openTile = new Border { Width = 52, Height = 52, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };

            _openTitle = new TextBlock { FontSize = FontSizes.Display, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };
            _openDetail = new TextBlock { FontSize = FontSizes.Emphasis, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } };
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 4 };
            words.Children.Add(_openTitle);
            words.Children.Add(_openDetail);

            _openPercent = new TextBlock { FontSize = 28, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            _openPercent.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("Accent"));

            var top = new DockPanel();
            DockPanel.SetDock(_openTile, Dock.Left);
            DockPanel.SetDock(_openPercent, Dock.Right);
            top.Children.Add(_openTile);
            top.Children.Add(_openPercent);
            top.Children.Add(words);

            _openBar = new ProgressBar { Height = 8, MinHeight = 8, Minimum = 0, Maximum = 1, CornerRadius = new CornerRadius(4) };
            _openFiles = new TextBlock { FontSize = FontSizes.Body, Classes = { "dim" } };
            _openLeft = new TextBlock { FontSize = FontSizes.Body, HorizontalAlignment = HorizontalAlignment.Right, Classes = { "dim" } };
            var counts = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
            counts.Children.Add(_openFiles);
            Grid.SetColumn(_openLeft, 1);
            counts.Children.Add(_openLeft);
            var progress = new StackPanel { Spacing = 9 };
            progress.Children.Add(_openBar);
            progress.Children.Add(counts);

            var note = new TextBlock { Text = Strings.Get("Scan_OpeningNote"), FontSize = FontSizes.Body, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Classes = { "dim" } };
            var cancelButton = new Button { Content = Strings.Get("Dialog_Cancel"), Classes = { "tool" }, Height = 30, Padding = new Thickness(14, 0), Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            cancelButton.Click += (_, _) => _openCts?.Cancel();
            var foot = new DockPanel();
            DockPanel.SetDock(cancelButton, Dock.Right);
            foot.Children.Add(cancelButton);
            foot.Children.Add(note);
            var footLine = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 16, 0, 0), Child = foot };
            footLine.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));

            var stack = new StackPanel { Spacing = 20 };
            stack.Children.Add(top);
            stack.Children.Add(progress);
            stack.Children.Add(footLine);

            var card = new Border
            {
                Child = stack,
                Width = 500,
                Padding = new Thickness(28, 26, 28, 24),
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                BoxShadow = Chrome.CardShadow()
            };
            card.Bind(Border.BackgroundProperty, this.GetResourceObservable("Panel"));
            card.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));

            // The dim takes the clicks, so nothing behind the card can be pressed while the scan is read.
            var dim = new Border { Opacity = 0.78 };
            dim.Bind(Border.BackgroundProperty, this.GetResourceObservable("Window"));

            _openBusy = new Grid { ZIndex = 50, IsVisible = false };
            _openBusy.Children.Add(dim);
            _openBusy.Children.Add(card);
            MapHost.Children.Add(_openBusy);
        }

        _opening = on;
        _openBusy.IsVisible = on;
        Cursor = on ? new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Wait) : null;
        if (!on)
        {
            _openClock.Reset();
            return;
        }

        _openTile!.Child = OpeningTile(info);
        _openTitle!.Text = info is null ? Strings.Get("Scan_Opening") : Strings.Format("Scan_OpeningName", DisplayName(info.RootPath));
        _openDetail!.Text = info is null ? string.Empty : Strings.Format("Scan_OpeningFrom", SizeFormatter.Format(info.Bytes), Ago(info.ScannedUtc));
        _openDetail.IsVisible = info is not null;
        // Without a header there is no total to count toward, so the bar only shows that something is happening.
        _openBar!.IsIndeterminate = info is null || info.FileCount <= 0;
        _openBar.Value = 0;
        _openPercent!.Text = _openBar.IsIndeterminate ? string.Empty : 0d.ToString("P0", System.Globalization.CultureInfo.CurrentCulture);
        _openFiles!.Text = string.Empty;
        _openLeft!.Text = string.Empty;
        _openClock.Restart();
        StatusText.Text = Strings.Get("Scan_Opening");
    }

    /// <summary>The mark on the opening card: the drive's cube, as full as the drive was when it was scanned, or a folder.</summary>
    /// <param name="info">The header of the scan being opened; null gives the map icon.</param>
    /// <returns>The mark, centered in its tile.</returns>
    private Control OpeningTile(ScanFileInfo? info)
    {
        Control mark;
        if (info is { FreeBytes: > 0 } && info.Bytes + info.FreeBytes > 0)
        {
            double fraction = Math.Clamp(info.Bytes / (double)(info.Bytes + info.FreeBytes), 0, 1);
            mark = DriveTile(DriveKinds.TintColor(DriveKinds.Detect(info.RootPath)), fraction, FullnessAlarm(fraction), 52);
        }
        else
        {
            mark = Icons.Make(info is null ? "Treemap" : "Folder", 28, "Accent");
        }
        mark.HorizontalAlignment = HorizontalAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Center;

        return mark;
    }

    /// <summary>Moves the opening card on: the bar, the percentage, the files read, and how long is left once that can be told.</summary>
    /// <param name="files">The files read so far.</param>
    /// <param name="total">The files the scan holds, from its header; 0 when unknown.</param>
    private void ShowOpeningProgress(int files, int total)
    {
        // A report can arrive after the card has closed.
        if (!_opening || total <= 0 || _openBar is null)
        {
            return;
        }

        double fraction = Math.Clamp(files / (double)total, 0, 1);
        _openBar.Value = fraction;
        _openPercent!.Text = fraction.ToString("P0", System.Globalization.CultureInfo.CurrentCulture);
        _openFiles!.Text = Strings.Format("Scan_OpeningFiles", Math.Min(files, total), total);

        // An estimate from the first moments jumps about, so it waits for a second and a tenth of the file.
        double elapsed = _openClock.Elapsed.TotalSeconds;
        double left = fraction > 0 ? elapsed * (1 - fraction) / fraction : 0;
        _openLeft!.Text = elapsed >= 1 && fraction >= 0.1 && left >= 1
            ? Strings.Format("Scan_OpeningLeft", (int)Math.Ceiling(left))
            : string.Empty;
    }

    /// <summary>Save as: writes the current scan to a file the user names, with its original scan time and method.</summary>
    private async Task SaveScanAsAsync()
    {
        if (_root is null)
        {
            return;
        }
        string suggestedName = DisplayName(_root.FullPath).Replace(':', ' ').Trim();
        string? savePath = await this.PickSavePathAsync(
            Strings.Get("Dialog_SaveScan"),
            $"{suggestedName} {DateTime.Now:yyyy-MM-dd}{ScanFile.Extension}",
            ScanFileType.Name,
            ScanFile.Extension.TrimStart('.'),
            startFolder: ScanFile.Folder);
        if (savePath is null)
        {
            return;
        }

        FsNode root = _root;
        DateTime scannedUtc = _scanTimeUtc == default ? DateTime.UtcNow : _scanTimeUtc;
        string method = ScanSignature();
        try
        {
            await Task.Run(() => ScanFile.Save(root, savePath, scannedUtc, method));
            StatusText.Text = Strings.Format("Status_Saved", savePath);
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            await Dialog.Error(this, Strings.Get("Dialog_SaveScan"), ex.Message);
        }
    }

    /// <summary>Compare with: picks a scan file and makes it the baseline; nothing without a scan or while one runs.</summary>
    private async Task CompareWithAsync()
    {
        if (_root is null || _scanCts is not null)
        {
            return;
        }
        string? scanFilePath = await PickScanFileAsync(Strings.Get("Dialog_CompareScan"));
        if (scanFilePath is null)
        {
            return;
        }
        await CompareWithFileAsync(scanFilePath);
    }

    /// <summary>Sets a saved scan as the current baseline and opens the Changes view.</summary>
    /// <param name="scanFilePath">The scan file to compare against; it may be of another root, in which case the status line says so.</param>
    private async Task CompareWithFileAsync(string scanFilePath)
    {
        if (_root is null || _scanCts is not null)
        {
            return;
        }
        FsNode root = _root;
        try
        {
            // The automatic compare skips a scan made differently; a chosen one is compared after a warning.
            string currentSignature = CurrentSignature();
            ScanFileInfo? chosenInfo = ScanFile.Peek(scanFilePath);
            if (chosenInfo is not null && IsThisScan(chosenInfo, root))
            {
                // Its own save, the automatic one or one the user made: nothing can have changed, so the reward is an achievement.
                Achievements.Current.Unlock(Achievement.MirrorMirror);
                await Dialog.Card(this, AchievementName(Achievement.MirrorMirror), AchievementCard(Achievement.MirrorMirror, MirrorBadgeText(DisplayName(root.FullPath))), Strings.Get("Dialog_CompareSelfMessage"));
                return;
            }
            if (chosenInfo is not null && !Comparable(chosenInfo.Method, currentSignature))
            {
                bool compareAnyway = await Dialog.Confirm(this,
                    Strings.Get("Dialog_CompareDifferentTitle"),
                    Strings.Format("Dialog_CompareDifferentMessage", chosenInfo.Method, currentSignature),
                    Strings.Get("Dialog_CompareAnyway"));
                if (!compareAnyway || !ReferenceEquals(_root, root))
                {
                    return;
                }
            }

            (ScanFileInfo baselineInfo, ScanComparison comparison) = await Task.Run(() =>
            {
                (FsNode baselineRoot, ScanFileInfo info) = ScanFile.Load(scanFilePath, addFreeSpace: false);
                return (info, ScanCompare.Apply(root, baselineRoot));
            });

            // The scan may have been replaced while the file loaded.
            if (!ReferenceEquals(_root, root))
            {
                return;
            }

            _baselineInfo = baselineInfo;
            _comparison = comparison;
            UpdateCompareUi();
            Treemap.Refresh();
            RefreshTopList();
            InvalidateInsights();
            RefreshInsights();
            ChangesView.DropRows();
            ShowView(MainView.Changes);

            bool sameRoot = string.Equals(Path.GetFullPath(baselineInfo.RootPath), Path.GetFullPath(root.FullPath), StringComparison.OrdinalIgnoreCase);
            StatusText.Text = sameRoot
                ? Strings.Format("Status_Comparing", Ago(baselineInfo.ScannedUtc))
                : Strings.Format("Status_ComparingOtherRoot", baselineInfo.RootPath);
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is InvalidDataException)
        {
            await Dialog.Error(this, Strings.Get("Dialog_CouldNotOpenScan"), ex.Message);
        }
    }

    /// <summary>Whether a saved scan is a save of the scan on screen.</summary>
    /// <param name="info">The saved scan's header.</param>
    /// <param name="root">The tree on screen.</param>
    /// <returns>True when the root path and the scan time both match; a rescan has a new time, so only this scan's own saves match.</returns>
    private bool IsThisScan(ScanFileInfo info, FsNode root)
    {
        bool sameRoot = string.Equals(Path.GetFullPath(info.RootPath), Path.GetFullPath(root.FullPath), StringComparison.OrdinalIgnoreCase);
        return sameRoot && info.ScannedUtc == _scanTimeUtc;
    }

    /// <summary>Drops the baseline: clears the change marks from the tree and every view that showed them.</summary>
    private void StopComparing()
    {
        if (_root is null)
        {
            return;
        }
        ScanCompare.Clear(_root);
        _baselineInfo = null;
        _comparison = null;
        ChangesView.DropRows();
        UpdateCompareUi();
        Treemap.Refresh();
        RefreshTopList();
        InvalidateInsights();
        RefreshInsights();
        StatusText.Text = Strings.Get("Status_ComparisonCleared");
    }

    private void OpenScan_Click(object? sender, RoutedEventArgs e) => _ = OpenScanAsync();
}
