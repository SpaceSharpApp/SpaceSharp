using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>The strip of small pages in the Drive report window: one per part of the report, each a sketch of that page with a check box on its corner.</summary>
public sealed partial class ReportWindow
{
    /// <summary>The window's left and right margin.</summary>
    private const double Side = 24;
    /// <summary>The width a page takes in the strip, which is also the room its name has to wrap in.</summary>
    private const double TileWidth = 124;
    private const double TileGap = 8;
    private const double ThumbWidth = 92, ThumbHeight = 130, ThumbPadding = 9;
    /// <summary>The width inside a sketched page.</summary>
    private const double ThumbInner = ThumbWidth - 2 * ThumbPadding;
    /// <summary>The square of a check box as the theme draws it, and the height of the row the theme centers it in.</summary>
    private const double BoxSize = 20, BoxRow = 32;
    /// <summary>The most pages one row holds; more than that and the strip is split into two even rows.</summary>
    private const int MostInARow = 6;

    // The sketches are paper, so their colors do not follow the theme: white paper, dark ink, the report's amber and its Earth map.
    private static readonly Color Paper = Color.Parse("#FFFFFF");
    private static readonly Color Ink = Color.Parse("#1B1F24");
    private static readonly Color Faint = Color.Parse("#C9CED4");
    private static readonly Color Track = Color.Parse("#ECEEF0");
    private static readonly Color Amber = Color.Parse("#F5B82E");
    private static readonly Color CoverPaper = Color.Parse("#0D1117");
    private static readonly Color CoverInk = Color.Parse("#E6EDF3");
    private static readonly Color CoverFaint = Color.Parse("#9DA7B3");
    private static readonly Color[] Earth = { Color.Parse("#A47551"), Color.Parse("#6E8B8B"), Color.Parse("#8B9A6B"), Color.Parse("#C2A878") };
    private static readonly Color[] Canyon = { Color.Parse("#F5B82E"), Color.Parse("#3F8F8A"), Color.Parse("#D2A65A"), Color.Parse("#7A8F5A") };

    /// <summary>The strip of pages on a panel of its own: the cover first, then the report's parts in the order they are printed.</summary>
    /// <returns>The strip.</returns>
    private Border BuildPages()
    {
        var tiles = new List<Control>
        {
            PageTile(_cover, Strings.Get("Report_Cover"), CoverSketch()),
            PageTile(ReportSections.Items, "Report_Section_Items", ItemsSketch()),
            PageTile(ReportSections.Types, "Report_Section_Types", RowsSketch(100, 83, 62, 41, 30, 25, 13)),
            PageTile(ReportSections.Ages, "Report_Section_Ages", AgesSketch()),
            PageTile(ReportSections.LargestFiles, "Report_Section_LargestFiles", RowsSketch(100, 92, 80, 71, 64, 58, 50, 44, 40)),
            PageTile(ReportSections.Cleanup, "Report_Section_Cleanup", RowsSketch(100, 42, 23))
        };
        // A part with nothing to say is not offered: no compared scan, no changes; no notes on this place, no notes.
        if (_source.Root.HasBaseline && _source.ComparedUtc is not null)
        {
            tiles.Add(PageTile(ReportSections.Changes, "Report_Section_Changes", RowsSketch(100, 34, 21, 12)));
        }
        if (_source.Notes.Count > 0)
        {
            tiles.Add(PageTile(ReportSections.Notes, "Report_Section_Notes", NotesSketch()));
        }

        int columns = tiles.Count <= MostInARow ? tiles.Count : (tiles.Count + 1) / 2;
        var grid = new Grid { ColumnSpacing = TileGap, RowSpacing = 16, HorizontalAlignment = HorizontalAlignment.Center };
        for (int column = 0; column < columns; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(TileWidth, GridUnitType.Pixel));
        }
        for (int row = 0; row < (tiles.Count + columns - 1) / columns; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }
        for (int index = 0; index < tiles.Count; index++)
        {
            Grid.SetRow(tiles[index], index / columns);
            Grid.SetColumn(tiles[index], index % columns);
            grid.Children.Add(tiles[index]);
        }
        Width = 2 * Side + columns * TileWidth + (columns - 1) * TileGap;

