using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Views;

/// <summary>The filter panel: the drawer over the map. It shows the shape of the scan before anything is filtered: a small
/// chart of its bytes by file size and one by file age, each with a range to pick on it, and the file types as a list, largest
/// first, with a bar for each.</summary>
internal sealed partial class FilterPanel
{
    /// <summary>How many types the list shows before "Show more"; a ticked type further down is shown as well.</summary>
    private const int TypesShown = 8;
    private const double TileGap = 4;
    /// <summary>The widest size a row shows, to reserve room for: three digits, two decimals and the unit.</summary>
    private const string WidestSizeText = "999.99 GB";

    /// <summary>Builds the drawer once: name box, the size and age charts, the type list, the Show tiles, the quick filters, and
    /// the footer's info and Select button.</summary>
    private void BuildDrawer()
    {
        StackPanel body = _drawerContent;

        _drawerName = NameBox(Strings.Get("Filter_NamePlaceholder"), 30);
        _drawerName.Margin = new Thickness(0, 0, 0, 14);
        body.Children.Add(_drawerName);

        // Words under the size chart at every other edge, which is what fits; the age chart has room for all of its edges.
        var sizeLabels = new List<(int Place, string Text)>();
        for (int i = 0; i < FileSpreads.SizeEdges.Count; i += 2)
        {
            sizeLabels.Add((i + 1, SizeFormatter.Format(FileSpreads.SizeEdges[i])));
        }
        (_sizeBars, _sizeValue) = Chart(body, Strings.Get("Filter_SizeOfFile"), FileSpreads.SizeEdges.Count + 1, sizeLabels, (low, high) =>
        {
            (long? atLeast, long? below) = FileSpreads.Bounds(FileSpreads.SizeEdges, low, high);
            WriteSpec(edited =>
            {
                edited.MinBytes = atLeast;
                edited.MaxBytes = below;
            });
        });
        var ageLabels = AgeLabels.Select((label, index) => (index + 1, label)).ToList();
        (_ageBars, _ageValue) = Chart(body, Strings.Get("Filter_LastChanged"), FileSpreads.AgeEdges.Count + 1, ageLabels, (low, high) =>
        {
            (int? atLeast, int? below) = FileSpreads.Bounds(FileSpreads.AgeEdges, low, high);
            WriteSpec(edited =>
            {
                edited.OlderThanDays = atLeast;
                edited.NewerThanDays = below;
            });
        });

        BuildDrawerTypeSection(body);

        body.Children.Add(PanelHeading(Strings.Get("Filter_Show")));
        body.Children.Add(BuildDrawerKindTiles());
        body.Children.Add(BuildPresetButton());

        _drawerInfo = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Classes = { "accent" }
        };
        _drawerSelect = new Button { Classes = { "primary" }, Content = Strings.Get("Main_SelectMatches"), Height = 30, IsEnabled = false };
        _drawerSelect.Click += (_, _) => Host.SelectMatches();
        DockPanel.SetDock(_drawerSelect, Dock.Right);
        _drawerFooter.Children.Add(_drawerSelect);
        _drawerFooter.Children.Add(_drawerInfo);
    }

    /// <summary>Adds a heading with a readout on the right, and under it a chart with a range to pick.</summary>
    /// <param name="body">The panel the heading row and the chart are appended to.</param>
    /// <param name="heading">The section heading.</param>
    /// <param name="classes">How many bars the chart has.</param>
    /// <param name="labels">The words under the chart, each at a place.</param>
    /// <param name="onRange">Receives the two handles' places when the user moves one; not called when <see cref="SyncDrawer"/> moves them.</param>
    /// <returns>The chart and its readout.</returns>
    private (RangeBars Bars, TextBlock Value) Chart(Panel body, string heading, int classes, IReadOnlyList<(int Place, string Text)> labels, Action<int, int> onRange)
    {
        var valueText = new TextBlock { FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Bottom, Classes = { "dim" } };
        body.Children.Add(HeadingRow(heading, valueText));

        var bars = new RangeBars { BarCount = classes, Labels = labels, Margin = new Thickness(0, 8, 0, 14) };
        bars.SetRange(0, classes);
        bars.RangeChanged += (low, high) =>
        {
            if (!_syncingFilterUi)
            {
                onRange(low, high);
            }
        };
        ToolTip.SetTip(bars, Strings.Get("Filter_RangeTip"));
        body.Children.Add(bars);

        return (bars, valueText);
    }

    /// <summary>The Type section: the heading, one row per file type, and the button that shows the rest of them.</summary>
    /// <param name="body">The drawer's content panel; the section's controls are appended to it in order.</param>
    private void BuildDrawerTypeSection(StackPanel body)
    {
        var order = new TextBlock { Text = Strings.Get("Filter_LargestFirst"), FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Bottom, Classes = { "dim" } };
        body.Children.Add(HeadingRow(Strings.Get("Filter_Type"), order));

        FileCategory[] categories = Enum.GetValues<FileCategory>();
        // One width for every name and one for every size, so the bars between them line up and nothing is cut.
        double nameWidth = categories.Max(category => TextWidth(Strings.Category(category), FontSizes.Body)) + 2;
        double sizeWidth = TextWidth(WidestSizeText, FontSizes.Detail) + 2;
        _typeList = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (FileCategory category in categories)
        {
            _typeList.Children.Add(BuildDrawerTypeRow(category, nameWidth, sizeWidth));
        }
        body.Children.Add(_typeList);

        _typesMore = new Button { Classes = { "link" }, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 12) };
        _typesMore.Click += (_, _) =>
        {
            _typesExpanded = !_typesExpanded;
            Sync();
        };
        body.Children.Add(_typesMore);
    }

    /// <summary>How wide a text is in the drawer's font, on one line.</summary>
    /// <param name="text">The text.</param>
    /// <param name="fontSize">The size it is shown at.</param>
    /// <returns>The width in pixels.</returns>
    private double TextWidth(string text, double fontSize)
    {
        var probe = new TextBlock { Text = text, FontSize = fontSize, FontFamily = TextElement.GetFontFamily(_drawerContent) };
        probe.Measure(Size.Infinity);
        return probe.DesiredSize.Width;
    }

    /// <summary>One file type's row: a tick box whose label is the name, a bar for the type's share of the largest type, and
    /// its size. The whole row ticks the box. Registered in <see cref="_drawerTypes"/> so sync can update it.</summary>
    /// <param name="category">The file type the row toggles in the spec.</param>
    /// <param name="nameWidth">The width every name gets.</param>
    /// <param name="sizeWidth">The width every size gets.</param>
    /// <returns>The row; its bar and size are filled by <see cref="SyncDrawer"/>.</returns>
    private CheckBox BuildDrawerTypeRow(FileCategory category, double nameWidth, double sizeWidth)
    {
        var name = new TextBlock { Text = Strings.Category(category), FontSize = FontSizes.Body, Width = nameWidth, VerticalAlignment = VerticalAlignment.Center };
        var bar = new Border { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) };
        var sizeText = new TextBlock { FontSize = FontSizes.Detail, Width = sizeWidth, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Classes = { "dim" } };

        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        line.Children.Add(name);
        Grid.SetColumn(bar, 1);
        line.Children.Add(bar);
        Grid.SetColumn(sizeText, 2);
        line.Children.Add(sizeText);

        var row = new CheckBox
        {
            Content = line,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            MinHeight = 28,
            Padding = new Thickness(8, 0, 0, 0)
        };
        FileCategory capturedCategory = category;
        row.IsCheckedChanged += (_, _) =>
        {
            // Sync sets IsChecked itself; only a user's tick writes the spec.
            if (_syncingFilterUi)
            {
                return;
            }
            WriteSpec(edited =>
            {
                if (row.IsChecked == true)
                {
                    edited.Types.Add(capturedCategory);
                }
                else
                {
                    edited.Types.Remove(capturedCategory);
                }
            });
        };
        _drawerTypes[category] = (row, bar, sizeText);

        return row;
    }

    /// <summary>The Show tiles: "files and folders" across the top row, "files only" and "folders only" under it.</summary>
    /// <returns>The two-row grid; the tiles are added to <c>_drawerKinds</c> in the order Any, Files, Folders, which <see cref="SyncDrawer"/> relies on.</returns>
    private Grid BuildDrawerKindTiles()
    {
        var kinds = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnSpacing = TileGap,
            RowSpacing = TileGap,
            Margin = new Thickness(0, 6, 0, 10)
        };
        (string Label, string Icon, ItemKind Kind)[] kindChoices =
        {
            (Strings.Get("Filter_FilesAndFolders"), "Treemap", ItemKind.Any),
            (Strings.Get("Filter_FilesOnly"), "File", ItemKind.Files),
            (Strings.Get("Filter_FoldersOnly"), "Folder", ItemKind.Folders)
        };

        int kindIndex = 0;
        foreach ((string? label, string? icon, ItemKind kind) in kindChoices)
        {
            var tile = new ToggleButton { Content = TileText(icon, label, center: true), Classes = { "tile" } };
            ItemKind capturedKind = kind;
            // Sync restores the toggle state after a click on the already picked tile.
            tile.Click += (_, _) => { WriteSpec(edited => edited.Kind = capturedKind); Sync(); };
            if (kindIndex == 0)
            {
                Grid.SetColumnSpan(tile, 2);
            }
            else
            {
                Grid.SetRow(tile, 1);
                Grid.SetColumn(tile, kindIndex - 1);
            }
            kindIndex++;

            _drawerKinds.Add(tile);
            kinds.Children.Add(tile);
        }

        return kinds;
    }

    /// <summary>The quick filters, behind one button: each entry replaces the filter text.</summary>
    /// <returns>The button; its menu has one entry per item of <see cref="Presets"/>, with the filter's own words beside the name.</returns>
    private Button BuildPresetButton()
    {
        var menu = new MenuFlyout { Placement = PlacementMode.TopEdgeAlignedLeft };
        foreach ((string label, string filterText) in Presets)
        {
            var item = new MenuItem { Header = label };
            ToolTip.SetTip(item, filterText);
            string capturedFilterText = filterText;
            item.Click += (_, _) => _box.Text = capturedFilterText;
            menu.Items.Add(item);
        }

        return new Button
        {
            Content = Icons.WithText("Filter", Strings.Get("Filter_QuickFilters"), 13),
            Classes = { "tool" },
            Height = 30,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 2, 0, 0),
            Flyout = menu
        };
    }

    /// <summary>A tile's content: an icon followed by wrapping text.</summary>
    /// <param name="icon">An icon name from <c>Icons.axaml</c>, drawn at 13 pixels.</param>
    /// <param name="label">The tile text; wraps when the tile is narrow.</param>
    /// <param name="center">True to center the pair in the tile; false stretches it to the left edge.</param>
    /// <returns>The panel to set as the tile's content.</returns>
    private static DockPanel TileText(string icon, string label, bool center = false)
    {
        var panel = new DockPanel { HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Stretch };
        Icon glyph = Icons.Make(icon, 13);
        glyph.Margin = new Thickness(0, 0, 8, 0);
        panel.Children.Add(glyph);
        panel.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        return panel;
    }

    /// <summary>A section heading with a control docked at the right edge.</summary>
    /// <param name="heading">The heading text, styled by <see cref="PanelHeading"/>.</param>
    /// <param name="right">The control shown on the right, such as a caption or a value readout; it must not already have a parent.</param>
    /// <returns>The row to add to the drawer body.</returns>
    private static DockPanel HeadingRow(string heading, Control right)
    {
        var row = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(PanelHeading(heading));
        return row;
    }
}
