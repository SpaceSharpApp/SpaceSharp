using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Scanning;
using SpaceSharp.Services;
using SpaceSharp.Util;
using SpaceSharp.Views;

namespace SpaceSharp;

/// <summary>The side panel's list of the largest items.</summary>
public partial class MainWindow
{
    private void ListKind_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse<TopListKind>(tag, out TopListKind kind))
        {
            _listKind = kind;
        }
        MarkListKind();
        RefreshTopList();
    }

    /// <summary>Highlights the side panel's list button for the current list kind.</summary>
    private void MarkListKind()
    {
        ListFilesButton.Classes.Set("active", _listKind == TopListKind.Files);
        ListFoldersButton.Classes.Set("active", _listKind == TopListKind.Folders);
        ListTypesButton.Classes.Set("active", _listKind == TopListKind.Types);
    }

    private bool _listSwitchIcons = true;   // false when the parts are too narrow for an icon beside the text

    /// <summary>Puts the labels in the Files / Folders / Types switch, with an icon before each when there is room for it.</summary>
    private void FillListSwitch()
    {
        ListFilesButton.Content = SwitchLabel("File", "Main_Files");
        ListFoldersButton.Content = SwitchLabel("Folder", "Main_Folders");
        ListTypesButton.Content = SwitchLabel("Composition", "Main_Types");
    }

    /// <summary>One label of the switch.</summary>
    /// <param name="iconName">The icon shown before the text when icons are on.</param>
    /// <param name="key">The string key of the label.</param>
    /// <returns>Icon and text, or the text alone when the switch has dropped its icons.</returns>
    private object SwitchLabel(string iconName, string key) => _listSwitchIcons
        ? Icons.WithText(iconName, Strings.Get(key), 14)
        : new TextBlock { Text = Strings.Get(key), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };

    /// <summary>Drops the switch's icons when the widest label would not fit beside one, and brings them back when there is room again, so the text is never clipped.</summary>
    /// <param name="sender">The switch's border; unused.</param>
    /// <param name="e">The new size; unused, the border's bounds are read instead.</param>
    private void ListSwitch_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // Each part gets a third of the width inside the border, less its own padding.
        double room = (ListSwitch.Bounds.Width - 2) / 3 - 12;
        double widestLabel = 0;
        foreach (Button part in new[] { ListFilesButton, ListFoldersButton, ListTypesButton })
        {
            // The label is the text after the icon, or the whole content once the icons are gone.
            TextBlock? label = part.Content is StackPanel iconAndText ? iconAndText.Children[^1] as TextBlock : part.Content as TextBlock;
            if (label is null)
            {
                continue;
            }
            label.Measure(Size.Infinity);
            widestLabel = Math.Max(widestLabel, label.DesiredSize.Width);
        }

        // The icon is 14 px wide with an 8 px gap after it.
        bool iconsFit = widestLabel + 22 <= room;
        if (iconsFit != _listSwitchIcons)
        {
            _listSwitchIcons = iconsFit;
            FillListSwitch();
        }
    }

    /// <summary>The narrowest the side panel can be dragged: wide enough that a drive's two lines stay two lines and no word is
    /// broken in the middle. The same number is the panel's MinWidth in the markup.</summary>
    private const double SidePanelMinWidth = 340;

    /// <summary>Gives the drive list its height. With a scan it keeps the height set by the handle under it, and the largest items take
    /// the rest of the panel. Before a scan there is nothing under it, so it takes the whole panel and scrolls only when the drives
    /// do not fit in the window.</summary>
    private void SizeDriveList()
    {
        bool hasScan = _root is not null;
        DriveScroller.MaxHeight = hasScan ? Math.Max(72, _settings.DriveListHeight) : double.PositiveInfinity;
        if (SidePanel.Child is Grid rows)
        {
            // Row 2 is the drive list, row 7 the largest items: whichever is in use gets the room that is left.
            rows.RowDefinitions[2].Height = hasScan ? GridLength.Auto : GridLength.Star;
            rows.RowDefinitions[7].Height = hasScan ? GridLength.Star : GridLength.Auto;
        }
    }

    /// <summary>Rebuilds the side panel's largest-items list for the current kind: hint, legend, header and up to 60 rows. Before a scan the
    /// whole section stays hidden and the drive list takes the panel.</summary>
    private void RefreshTopList()
    {
        TopList.Children.Clear();
        bool hasScan = _root is not null;
        DriveResizeHandle.IsVisible = hasScan;
        ListsTitle.IsVisible = hasScan;
        ListSwitch.IsVisible = hasScan;
        ListHint.IsVisible = hasScan;
        TopListScroller.IsVisible = hasScan;
        SizeDriveList();
        if (_root is null)
        {
            ListHint.Text = Strings.Get("List_HintNoScan");
            return;
        }
        ListHint.Text = _listKind switch
        {
            TopListKind.Files => Strings.Format("List_LargestFiles", _root.FullPath),
            TopListKind.Folders => Strings.Format("List_LargestFolders", _root.FullPath),
            _ => Strings.Format("List_ByType", _root.FullPath)
        };

        var rows = TopLists.Build(_root, _listKind, Treemap.SizeMode, Treemap.Scheme).Take(60).ToList();
        if (rows.Count == 0)
        {
            return;
        }
        const string columns = "Auto,*,96,Auto";   // swatch, name, share, size
        bool colored = _listKind != TopListKind.Folders;

        // No legend for Types, whose rows already name the category.
        if (_listKind != TopListKind.Types)
        {
            AddTopListLegend(rows);
        }
        AddTopListHeader(columns, colored);
        foreach (TopRow row in rows)
        {
            TopList.Children.Add(TopListRow(row, columns, colored));
        }
    }

    /// <summary>A swatch and name per legend key, most frequent first.</summary>
    /// <param name="rows">The list's rows; those without a legend key are skipped, and nothing is added when none has one.</param>
    private void AddTopListLegend(List<TopRow> rows)
    {
        var legendKeys = rows
            .Where(row => row.LegendKey is not null)
            .GroupBy(row => row.LegendKey!)
            .OrderByDescending(group => group.Count())
            .Select(group => (Key: group.Key, group.First().Swatch))
            .ToList();
        if (legendKeys.Count == 0)
        {
            return;
        }

        var legend = new UniformGrid { Columns = Math.Min(3, legendKeys.Count), Margin = new Thickness(8, 0, 8, 10) };
        foreach ((string key, IBrush brush) in legendKeys)
        {
            var item = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 6, Margin = new Thickness(0, 0, 10, 3) };
            var label = new TextBlock
            {
                Text = Strings.Get(key),
                Classes = { "dim" },
                FontSize = FontSizes.Small,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };
            Grid.SetColumn(label, 1);
            item.Children.Add(new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(2),
                Background = brush,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            });
            item.Children.Add(label);
            ToolTip.SetTip(item, Strings.Get(key));
            legend.Children.Add(item);
        }
        TopList.Children.Add(legend);
    }

    /// <summary>The column headings over the list (name, share, size) and a rule under them.</summary>
    /// <param name="columns">The grid column definition string shared with the rows, swatch column first.</param>
    /// <param name="colored">True keeps room for the 10 px swatch column; false collapses it.</param>
    private void AddTopListHeader(string columns, bool colored)
    {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), ColumnSpacing = 12, Margin = new Thickness(8, 0, 8, 4) };
        string nameHeadKey = _listKind switch
        {
            TopListKind.Files => "List_HeadFile",
            TopListKind.Folders => "List_HeadFolder",
            _ => "List_HeadType"
        };
        TextBlock nameHead = ColumnHead(Strings.Get(nameHeadKey));
        Grid.SetColumn(nameHead, 1);
        TextBlock shareHead = ColumnHead(Strings.Get("List_HeadShare"));
        Grid.SetColumn(shareHead, 2);
        TextBlock sizeHead = ColumnHead(Strings.Get("List_HeadSize"));
        Grid.SetColumn(sizeHead, 3);
        sizeHead.TextAlignment = TextAlignment.Right;
        head.Children.Add(nameHead);
        head.Children.Add(shareHead);
        head.Children.Add(sizeHead);
        head.ColumnDefinitions[0].Width = new GridLength(colored ? 10 : 0);

        var rule = new Border { Height = 1, Margin = new Thickness(8, 0, 8, 2) };
        rule.Bind(Border.BackgroundProperty, this.GetResourceObservable("Stroke"));
        TopList.Children.Add(head);
        TopList.Children.Add(rule);
    }

    /// <summary>One row of the largest-items list; clicking it selects the node on the map or applies the row's filter.</summary>
    /// <param name="row">The row's texts, share, swatch and either a node or a filter text.</param>
    /// <param name="columns">The grid column definition string shared with the header.</param>
    /// <param name="colored">True shows the swatch and colors the bar with it; false (the Folders list) hides both.</param>
    /// <returns>A drive-styled button holding the row.</returns>
    private Button TopListRow(TopRow row, string columns, bool colored)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), ColumnSpacing = 12 };
        var swatch = new Border
        {
            Width = 10,
            Height = 10,
            CornerRadius = new CornerRadius(2),
            Background = row.Swatch,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            IsVisible = colored
        };
        var labels = new StackPanel { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        labels.Children.Add(new TextBlock { Text = row.Name, FontWeight = FontWeight.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
        labels.Children.Add(new TextBlock { Text = row.Detail, Classes = { "dim" }, FontSize = FontSizes.Caption, TextTrimming = TextTrimming.CharacterEllipsis });

        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        Grid fill = CapacityBar(row.Fraction, 6);
        if (colored)
        {
            ((Border)fill.Children[1]).Background = row.Swatch;
        }
        var share = new TextBlock
        {
            Text = ShareText(row.Share),
            Classes = { "dim" },
            FontSize = FontSizes.Caption,
            MinWidth = 34,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        Grid.SetColumn(share, 1);
        bar.Children.Add(fill);
        bar.Children.Add(share);

        var size = new TextBlock
        {
            Text = row.SizeText,
            FontWeight = FontWeight.SemiBold,
            FontSize = FontSizes.Large,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            MinWidth = 64,
            TextAlignment = TextAlignment.Right
        };
        Grid.SetColumn(labels, 1);
        Grid.SetColumn(bar, 2);
        Grid.SetColumn(size, 3);
        grid.Children.Add(swatch);
        grid.Children.Add(labels);
        grid.Children.Add(bar);
        grid.Children.Add(size);
        if (!colored)
        {
            grid.ColumnDefinitions[0].Width = new GridLength(0);
        }
        ToolTip.SetTip(grid, row.Name + "\n" + row.Detail);

        var button = new Button { Classes = { "drive" }, Padding = new Thickness(8, 5, 8, 5), Content = grid };
        button.Click += (_, _) =>
        {
            if (row.Node is { } node)
            {
                Treemap.SelectedNode = node;
                Treemap.FocusOn(node.IsDirectory ? node : node.Parent ?? node);
                ShowStatus(node);
            }
            else if (row.FilterText is { } filter)
            {
                FilterBox.Text = filter;
                ShowFilterFace();
            }
        };
        return button;
    }

    /// <summary>A small upper-case dim column heading.</summary>
    /// <param name="text">The heading, upper-cased here.</param>
    /// <returns>The text block.</returns>
    private static TextBlock ColumnHead(string text) =>
        new()
        {
            Text = text.ToUpperInvariant(),
            Classes = { "dim" },
            FontSize = FontSizes.Caption,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.4
        };

    /// <summary>A share as a percentage with one decimal.</summary>
    /// <param name="share">A fraction 0..1 of the scan.</param>
    /// <returns>"12.3%", or "&lt;0.1%" below 0.05%.</returns>
    private static string ShareText(double share)
    {
        double pct = share * 100;
        return pct >= 0.05 ? pct.ToString("0.0", CultureInfo.CurrentCulture) + "%" : "<0.1%";
    }
}