        var strip = new Border { Child = grid, Padding = new Thickness(Side, 20, Side, 18) };
        strip.Bind(Border.BackgroundProperty, this.GetResourceObservable("Panel"));
        return strip;
    }

    /// <summary>The page for one section of the report.</summary>
    /// <param name="section">The section.</param>
    /// <param name="nameKey">The key of the section's name.</param>
    /// <param name="sketch">The sketch of the section's page.</param>
    /// <returns>The page, its check box remembered under the section.</returns>
    private Control PageTile(ReportSections section, string nameKey, Control sketch)
    {
        var box = new CheckBox();
        _sectionBoxes[section] = box;
        return PageTile(box, Strings.Get(nameKey), sketch);
    }

    /// <summary>One page of the strip: the sketch in a frame that turns amber when the page is chosen, the check box on its corner, the name under it.
    /// A click anywhere on the page ticks it; the check box itself takes the keyboard.</summary>
    /// <param name="box">The check box that holds the choice.</param>
    /// <param name="name">The page's name.</param>
    /// <param name="sketch">The sketch of the page.</param>
    /// <returns>The page.</returns>
    private Control PageTile(CheckBox box, string name, Control sketch)
    {
        var idle = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6) };
        idle.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
        var chosen = new Border { BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(6) };
        chosen.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Accent"));
        sketch.Margin = new Thickness(5);
        var frame = new Panel { Width = ThumbWidth + 10, Height = ThumbHeight + 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
        frame.Children.Add(idle);
        frame.Children.Add(chosen);
        frame.Children.Add(sketch);

        // The theme draws a check box's 20 px square in the middle of a 32 px row. The box keeps that height, or the square is cut off,
        // and sits in a 20 px holder with the spare 6 px above and below hanging outside it.
        box.MinWidth = 0;
        box.Width = BoxSize;
        box.Height = BoxRow;
        box.Padding = new Thickness(0);
        box.Margin = new Thickness(0, (BoxSize - BoxRow) / 2);
        AutomationProperties.SetName(box, name);
        var holder = new Panel { Width = BoxSize, Height = BoxSize };
        holder.Children.Add(box);
        var corner = new Border { Child = holder, Padding = new Thickness(2), CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        corner.Bind(Border.BackgroundProperty, this.GetResourceObservable("Panel"));
        var picture = new Panel { Width = ThumbWidth + 10 + 16, Height = ThumbHeight + 10 + 8, HorizontalAlignment = HorizontalAlignment.Center };
        picture.Children.Add(frame);
        picture.Children.Add(corner);

        var label = new TextBlock { Text = name, FontSize = FontSizes.Small, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var tile = new StackPanel { Spacing = 8, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand), VerticalAlignment = VerticalAlignment.Top };
        tile.Children.Add(picture);
        tile.Children.Add(label);
        // The check box handles its own clicks, so this only hears the ones on the sketch and the name.
        tile.PointerPressed += (_, _) => box.IsChecked = box.IsChecked != true;

        _showPages.Add(() =>
        {
            bool on = box.IsChecked == true;
            chosen.IsVisible = on;
            sketch.Opacity = on ? 1 : 0.3;
            label.FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal;
            label.Classes.Set("dim", !on);
        });
        box.IsCheckedChanged += (_, _) => ShowChoices();
        return tile;
    }

    // ---------------------------------------------------------------- sketches

    /// <summary>A sheet of paper with a column of marks on it.</summary>
    /// <param name="paper">The paper's color.</param>
    /// <param name="marks">The marks, top to bottom.</param>
    /// <returns>The sheet.</returns>
    private static Border Sheet(Color paper, params Control[] marks)
    {
        var column = new StackPanel { Spacing = 5 };
        column.Children.AddRange(marks);
        return new Border { Child = column, Width = ThumbWidth, Height = ThumbHeight, Padding = new Thickness(ThumbPadding), CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(paper), ClipToBounds = true };
    }

    /// <summary>A flat bar: a line of text, a rule or a filled block.</summary>
    /// <param name="width">The bar's width.</param>
    /// <param name="height">The bar's height.</param>
    /// <param name="color">The bar's color.</param>
    /// <returns>The bar, kept to the left.</returns>
    private static Border Bar(double width, double height, Color color) =>
        new() { Width = width, Height = height, Background = new SolidColorBrush(color), HorizontalAlignment = HorizontalAlignment.Left };

    /// <summary>A table row: a name, an amber bar on its track, a figure.</summary>
    /// <param name="percent">How much of the track the bar fills, 0 to 100.</param>
    /// <returns>The row.</returns>
    private static Grid TableRow(int percent)
    {
        const double name = 20, figure = 10, gap = 4;
        double track = ThumbInner - name - figure - 2 * gap;
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto"), ColumnSpacing = gap };
        var filled = new Panel { Width = track, Height = 3, Background = new SolidColorBrush(Track) };
        filled.Children.Add(Bar(track * percent / 100, 3, Amber));
        Border amount = Bar(figure, 3, Faint);
        Grid.SetColumn(filled, 1);
        Grid.SetColumn(amount, 2);
        row.Children.Add(Bar(name, 3, Faint));
        row.Children.Add(filled);
        row.Children.Add(amount);
        return row;
    }

    /// <summary>A row of blocks side by side, like a strip of the map.</summary>
    /// <param name="height">The row's height.</param>
    /// <param name="colors">The blocks' colors, the widest first.</param>
    /// <returns>The row.</returns>
    private static Grid Blocks(double height, Color[] colors)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("5*,3*,2*,*"), ColumnSpacing = 1, Height = height };
        for (int index = 0; index < colors.Length; index++)
        {
            var block = new Border { Background = new SolidColorBrush(colors[index]) };
            Grid.SetColumn(block, index);
            row.Children.Add(block);
        }
        return row;
    }

    /// <summary>The dark cover: the wordmark, the title and the signature map.</summary>
    /// <returns>The sketch.</returns>
    private static Border CoverSketch() =>
        Sheet(CoverPaper, Bar(24, 3, CoverInk), new Border { Height = 14 }, Bar(18, 2, Amber), Bar(56, 6, CoverInk), Bar(38, 2, CoverFaint), new Border { Height = 4 }, Blocks(30, Canyon));

    /// <summary>The first page: the headline, how full the drive is, the map and the largest items.</summary>
    /// <returns>The sketch.</returns>
    private static Border ItemsSketch()
    {
        var full = new Panel { Width = ThumbInner, Height = 5, Background = new SolidColorBrush(Track), HorizontalAlignment = HorizontalAlignment.Left };
        full.Children.Add(Bar(ThumbInner * 0.7, 5, Amber));
        return Sheet(Paper, Bar(58, 6, Ink), Bar(44, 3, Faint), full, Blocks(30, Earth), TableRow(100), TableRow(44), TableRow(24), TableRow(16));
    }

    /// <summary>A page that is a heading over a table.</summary>
    /// <param name="percents">How much of its track each row's bar fills.</param>
    /// <returns>The sketch.</returns>
    private static Border RowsSketch(params int[] percents)
    {
        var marks = new List<Control> { Bar(36, 5, Ink), Bar(52, 3, Faint) };
        marks.AddRange(percents.Select(TableRow));
        return Sheet(Paper, marks.ToArray());
    }

    /// <summary>The ages page: a heading over columns, one per age, then a short table.</summary>
    /// <returns>The sketch.</returns>
    private static Border AgesSketch()
    {
        int[] heights = { 12, 20, 34, 26, 16, 8 };
        var columns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Height = 36 };
        foreach (int height in heights)
        {
            columns.Children.Add(new Border { Width = 9, Height = height, Background = new SolidColorBrush(Amber), VerticalAlignment = VerticalAlignment.Bottom });
        }
        return Sheet(Paper, Bar(36, 5, Ink), Bar(52, 3, Faint), columns, Bar(ThumbInner, 1, Faint), TableRow(100), TableRow(60), TableRow(30));
    }

    /// <summary>The notes page: a heading over a few short paragraphs.</summary>
    /// <returns>The sketch.</returns>
    private static Border NotesSketch() =>
        Sheet(Paper, Bar(36, 5, Ink), Bar(52, 3, Faint), new Border { Height = 2 }, Bar(28, 3, Ink), Bar(ThumbInner, 3, Faint), Bar(60, 3, Faint), new Border { Height = 2 }, Bar(34, 3, Ink), Bar(ThumbInner, 3, Faint), Bar(ThumbInner, 3, Faint), Bar(40, 3, Faint));
}
