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

/// <summary>What the Export window is offered from the open scan, and opening it.</summary>
public partial class MainWindow
{
    /// <summary>What the Export window can write, given the current scan: the picked folder's items, everything under it, the largest
    /// files, the filter's matches when a filter is on, and the changes when a compared scan is loaded.</summary>
    /// <param name="folder">The folder the menu was opened on (a file's folder for a file), or null for the focused folder or the root.</param>
    /// <returns>The sources in picker order; empty without a scan.</returns>
    private List<ExportSource> ExportSources(FsNode? folder)
    {
        var sources = new List<ExportSource>();
        if (_root is null)
        {
            return sources;
        }
        FsNode root = _root;
        FsNode home = folder ?? Treemap.FocusedFolder ?? root;
        SizeMeasure measure = Treemap.SizeMode;
        string homeName = DisplayName(home.FullPath);

        sources.Add(new ExportSource(Strings.Format("Export_Source_Folder", homeName), homeName,
            () => home.Children.Where(child => child.IsReal).OrderByDescending(child => child.SizeFor(measure)).ToList()));
        sources.Add(new ExportSource(Strings.Format("Export_Source_Under", homeName), homeName + " all",
            () => home.DescendantDirectories().Where(directory => !ReferenceEquals(directory, home))
                .Concat(home.DescendantFiles()).OrderByDescending(node => node.SizeFor(measure)).ToList()));
        sources.Add(new ExportSource(Strings.Get("Export_Source_Largest"), "largest-files",
            () => root.DescendantFiles().OrderByDescending(file => file.SizeFor(measure)).Take(1000).ToList()));
        if (_filterResult is not null && _filter is { } filter)
        {
            FilterResult result = _filterResult;
            sources.Add(new ExportSource(Strings.Get("Export_Source_Matches"), "filter-matches",
                () => result.Matches.Where(match => !match.IsDirectory && filter.Matches(match)).OrderByDescending(match => match.SizeFor(measure)).ToList()));
        }
        if (HasBaseline && root.HasBaseline)
        {
            sources.Add(new ExportSource(Strings.Get("Export_Source_Changes"), "changes",
                () => root.DescendantDirectories().Where(directory => !ReferenceEquals(directory, root))
                    .Concat(root.DescendantFiles())
                    .Where(node => node.BaselineSize is null || node.ChangeFor(measure) != 0)
                    .OrderByDescending(node => Math.Abs(node.ChangeFor(measure))).Take(5000).ToList()));
        }
        return sources;
    }

    /// <summary>Opens the Export window on one of its sources.</summary>
    /// <param name="folder">The folder the request is about, or null.</param>
    /// <param name="initial">The source to start on: 0 for the folder's items, or the index <see cref="ExportSources"/> gives the one wanted.</param>
    private async Task OpenExportAsync(FsNode? folder, int initial = 0)
    {
        List<ExportSource> sources = ExportSources(folder);
        if (sources.Count == 0 || _root is null)
        {
            return;
        }
        long scanBytes = _root.SizeFor(Treemap.SizeMode) - (_root.FreeSpaceNode?.SizeFor(Treemap.SizeMode) ?? 0);
        await new ExportWindow(this, sources, initial, Treemap.SizeMode, scanBytes).ShowModal(this);
    }

    /// <summary>Opens Export on the changes, from the Changes view's button.</summary>
    private void ExportChanges()
    {
        List<ExportSource> sources = ExportSources(null);
        int index = sources.FindIndex(source => source.FileStem == "changes");
        if (index >= 0)
        {
            OpenExportAsync(null, index).Detach();
        }
    }

    /// <summary>Puts a line in the status bar, for windows that report back to the main one.</summary>
    /// <param name="text">The line.</param>
    internal void ShowStatus(string text) => StatusText.Text = text;
}
