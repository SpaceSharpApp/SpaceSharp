using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Views;

/// <summary>The filter panel: the name box, the match line and keeping the drawer in step with the filter text.</summary>
internal sealed partial class FilterPanel
{
    /// <summary>A small, semibold, dim section heading used by both faces.</summary>
    /// <param name="text">The heading text.</param>
    /// <returns>The styled text block.</returns>
    private static TextBlock PanelHeading(string text) =>
        new()
        {
            Text = text,
            FontSize = FontSizes.Small,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 2, 0, 0),
            Classes = { "dim" }
        };

    /// <summary>A search box for the name part of the filter, with a magnifier at the left and Escape/Enter handling.</summary>
    /// <param name="placeholder">The hint shown while the box is empty.</param>
    /// <param name="height">Height in device-independent pixels, also set as the minimum so the box does not grow.</param>
    /// <returns>The box; every text change goes through <see cref="NameBoxChanged"/>.</returns>
    private TextBox NameBox(string placeholder, double height)
    {
        var nameBox = new TextBox
        {
            Height = height,
            MinHeight = height,
            PlaceholderText = placeholder,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(7, 0, 10, 0)
        };
        Icon glyph = Icons.Make("Search", 13, "TextDim");
        glyph.Margin = new Thickness(10, 0, 0, 0);
        glyph.HorizontalAlignment = HorizontalAlignment.Left;
        nameBox.InnerLeftContent = glyph;

        nameBox.TextChanged += (_, _) => NameBoxChanged(nameBox);
        nameBox.AddHandler(InputElement.KeyDownEvent, NameBox_KeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        return nameBox;
    }

    /// <summary>Applies a change to the filter spec and writes it back to the text.</summary>
    /// <param name="change">Edits the spec parsed from the current text in place; skipped entirely while <see cref="Sync"/> is running.</param>
    private void WriteSpec(Action<FilterSpec> change)
    {
        if (_syncingFilterUi)
        {
            return;
        }

        FilterSpec spec = CurrentSpec;
        change(spec);
        WriteFilterText(spec);
    }

    /// <summary>Writes the spec to the hidden filter box when it differs, so the box's own change handler runs once.</summary>
    /// <param name="spec">The spec to serialize with <see cref="FilterSpec.ToText"/>.</param>
    private void WriteFilterText(FilterSpec spec)
    {
        string text = spec.ToText();
        if (text != (_box.Text ?? string.Empty))
        {
            _box.Text = text;
        }
    }

    /// <summary>Handles name box input, which may contain full filter syntax.</summary>
    /// <param name="nameBox">The rail's or the drawer's name box; its text replaces the spec's patterns and words, and any condition typed as syntax overrides the matching control.</param>
    private void NameBoxChanged(TextBox nameBox)
    {
        if (_syncingFilterUi)
        {
            return;
        }

        // The name box owns the patterns and words; a condition typed as syntax sets the matching control, and one that
        // is deleted from the text is taken back, so "videos over 1GB" edited to "over 500MB" no longer keeps Video.
        var typed = FilterSpec.Parse(nameBox.Text ?? string.Empty);
        FilterSpec spec = CurrentSpec;
        spec.Retype(ReferenceEquals(_typedBox, nameBox) ? _typed : null, typed);
        _typedBox = nameBox;
        _typed = typed;

        WriteFilterText(spec);
    }

    /// <summary>Called when a name box's text is replaced by the filter's own words: the box no longer holds typed syntax.</summary>
    /// <param name="nameBox">The box that was rewritten.</param>
    private void ForgetTyped(TextBox nameBox)
    {
        if (ReferenceEquals(_typedBox, nameBox))
        {
            _typedBox = null;
            _typed = null;
        }
    }

    private void NameBox_KeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                if (!string.IsNullOrEmpty(_box.Text))
                {
                    _box.Text = string.Empty;
                }
                else
                {
                    _drawer.IsVisible = false;
                }
                Host.FocusMap();
                e.Handled = true;
                break;
            case Key.Enter:
                Host.ApplyFilterNow();
                Host.FocusMap();
                e.Handled = true;
                break;
        }
    }

    /// <summary>Updates every filter control from the filter text.</summary>
    internal void Sync()
    {
        _syncingFilterUi = true;
        try
        {
            FilterSpec spec = CurrentSpec;
            bool isActive = !spec.IsEmpty;
            int conditionCount = CountConditions(spec);
            string nameText = string.Join(" ", spec.Patterns.Concat(spec.Words));

            string toggleText = conditionCount == 0 ? Strings.Get("Main_Filter") : Strings.Format("Filter_ToggleCount", conditionCount);
            _toggle.Content = Icons.WithText("Filter", toggleText);
            _toggle.Classes.Set("outline-accent", isActive);
            _toggle.Padding = new Thickness(8, 0, 10, 0);

            string infoText = FilterInfoText(spec, isActive);
            bool canSelect = Result is { FileCount: > 0 };

            SyncDrawer(spec, nameText, infoText, isActive, canSelect);
        }
        finally
        {
            _syncingFilterUi = false;
        }
    }

    /// <summary>How many of the five condition groups (type, size, age, kind, name) the spec uses; shown on the toggle button.</summary>
    /// <param name="spec">The current filter.</param>
    /// <returns>0 for an empty filter, up to 5.</returns>
    private static int CountConditions(FilterSpec spec)
    {
        int count = 0;
        if (spec.Types.Count > 0)
        {
            count++;
        }
        if (spec.MinBytes is not null || spec.MaxBytes is not null)
        {
            count++;
        }
        if (spec.OlderThanDays is not null || spec.NewerThanDays is not null)
        {
            count++;
        }
        if (spec.Kind != ItemKind.Any)
        {
            count++;
        }
        if (spec.Patterns.Count + spec.Words.Count > 0)
        {
            count++;
        }

        return count;
    }

    /// <summary>The match line: the spec in words before a scan, otherwise the match count and size, or "nothing matches".</summary>
    /// <param name="spec">The current filter, described in words when no scan is loaded.</param>
    /// <param name="isActive">False for an empty filter, which has no match line.</param>
    /// <returns>The text for the rail's info block and the drawer footer; empty when the filter is not active.</returns>
    private string FilterInfoText(FilterSpec spec, bool isActive)
    {
        if (!isActive)
        {
            return string.Empty;
        }
        if (Host.Root is null)
        {
            return spec.Describe();
        }
        if (Result is null || Result.FileCount == 0)
        {
            return Strings.Get("Filter_NothingMatchesShort");
        }

        return Strings.Format("Filter_MatchCount", Result.FileCount, SizeFormatter.Format(Result.Bytes));
    }

    /// <summary>Updates the drawer's tiles, share bar, scales and footer from the spec, when the drawer has been built.</summary>
    /// <param name="spec">The current filter.</param>
    /// <param name="nameText">The patterns and words joined with spaces, for the name box; not written while the box has focus.</param>
    /// <param name="infoText">The match line from <see cref="FilterInfoText"/>; an empty one shows "no filter" in the footer.</param>
    /// <param name="isActive">True when the filter is not empty; enables the Clear button.</param>
    /// <param name="canSelect">True when the filter matched at least one file; enables the Select button.</param>
    private void SyncDrawer(FilterSpec spec, string nameText, string infoText, bool isActive, bool canSelect)
    {
        // The drawer's controls are all built together, so one null check covers them.
        if (_drawerName is null)
        {
            return;
        }

        // Leave the box alone while the user types in it.
        if ((_drawerName.Text ?? string.Empty) != nameText && !_drawerName.IsFocused)
        {
            _drawerName.Text = nameText;
            ForgetTyped(_drawerName);
        }

        SyncTypes(spec);
        SyncCharts(spec);

        int kindIndex = spec.Kind switch
        {
            ItemKind.Files => 1,
            ItemKind.Folders => 2,
            _ => 0
        };
        for (int i = 0; i < _drawerKinds.Count; i++)
        {
            _drawerKinds[i].IsChecked = i == kindIndex;
        }

        // A set filter is named in the accent; "no filter" is a plain remark, not something to act on.
        bool filterSet = infoText.Length > 0;
        _drawerInfo!.Text = filterSet ? infoText : Strings.Get("Filter_NoFilter");
        _drawerInfo.FontWeight = filterSet ? FontWeight.SemiBold : FontWeight.Normal;
        _drawerInfo.Classes.Set("accent", filterSet);
        _drawerInfo.Classes.Set("dim", !filterSet);
        _drawerSelect!.IsEnabled = canSelect;
        _drawerClear.IsEnabled = isActive;
    }

    /// <summary>Brings the type list up to date: the rows in order of size, largest first, each with its tick, its bar against
    /// the largest type and its size. Only the largest few show until the list is opened; a ticked type always shows.</summary>
    /// <param name="spec">The current filter; its types are the ticked rows.</param>
    private void SyncTypes(FilterSpec spec)
    {
        List<TypeShare>? shares = Host.TypeShares;
        long BytesOf(FileCategory category) => shares?.FirstOrDefault(share => share.Category == category)?.Bytes ?? 0;

        var ordered = Enum.GetValues<FileCategory>().OrderByDescending(BytesOf).ToList();
        long largest = Math.Max(1, ordered.Count > 0 ? BytesOf(ordered[0]) : 0);
        int hidden = 0;
        for (int i = 0; i < ordered.Count; i++)
        {
            FileCategory category = ordered[i];
            (CheckBox row, Border bar, TextBlock sizeText) = _drawerTypes[category];
            long bytes = BytesOf(category);
            row.IsChecked = spec.Types.Contains(category);
            bar.Child = ViewParts.Bar(bytes / (double)largest, CategoryBrush(category), 8, 2);
            sizeText.Text = shares is null ? string.Empty : SizeFormatter.Format(bytes);
            row.IsVisible = _typesExpanded || i < TypesShown || row.IsChecked == true;
            if (!row.IsVisible)
            {
                hidden++;
            }
            // The panel's order follows the sizes, which change from scan to scan.
            if (_typeList!.Children.IndexOf(row) != i)
            {
                _typeList.Children.Remove(row);
                _typeList.Children.Insert(i, row);
            }
        }
        _typesMore!.IsVisible = _typesExpanded || hidden > 0;
        _typesMore.Content = _typesExpanded ? Strings.Get("Filter_FewerTypes") : Strings.Format("Filter_MoreTypes", hidden);
    }

    /// <summary>Brings the two charts up to date: their bars from the scan, their handles and readouts from the filter. The bars
    /// are added up off the window's thread the first time a scan is seen, and the charts show their handles alone until then.</summary>
    /// <param name="spec">The current filter.</param>
    private void SyncCharts(FilterSpec spec)
    {
        FsNode? root = Host.Root;
        SizeMeasure measure = Host.Measure;
        if (root is null)
        {
            _spreadCts?.Cancel();
            _spread = null;
            _spreadFor = null;
        }
        else if (_spreadFor is not { } kept || !ReferenceEquals(kept.Root, root) || kept.Measure != measure)
        {
            _spread = null;
            _spreadFor = (root, measure);
            LoadSpreadAsync(root, measure).Detach();
        }

        IBrush sizeColor = new SolidColorBrush(Host.Scheme.FolderColors[0]);
        IBrush ageColor = new SolidColorBrush(Host.Scheme.FolderColors[Math.Min(1, Host.Scheme.FolderColors.Count - 1)]);
        _sizeBars!.Bar = sizeColor;
        _ageBars!.Bar = ageColor;
        _sizeBars.Values = _spread is null ? Array.Empty<double>() : _spread.BySize.Select(bytes => (double)bytes).ToArray();
        _ageBars.Values = _spread is null ? Array.Empty<double>() : _spread.ByAge.Select(bytes => (double)bytes).ToArray();

        (int sizeLow, int sizeHigh) = FileSpreads.Places(FileSpreads.SizeEdges, spec.MinBytes, spec.MaxBytes);
        _sizeBars.SetRange(sizeLow, sizeHigh);
        string sizeText = (spec.MinBytes, spec.MaxBytes) switch
        {
            ({ } atLeast, { } below) => Strings.Format("Filter_Between", SizeFormatter.Format(atLeast), SizeFormatter.Format(below)),
            ({ } atLeast, null) => Strings.Format("Filter_Over", SizeFormatter.Format(atLeast)),
            (null, { } below) => Strings.Format("Filter_Under", SizeFormatter.Format(below)),
            _ => Strings.Get("Filter_AnySize")
        };
        SetReadout(_sizeValue!, sizeText, spec.MinBytes is not null || spec.MaxBytes is not null);

        (int ageLow, int ageHigh) = FileSpreads.Places(FileSpreads.AgeEdges, spec.OlderThanDays, spec.NewerThanDays);
        _ageBars.SetRange(ageLow, ageHigh);
        string ageText = (spec.OlderThanDays, spec.NewerThanDays) switch
        {
            ({ } older, { } newer) => Strings.Format("Filter_AgoBetween", FilterSpec.PeriodLocalized(older), FilterSpec.PeriodLocalized(newer)),
            ({ } older, null) => Strings.Format("Filter_AgoMore", FilterSpec.PeriodLocalized(older)),
            (null, { } newer) => Strings.Format("Filter_AgoWithin", FilterSpec.PeriodLocalized(newer)),
            _ => Strings.Get("Filter_AnyTime")
        };
        SetReadout(_ageValue!, ageText, spec.OlderThanDays is not null || spec.NewerThanDays is not null);
    }

    /// <summary>Adds up a scan's bytes by file size and age for the charts, off the window's thread, and shows them when done.
    /// A scan that has been replaced meanwhile is dropped.</summary>
    /// <param name="root">The scan's root.</param>
    /// <param name="measure">The size files are classed and counted by.</param>
    private async Task LoadSpreadAsync(FsNode root, SizeMeasure measure)
    {
        _spreadCts?.Cancel();
        var cts = new CancellationTokenSource();
        _spreadCts = cts;
        DateTime now = DateTime.UtcNow;
        FileSpread? spread = await Task.Run(() => FileSpreads.Compute(root, measure, now, cts.Token));
        if (spread is null || cts.IsCancellationRequested || _spreadFor is not { } wanted || !ReferenceEquals(wanted.Root, root) || wanted.Measure != measure)
        {
            return;
        }
        _spread = spread;
        Sync();
    }

    /// <summary>Writes a chart's readout, in the accent when the filter has that bound and dim when it does not.</summary>
    /// <param name="valueText">The readout beside the chart's heading.</param>
    /// <param name="text">The words, such as "Over 1 GB" or "Any size".</param>
    /// <param name="isSet">True when the spec has this bound.</param>
    private static void SetReadout(TextBlock valueText, string text, bool isSet)
    {
        valueText.Text = text;
        valueText.Classes.Set("accent", isSet);
        valueText.Classes.Set("dim", !isSet);
    }

    /// <summary>The current palette's brush for a file type.</summary>
    /// <param name="category">Any file type; every palette defines a color for each.</param>
    /// <returns>The brush from <c>Host.Scheme</c>.</returns>
    private IBrush CategoryBrush(FileCategory category) =>
        Host.Scheme.Categories.First(categoryColor => categoryColor.Category == category).Brush;

    /// <summary>Repaints the type bars and the two charts after a palette change.</summary>
    internal void RecolorSwatches()
    {
        if (_drawerTypes.Count > 0)
        {
            Sync();
        }
    }
}
