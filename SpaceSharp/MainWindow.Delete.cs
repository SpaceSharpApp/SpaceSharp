using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Scanning;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>Deleting from the main window: to the Recycle Bin or for good, the question asked first, and following up in the tree and the views.</summary>
public partial class MainWindow
{
    private readonly BusyPanel _deleteBusy = new();   // progress and Stop over the map's corner while a delete runs
    private CancellationTokenSource? _deleteStop;      // set while a delete runs; Stop cancels it between items

    /// <summary>Moves nodes to the recycle bin after confirmation, skipping files that changed since the scan, and removes from the tree only what is really gone.</summary>
    /// <remarks>The confirmation is skipped by Settings › Behavior › Confirm before moving to the Recycle Bin, except when an item sits in a program place: those always ask, and the question says so.</remarks>
    /// <param name="nodes">The selection; clusters, the free-space box, the scan root and anything inside another selected folder are left out. Nothing happens during a scan or another delete.</param>
    /// <param name="knownSafe">True for the Safe to clear places, which are caches and temp folders chosen by name: no program-place warning, since the warning would name the very folders the row exists to clear.</param>
    private async Task DeleteNodes(IReadOnlyList<FsNode> nodes, bool knownSafe = false)
    {
        if (_scanCts is not null || _deleteStop is not null)
        {
            return;
        }
        var candidates = nodes
            .Where(node => node.IsReal && node.Parent is not null && !ReferenceEquals(node, Treemap.Root))
            .ToList();
        // A selected item inside another selected folder goes with that folder.
        var items = candidates
            .Where(node => !candidates.Any(other => !ReferenceEquals(other, node) && other.IsAncestorOf(node)))
            .ToList();
        if (items.Count == 0)
        {
            return;
        }

        // A note that says Keep asks first, before the usual question.
        if (!await ConfirmKeepNotesAsync(items))
        {
            return;
        }

        SizeMeasure measure = Treemap.SizeMode;
        long total = items.Sum(node => node.SizeFor(measure));
        string size = SizeFormatter.Format(total);
        int inProgramPlaces = knownSafe ? 0 : items.Count(EmptyFolders.IsProgramPlace);
        if ((_settings.ConfirmDelete || inProgramPlaces > 0) && !await ConfirmDeleteAsync(items, size, inProgramPlaces))
        {
            if (inProgramPlaces > 0)
            {
                Store.Unlock(Achievement.SecondThoughts);
            }
            return;
        }

        // Files changed since the scan are skipped and reported.
        var changed = items.Where(node => !node.IsDirectory && !MatchesScan(node)).ToList();
        var toSend = items.Except(changed).ToList();
        string? error = null;
        bool allSent = true;
        if (toSend.Count > 0)
        {
            // Off the UI thread, with the panel's progress and Stop; a stop keeps what was already sent and is not an error.
            _deleteStop = new CancellationTokenSource();
            CancellationToken token = _deleteStop.Token;
            _deleteBusy.Start(Strings.Get("Dup_Moving"), toSend.Count, Strings.Get("Main_DeleteProgress"));
            IProgress<int> progress = new Progress<int>(done => _deleteBusy.Report(done));
            var paths = toSend.Select(node => node.FullPath).ToList();
            string? sendError = null;
            try
            {
                allSent = await Task.Run(() => Trash.TrySend(paths, out sendError, progress, token));
            }
            catch (Exception ex) when (ex.IsFileSystemFailure() || ex is InvalidOperationException)
            {
                sendError = ex.Message;
                allSent = false;
            }
            error = sendError;
            allSent |= token.IsCancellationRequested && error is null;
            _deleteStop = null;
            _deleteBusy.IsVisible = false;
        }
        if (changed.Count > 0)
        {
            string names = string.Join("\n", changed.Take(4).Select(node => Strings.Format("Delete_Changed", node.FullPath)));
            if (changed.Count > 4)
            {
                names += Strings.Format("Delete_AndMore", changed.Count - 4);
            }
            error = error is null ? names : error + "\n" + names;
            allSent = false;
        }

        int gone = await AfterDeletionAsync(items, measure, allSent, error, removed => removed == 1 ? Strings.Format("Status_MovedOne", size) : Strings.Format("Status_MovedMany", removed, size));
        if (knownSafe && gone > 0)
        {
            Store.Unlock(Achievement.Housekeeper);
        }
    }

