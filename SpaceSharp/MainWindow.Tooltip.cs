using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>The hover card over the map: name and size, the share as a bar, a line per fact, and what the mouse and keys do.</summary>
/// <remarks>Drawn as a Border over the map, not a popup, for consistent cross-platform behavior.</remarks>
public partial class MainWindow
{
    private readonly DispatcherTimer _tipTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private FsNode? _tipNode;
    /// <summary>The binding that colors the card's icon; replaced each time the card is filled.</summary>
    private IDisposable? _tipIconBrush;
    /// <summary>The slot every line's icon or swatch is centered in, so the texts line up.</summary>
    private const double TipLeadSlot = 14;
    private const double TipLineHeight = 16;
    private Point _pointerPosition;

    /// <summary>Hooks the map's pointer events to the tooltip: moves reposition it, leaving, scrolling and clicking hide it, a new hovered node restarts the delay.</summary>
    private void WireTooltip()
    {
        _tipTimer.Tick += (_, _) =>
        {
            _tipTimer.Stop();
            ShowTooltip();
        };
        // The map marks pointer events handled, so the handlers ask for handled events too.
        Treemap.AddHandler(PointerMovedEvent, (_, e) =>
        {
            _pointerPosition = e.GetPosition(MapHost);
            if (HoverTip.IsVisible)
            {
                PlaceTooltip();
            }
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        Treemap.HoveredNodeChanged += (_, node) => ArmTooltip(node);
        Treemap.AddHandler(PointerExitedEvent, (_, _) => HideTooltip(), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        Treemap.AddHandler(PointerWheelChangedEvent, (_, _) => HideTooltip(), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        Treemap.AddHandler(PointerPressedEvent, (_, _) => HideTooltip(), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>Starts the 450 ms show delay for a newly hovered node; hides the tip for null or when tooltips are off.</summary>
    /// <param name="node">The node now under the pointer; null when the pointer left every box. The same node as the one already shown is a no-op.</param>
    private void ArmTooltip(FsNode? node)
    {
        _tipTimer.Stop();
        if (ReferenceEquals(node, _tipNode) && HoverTip.IsVisible)
        {
            return;
        }
        HoverTip.IsVisible = false;
        _tipNode = node;
        if (node is not null && _settings.ShowTooltips)
        {
            _tipTimer.Start();
        }
    }

    /// <summary>Hides the tip and cancels a pending show.</summary>
    private void HideTooltip()
    {
        _tipTimer.Stop();
        HoverTip.IsVisible = false;
        _tipNode = null;
    }

    /// <summary>Fills and shows the card for the armed node.</summary>
    private void ShowTooltip()
    {
        FsNode? node = _tipNode;
        if (node is null || !Treemap.IsPointerOver)
        {
            return;
        }
        FillTooltip(node);
    }

    /// <summary>Shows the card for a node as if the pointer rested on the middle of its box; for the posed scenes, which have no pointer.</summary>
    /// <param name="node">A node the map is drawing; nothing is shown for one too small to have a box.</param>
    private void PoseTooltip(FsNode node)
    {
        if (Treemap.BoundsOf(node) is not { } box)
        {
            return;
        }
        _tipTimer.Stop();
        _tipNode = node;
        // The card is placed from the pointer's position in the map's host, as a real move reports it.
        _pointerPosition = Treemap.TranslatePoint(box.Center, MapHost) ?? box.Center;
        FillTooltip(node);
    }

    /// <summary>Fills the card with a node's facts, shows it and places it by the pointer.</summary>
    /// <param name="node">The node the card is about.</param>
    private void FillTooltip(FsNode node)
    {
        SizeMeasure measure = Treemap.SizeMode;
        long size = node.IsHardLinkDuplicate ? node.LinkedSize : node.SizeFor(measure);
        TipName.Text = node.IsFreeSpace ? Strings.Get("Tip_FreeSpace") : node.Name;
        TipSize.Text = SizeFormatter.Format(size);
        ShowTipIcon(node);
        ShowTipShare(node, measure);

        TipLines.Children.Clear();
        if (node.IsGroup)
        {
            TipLine(TipLines, TipGlyph("Files"), RichText.Dim(Strings.Format("Tip_FilesInGroup", node.FileCount)));
        }
        else if (node.IsFreeSpace)
        {
            TipLine(TipLines, TipGlyph("Drive"), RichText.Dim(node.Parent?.FullPath ?? string.Empty));
        }
        else
        {
            AddTipFacts(TipLines, node, measure);
            AddTipNote(TipLines, node);
        }
        ShowTipHints(node);

        HoverTip.IsVisible = true;
        PlaceTooltip();
    }

    /// <summary>Adds the note the user wrote on an item: the note icon and the tag in the tag's color, then the words.</summary>
    /// <param name="lines">The panel the line is added to.</param>
    /// <param name="node">The node the card is about; nothing is added when it has no note.</param>
    private void AddTipNote(Panel lines, FsNode node)
    {
        if (Notes.For(node.FullPath) is not { } note)
        {
            return;
        }
        var brush = new SolidColorBrush(TreemapControl.NoteColor(note.Tag));
        string tag = Strings.Get(note.Tag switch
        {
            NoteTag.Keep => "Notes_Keep",
            NoteTag.CanGo => "Notes_CanGo",
            _ => "Notes_AskFirst"
        });
        if (note.Text.Length == 0)
        {
            TipLine(lines, TipGlyph("Note", brush), RichText.Colored(tag, brush));
            return;
        }
        TipLine(lines, TipGlyph("Note", brush), RichText.Colored(tag, brush), RichText.Plain("  " + note.Text));
    }

    /// <summary>The icon beside the name: an amber folder, or a dim glyph for a file, a group of files or free space.</summary>
    /// <param name="node">The node the card is about.</param>
    private void ShowTipIcon(FsNode node)
    {
        string glyph = "File";
        if (node.IsDirectory)
        {
            glyph = "Folder";
        }
        else if (node.IsGroup)
        {
            glyph = "Files";
        }
        else if (node.IsFreeSpace)
        {
            glyph = "Drive";
        }
        TipIcon.Glyph = Icons.Get(glyph);
        _tipIconBrush?.Dispose();
        _tipIconBrush = TipIcon.Bind(Controls.Icon.ForegroundProperty, this.GetResourceObservable(node.IsDirectory ? "Link" : "TextDim"));
    }

    /// <summary>The bar and the "21% of C:\" beside it; hidden for a node that has no share (the whole itself, a hard link counted elsewhere, a group, free space).</summary>
    /// <param name="node">The node the card is about.</param>
    /// <param name="measure">Which size the share is computed from, the map's current mode.</param>
    private void ShowTipShare(FsNode node, SizeMeasure measure)
    {
        // The share is of the focused folder when the node is inside it, otherwise of the whole scan.
        FsNode? whole = Treemap.FocusedFolder is { } focus && !ReferenceEquals(focus, node) && focus.IsAncestorOf(node) ? focus : _root;
        if (whole is null || ReferenceEquals(whole, node) || !node.IsReal || node.IsHardLinkDuplicate || whole.SizeFor(measure) <= 0)
        {
            TipShare.IsVisible = false;
            return;
        }

        double fraction = InspectSummary.Fraction(node.SizeFor(measure), whole.SizeFor(measure));
        // A sliver stays visible: a bar with nothing in it reads as "no data".
        double drawn = Math.Max(fraction, 0.01);
        TipShareTrack.ColumnDefinitions[0].Width = new GridLength(drawn, GridUnitType.Star);
        TipShareTrack.ColumnDefinitions[1].Width = new GridLength(1 - drawn, GridUnitType.Star);

        RichText.Part[] share = RichText.Format("Inspect_Of", RichText.Accent(InspectSummary.Percent(fraction)), RichText.Plain(whole.Name));
        RichText.Fill(TipShareText, share.Select(part => part.Bold ? part : part with { BrushKey = "TextDim" }), this);
        TipShare.IsVisible = true;
    }

    /// <summary>The lines for a file or folder: what it is or holds, when it last changed, how it changed since the last scan, and denied access.</summary>
    /// <param name="lines">The panel the lines are added to: the hover card's, or the basket's details.</param>
    /// <param name="node">A file or folder; groups and the free-space box get their one line in <see cref="ShowTooltip"/>.</param>
    /// <param name="measure">Which size the type totals, the rank and the change use.</param>
    private void AddTipFacts(Panel lines, FsNode node, SizeMeasure measure)
    {
        if (node.IsDirectory)
        {
            TipLine(lines, TipGlyph("Files"), TipFolderContents(node, measure));
        }
        else
        {
            TipLine(lines, TipSwatch(CategoryBrush(FileCategories.Categorize(node.Extension))), TipFileKind(node, measure));
        }

        if (node.LastWriteUtc > DateTime.MinValue)
        {
            string when = Strings.Format(node.IsDirectory ? "Tip_Changed" : "Tip_Modified", Ago(node.LastWriteUtc));
            TipLine(lines, TipGlyph("Age"), RichText.Dim(Capitalize(when)));
        }
        if (node.HasBaseline)
        {
            AddTipChange(lines, node, measure);
        }
        if (node.AccessDenied)
        {
            TipLine(lines, TipGlyph("Lock"), RichText.Dim(Strings.Get("Tip_AccessDenied")));
        }
    }

    /// <summary>"139 files", and the type that takes the most room when the folder is small enough to sum.</summary>
    /// <param name="folder">The hovered folder.</param>
    /// <param name="measure">Which size the type totals use.</param>
    /// <returns>The dim text of the line.</returns>
    private static RichText.Part TipFolderContents(FsNode folder, SizeMeasure measure)
    {
        string text = Strings.Format("Tip_FilesInGroup", folder.FileCount);
        if (HoverFacts.TopCategory(folder, measure) is { } topCategory)
        {
            text += RichText.Separator + Strings.Format("Tip_Mostly", Strings.Category(topCategory).ToLowerInvariant());
        }
        return RichText.Dim(text);
    }

    /// <summary>"SCS file (game data)", a hard link's real size, and "Largest of 139 files here" when it is.</summary>
    /// <param name="file">The hovered file.</param>
    /// <param name="measure">Which size decides the largest file of the folder.</param>
    /// <returns>The dim text of the line.</returns>
    private static RichText.Part TipFileKind(FsNode file, SizeMeasure measure)
    {
        string text = DescribeType(file);
        if (file.IsHardLinkDuplicate)
        {
            text += RichText.Separator + Strings.Format("Tip_SizeHardLink", SizeFormatter.Format(file.LinkedSize));
        }
        if (HoverFacts.FilesWhereLargest(file, measure) is { } files)
        {
            text += RichText.Separator + Strings.Format("Tip_LargestHere", files);
        }
        return RichText.Dim(text);
    }

    /// <summary>The line for the change since the last scan: new, grew, shrank or unchanged, each with its own icon and color.</summary>
    /// <param name="node">A node whose <see cref="FsNode.HasBaseline"/> is true; a null <see cref="FsNode.BaselineSize"/> means it did not exist in the last scan.</param>
    /// <param name="measure">Which size the change is measured in.</param>
    /// <param name="lines">The panel the line is added to.</param>
    private void AddTipChange(Panel lines, FsNode node, SizeMeasure measure)
    {
        if (node.BaselineSize is null)
        {
            TipLine(lines, TipGlyph("Add", Palette.NewBrush), new RichText.Part(Capitalize(Strings.Get("Tip_NewSinceLastScan")), string.Empty, Palette.NewBrush));
            return;
        }

        long change = node.ChangeFor(measure);
        if (change == 0)
        {
            TipLine(lines, TipGlyph("Steady"), RichText.Dim(Strings.Get("Tip_UnchangedSince")));
            return;
        }

        bool grew = change > 0;
        IBrush brush = grew ? Palette.GrewBrush : Palette.ShrankBrush;
        string text = Strings.Format(grew ? "Tip_GrewSince" : "Tip_ShrankSince", SizeFormatter.Format(Math.Abs(change)));
        TipLine(lines, TipGlyph(grew ? "TrendUp" : "TrendDown", brush), new RichText.Part(text, string.Empty, brush));
    }

    /// <summary>The foot of the card: what a double-click does here, and how to get to Inspect.</summary>
    /// <remarks>The inspect key works on the selection, so it is only offered for an item that is selected; any other item is told about the right-click menu, which selects it.</remarks>
    /// <param name="node">The node the card is about; free space has nothing to do and gets no foot.</param>
    private void ShowTipHints(FsNode node)
    {
        var hints = new List<string>();
        if (node.IsGroup)
        {
            hints.Add(Strings.Get("Tip_HintGroup"));
        }
        else if (node.IsReal)
        {
            if (node.IsDirectory && !ReferenceEquals(node, Treemap.FocusedFolder))
            {
                hints.Add(Strings.Get("Tip_HintZoom"));
            }
            else if (!node.IsDirectory && !ReferenceEquals(node.Parent, Treemap.FocusedFolder))
            {
                hints.Add(Strings.Get("Tip_HintZoomFolder"));
            }
            string inspectKeys = OperatingSystem.IsMacOS() ? "⌘I" : "Ctrl+I";
            hints.Add(Treemap.SelectedNodes.Contains(node) ? Strings.Format("Tip_HintInspect", inspectKeys) : Strings.Get("Tip_HintMenu"));
        }
        TipHints.Text = string.Join(RichText.Separator, hints);
        TipFoot.IsVisible = hints.Count > 0;
    }

    /// <summary>Positions the tooltip beside the pointer, clamped to the map.</summary>
    /// <remarks>Measures against MaxWidth so the card's size does not depend on its previous position.</remarks>
    private void PlaceTooltip()
    {
        HoverTip.Measure(new Size(HoverTip.MaxWidth, double.PositiveInfinity));
        Size tipSize = HoverTip.DesiredSize;
        double layerWidth = TipLayer.Bounds.Width;
        double layerHeight = TipLayer.Bounds.Height;

        // Below and to the right of the pointer; flipped to the other side where that runs out of room.
        double left = _pointerPosition.X + 16;
        double top = _pointerPosition.Y + 20;
        if (left + tipSize.Width > layerWidth)
        {
            left = _pointerPosition.X - tipSize.Width - 12;
        }
        if (top + tipSize.Height > layerHeight)
        {
            top = _pointerPosition.Y - tipSize.Height - 12;
        }
        left = Math.Clamp(left, 0, Math.Max(0, layerWidth - tipSize.Width));
        top = Math.Clamp(top, 0, Math.Max(0, layerHeight - tipSize.Height));
        Canvas.SetLeft(HoverTip, Math.Round(left));
        Canvas.SetTop(HoverTip, Math.Round(top));
    }

    private static string Capitalize(string text) => text.Length > 0 ? char.ToUpper(text[0]) + text[1..] : text;

    /// <summary>A 13 px icon for the start of a line.</summary>
    /// <param name="name">The icon name without the "Icon." prefix.</param>
    /// <param name="brush">A fixed color that means something (grew, shrank, new); null follows the theme's dim text.</param>
    /// <returns>A new icon.</returns>
    private static Icon TipGlyph(string name, IBrush? brush = null)
    {
        Icon icon = Icons.Make(name, 13, brush is null ? "TextDim" : null);
        if (brush is not null)
        {
            icon.Foreground = brush;
        }
        return icon;
    }

    /// <summary>A file type's color as a small square, as the Inspect window draws it.</summary>
    /// <param name="brush">The type's color in the current palette.</param>
    /// <returns>A new 10 px square.</returns>
    private static Border TipSwatch(IBrush brush) => new() { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = brush };

    /// <summary>Appends one 12 pt line to a card: an icon or swatch, then text that wraps under itself when it is wider than the card.</summary>
    /// <param name="lines">The panel the line is added to.</param>
    /// <param name="lead">The icon or swatch, with its width and height set; it is centered in the slot beside the first line of text.</param>
    /// <param name="parts">The rich text parts of the line in order; brush keys resolve against this window's theme.</param>
    private void TipLine(Panel lines, Control lead, params RichText.Part[] parts)
    {
        var text = new TextBlock { FontSize = FontSizes.Small, TextWrapping = TextWrapping.Wrap };
        RichText.Fill(text, parts, this);
        lead.HorizontalAlignment = HorizontalAlignment.Center;
        lead.VerticalAlignment = VerticalAlignment.Top;
        lead.Margin = new Thickness(0, Math.Max(0, (TipLineHeight - lead.Height) / 2), 0, 0);

        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(TipLeadSlot, GridUnitType.Pixel), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8 };
        Grid.SetColumn(text, 1);
        row.Children.Add(lead);
        row.Children.Add(text);
        lines.Children.Add(row);
    }

    /// <summary>A file's type for display: its upper-case extension and category, or the category alone for a file without one.</summary>
    /// <param name="node">A file; its <see cref="FsNode.Extension"/> includes the leading dot or is empty.</param>
    /// <returns>Localized text such as "PNG file (images)" or "File, no extension (other)".</returns>
    private static string DescribeType(FsNode node)
    {
        string extension = node.Extension;
        string category = Strings.Category(FileCategories.Categorize(extension)).ToLowerInvariant();
        if (extension.Length == 0)
        {
            return Strings.Format("Inspect_FileNoExtension", category);
        }
        return Strings.Format("Inspect_FileWithExtension", extension.TrimStart('.').ToUpperInvariant(), category);
    }
}
