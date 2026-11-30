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
            File.Copy(autoSavePath, previousSavePath, overwrite: true);
        }
        ScanFile.Save(root, autoSavePath, scannedUtc, method);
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
        ShowOpening(true, OpeningDetail(scanFilePath));
        try
        {
            (FsNode root, ScanFileInfo info) = await Task.Run(() => ScanFile.Load(scanFilePath));
            ShowLoadedScan(root, info, null, null, Strings.Get("Status_OpenedVerb"));
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is InvalidDataException)
        {
            problem = ex.Message;
        }
        finally
        {
            ShowOpening(false);
        }
        if (problem is not null)
        {
            await Dialog.Error(this, Strings.Get("Dialog_CouldNotOpenScan"), problem);
        }
    }

    private Grid? _openBusy;   // the dim and the card over the window while a saved scan is read
    private TextBlock? _openBusyDetail;
    private bool _opening;

    /// <summary>Shows or hides the card that says a saved scan is being opened, over a dim that keeps the screen behind it out of reach.
    /// Reading a big scan takes seconds, and without the card the window looks frozen after the click.</summary>
    /// <param name="on">True shows the card and a wait cursor and refuses a second open; false puts things back.</param>
    /// <param name="detail">Which scan is being opened, shown under the title; empty hides the line.</param>
    private void ShowOpening(bool on, string detail = "")
    {
        if (_openBusy is null)
        {
            Icon icon = Icons.Make("Treemap", 20, "Accent");
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.VerticalAlignment = VerticalAlignment.Center;
            var tile = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(10), Child = icon, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 16, 0) };
            tile.Bind(Border.BackgroundProperty, this.GetResourceObservable("Control"));

            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3 };
            words.Children.Add(new TextBlock { Text = Strings.Get("Scan_Opening"), FontSize = FontSizes.Subheading, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            _openBusyDetail = new TextBlock { FontSize = FontSizes.Body, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } };
            words.Children.Add(_openBusyDetail);

            var top = new DockPanel();
            DockPanel.SetDock(tile, Dock.Left);
            top.Children.Add(tile);
            top.Children.Add(words);

            var stack = new StackPanel { Spacing = 18 };
            stack.Children.Add(top);
            stack.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 4, MinHeight = 4, Minimum = 0, Maximum = 1, CornerRadius = new CornerRadius(2) });

            var card = new Border
            {
                Child = stack,
                Width = 420,
                Padding = new Thickness(22, 20, 22, 22),
                CornerRadius = new CornerRadius(12),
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
        _openBusyDetail!.Text = detail;
        _openBusyDetail.IsVisible = detail.Length > 0;
        _openBusy.IsVisible = on;
        Cursor = on ? new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Wait) : null;
        if (on)
        {
            StatusText.Text = Strings.Get("Scan_Opening");
        }
    }

    /// <summary>The line under "Opening the scan…": what the file holds, from its header.</summary>
    /// <param name="scanFilePath">The scan file about to be read.</param>
    /// <returns>"C: · 487.77 GB · 5 minutes ago", or empty when the header cannot be read.</returns>
    private static string OpeningDetail(string scanFilePath) => ScanFile.Peek(scanFilePath) is { } info
        ? DisplayName(info.RootPath) + " · " + SizeFormatter.Format(info.Bytes) + " · " + Ago(info.ScannedUtc)
        : string.Empty;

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