    /// <summary>Deletes for good, skipping the Recycle Bin, with the long-path form that reaches folders Explorer cannot open; asks first.</summary>
    /// <param name="nodes">The items; folders take their contents, and an item inside another selected folder goes with that folder.</param>
    private async Task DeletePermanentlyAsync(IReadOnlyList<FsNode> nodes)
    {
        if (_scanCts is not null || _deleteStop is not null)
        {
            return;
        }
        var candidates = nodes.Where(node => node.IsReal && node.Parent is not null && !ReferenceEquals(node, Treemap.Root)).ToList();
        var items = candidates.Where(node => !candidates.Any(other => !ReferenceEquals(other, node) && other.IsAncestorOf(node))).ToList();
        if (items.Count == 0)
        {
            return;
        }

        SizeMeasure measure = Treemap.SizeMode;
        string size = SizeFormatter.Format(items.Sum(node => node.SizeFor(measure)));
        string what = items.Count == 1
            ? items[0].IsDirectory ? Strings.Format("Delete_WhatFolder", items[0].Name, items[0].FileCount, size) : Strings.Format("Delete_WhatFile", items[0].Name, size)
            : Strings.Format("Delete_WhatMany", items.Count, items.Sum(node => node.FileCount), size);
        int inProgramPlaces = items.Count(EmptyFolders.IsProgramPlace);
        bool confirmed = await Dialog.Confirm(this,
            Strings.Get("Delete_PermanentTitle"),
            Strings.Format("Delete_PermanentQuestion", what, string.Empty).TrimEnd(),
            DeleteConfirmBody(inProgramPlaces > 0 ? Strings.Format("Delete_ProgramForGood", inProgramPlaces) : null, items, measure),
            Strings.Get("Delete_PermanentButton"),
            danger: true);
        if (!confirmed)
        {
            if (inProgramPlaces > 0)
            {
                Store.Unlock(Achievement.SecondThoughts);
            }
            return;
        }

        // Off the UI thread, with progress and Stop: a loop hundreds of levels deep takes a while to walk and delete. Stop ends it between items.
        _deleteStop = new CancellationTokenSource();
        CancellationToken token = _deleteStop.Token;
        _deleteBusy.Start(Strings.Get("Main_Deleting"), items.Count, Strings.Get("Main_DeleteProgress"));
        IProgress<int> progress = new Progress<int>(done => _deleteBusy.Report(done));
        var errors = new List<string>();
        await Task.Run(() =>
        {
            int done = 0;
            foreach (FsNode node in items)
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }
                if (!DeepDelete.TryDelete(node.FullPath, out string? itemError) && itemError is not null)
                {
                    errors.Add($"{PathLoops.Compact(node.FullPath, 160)}: {itemError}");
                }
                progress.Report(++done);
            }
        });
        _deleteStop = null;
        _deleteBusy.IsVisible = false;
        await AfterDeletionAsync(items, measure, errors.Count == 0, errors.Count == 0 ? null : string.Join("\n", errors), removed => Strings.Format("Status_DeletedForGood", removed, size));
    }

    /// <summary>Lets a tool window report items it moved to the Recycle Bin itself, so the tree, map and lists follow.</summary>
    /// <param name="items">The items that were sent; only those no longer on disk leave the tree.</param>
    /// <param name="statusText">The status line to show afterward.</param>
    internal Task RemovedFromDiskAsync(List<FsNode> items, string statusText) => AfterDeletionAsync(items, Treemap.SizeMode, true, null, _ => statusText);

    /// <summary>Keeps a duplicate search's result for the Insights row, as long as the same scan is open.</summary>
    /// <param name="root">The root that was searched; a result for a folder inside the scan is not kept.</param>
    /// <param name="result">What was found.</param>
    internal void DuplicatesFound(FsNode root, DuplicateResult result)
    {
        // A search of one folder says nothing about the scan as a whole, so it does not replace the scan's result.
        if (!ReferenceEquals(root, _root))
        {
            return;
        }
        _duplicateRoot = root;
        _duplicateResult = result;
        InvalidateInsights();
        RefreshInsights();
    }

    private FsNode? _duplicateRoot;
    private DuplicateResult? _duplicateResult;

    /// <summary>The last duplicate search of the open scan, or null when it was never searched or another scan is open.</summary>
    private DuplicateResult? DuplicatesForScan => _duplicateRoot is not null && ReferenceEquals(_duplicateRoot, _root) ? _duplicateResult : null;

    /// <summary>After a delete of either kind: drops what is really gone from the tree, refreshes every view, reports what was refused.</summary>
    /// <param name="items">The items that were sent for deletion.</param>
    /// <param name="measure">The size measure the freed bytes are counted in.</param>
    /// <param name="allSent">False shows the error dialog with <paramref name="error"/>.</param>
    /// <param name="error">What was refused and why; shown in the dialog's card.</param>
    /// <param name="status">The status line for the number of items that are gone.</param>
    /// <returns>How many of the items are gone from disk.</returns>
    private async Task<int> AfterDeletionAsync(List<FsNode> items, SizeMeasure measure, bool allSent, string? error, Func<int, string> status)
    {
        // Only what is really gone leaves the tree; the shell may have refused some items.
        long freed = 0;
        int removed = 0;
        foreach (FsNode node in items)
        {
            if (File.Exists(node.FullPath) || Directory.Exists(node.FullPath))
            {
                continue;
            }
            freed += node.Allocated;
            node.RemoveFromTree(measure);
            removed++;
        }
        _root?.RegisterFreedSpace(freed, measure);
        PruneBasket();

        Treemap.ClearSelection();
        Treemap.Refresh();
        BuildCrumbs();
        if (_filter is not null && !_filter.IsEmpty)
        {
            ApplyFilter();
        }
        RefreshTopList();
        BuildDrives();
        InvalidateInsights();
        RefreshInsights();
        UpdateScanStatus();

        if (!allSent)
        {
            await Dialog.Error(this, Strings.Get("Delete_ErrorTitle"), Strings.Get("Delete_Partial"), error);
        }
        StatusText.Text = status(removed);
        return removed;
    }

    /// <summary>Asks before moving the items to the recycle bin; the question names the one item or counts the many, and says how many sit in a program place.</summary>
    /// <param name="items">The items that would be deleted, at least one; the first eight paths are listed.</param>
    /// <param name="size">Their total size, already formatted for display.</param>
    /// <param name="inProgramPlaces">How many of the items sit inside Windows, a program, an app or a game folder; 0 adds no warning.</param>
    /// <returns>True when the user confirmed.</returns>
    private async Task<bool> ConfirmDeleteAsync(List<FsNode> items, string size, int inProgramPlaces)
    {
        string what;
        if (items.Count == 1)
        {
            FsNode item = items[0];
            what = item.IsDirectory
                ? Strings.Format("Delete_WhatFolder", item.Name, item.FileCount, size)
                : Strings.Format("Delete_WhatFile", item.Name, size);
        }
        else
        {
            what = Strings.Format("Delete_WhatMany", items.Count, items.Sum(node => node.FileCount), size);
        }
        return await Dialog.Confirm(this,
            Strings.Get("Delete_Title"),
            Strings.Format("Delete_Question", what, string.Empty).TrimEnd(),
            DeleteConfirmBody(inProgramPlaces > 0 ? Strings.Format("Delete_Program", inProgramPlaces) : null, items, Treemap.SizeMode),
            Strings.Get("Delete_Title"),
            danger: true);
    }

    /// <summary>The body of a delete question: a red note when items sit in program places, then the items as a list card.</summary>
    /// <param name="warning">The note's text, or null for none.</param>
    /// <param name="items">The items about to be deleted.</param>
    /// <param name="measure">The size each row shows.</param>
    /// <returns>The control for the dialog.</returns>
    private Control DeleteConfirmBody(string? warning, List<FsNode> items, SizeMeasure measure)
    {
        var body = new StackPanel { Spacing = 10 };
        if (warning is not null)
        {
            body.Children.Add(Dialog.WarningCard(this, warning));
        }
        body.Children.Add(DeleteList.Build(this, items, measure));
        return body;
    }

    /// <summary>True when the file on disk still matches the size and write time the scan recorded.</summary>
    /// <param name="node">A file node; a hard link duplicate is compared by its linked size.</param>
    /// <returns>False only when the file exists and differs; a missing or unreadable file counts as matching so the shell reports it instead. Write times within 2 s match.</returns>
    private static bool MatchesScan(FsNode node)
    {
        try
        {
            var info = new FileInfo(node.FullPath);
            if (!info.Exists)
            {
                return true;   // TrySend treats it as already gone
            }
            long size = node.IsHardLinkDuplicate ? node.LinkedSize : node.Size;
            if (info.Length != size)
            {
                return false;
            }
            // 2 s tolerance for FAT-style timestamp rounding
            return node.LastWriteUtc == DateTime.MinValue || Math.Abs((info.LastWriteTimeUtc - node.LastWriteUtc).Ticks) <= TimeSpan.TicksPerSecond * 2;
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is ArgumentException)
        {
            return true;   // let the shell report the error
        }
    }
}
