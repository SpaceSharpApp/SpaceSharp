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

namespace SpaceSharp;

/// <summary>The basket: items collected from the map for deletion, behind a toolbar button that is also where they are dropped.</summary>
/// <remarks>Nothing is deleted from here directly. The two buttons hand the items to the map's own deletes, which ask first, show progress
/// with Stop and report what was refused; what the system needs never gets in (<see cref="SystemProtection"/>).</remarks>
public partial class MainWindow
{
    private const double BasketWidth = 680;

    /// <summary>The popup's width while the basket is empty: room for the one explaining paragraph, not for a list and its details.</summary>
    private const double BasketEmptyWidth = 340;
    private const double BasketListWidth = 370;
    /// <summary>How far outside the button a drop still counts, so the target is not a 30 px square.</summary>
    private const double DropSlack = 12;

    private readonly Basket _basket = new();
    private Flyout? _basketFlyout;
    private TextBlock _basketCount = null!;
    /// <summary>The row whose details the popup shows; null shows the first.</summary>
    private FsNode? _basketPicked;
    /// <summary>Names refused since the popup was last open, shown there once.</summary>
    private readonly List<string> _basketLeftOut = new();
    /// <summary>What is being carried from the map, without what the system needs.</summary>
    private List<FsNode> _carried = new();
    /// <summary>The binding that colors the ghost's icon; replaced with each carry.</summary>
    private IDisposable? _carryIconBrush;

    /// <summary>Builds the toolbar button and its popup, and hooks the map's carry events to the drop target.</summary>
    private void WireBasket()
    {
        _basketCount = new TextBlock { FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        _basketCount.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("Link"));
        var face = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        face.Children.Add(Icons.Make("Basket", 15));
        face.Children.Add(_basketCount);
        BasketButton.Content = face;
        ToolTip.SetTip(BasketButton, Strings.Get("Basket_Title"));
        Avalonia.Automation.AutomationProperties.SetName(BasketButton, Strings.Get("Basket_Title"));

        _basketFlyout = CreateBasketFlyout();
        BasketButton.Flyout = _basketFlyout;
        _basket.Changed += ShowBasketCount;
        _basket.Changed += () => Treemap.SetAside(_basket.Items);

        Treemap.CarryStarted += (_, nodes) => StartCarry(nodes);
        Treemap.CarryMoved += (_, e) => MoveCarry(e);
        Treemap.CarryEnded += (_, e) => EndCarry(e);
    }

    /// <summary>Shows the number of items beside the basket icon; nothing for an empty basket.</summary>
    private void ShowBasketCount()
    {
        _basketCount.Text = _basket.Count.ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
        _basketCount.IsVisible = _basket.Count > 0;
    }

    /// <summary>Drops what is no longer in the open scan; called after a delete, a new scan and a closed scan.</summary>
    private void PruneBasket()
    {
        _basket.Prune(_root);
        if (_basketPicked is not null && !_basket.Items.Contains(_basketPicked))
        {
            _basketPicked = null;
        }
    }

    /// <summary>Puts items in the basket and says in the status bar what happened, the refusals included.</summary>
    /// <param name="nodes">The items; group boxes, free space and the scan's root are passed over.</param>
    private void AddToBasket(IReadOnlyList<FsNode> nodes)
    {
        BasketAdd result = _basket.Add(nodes, SystemProtection.Current);
        var parts = new List<string>();
        if (result.Added > 0)
        {
            parts.Add(Strings.Format("Basket_Added", result.Added));
        }
        else if (result.AlreadyIn > 0)
        {
            parts.Add(Strings.Get("Basket_AlreadyIn"));
        }
        if (result.Refused.Count > 0)
        {
            var names = result.Refused.Select(node => node.Name).ToList();
            _basketLeftOut.AddRange(names.Where(name => !_basketLeftOut.Contains(name)));
            parts.Add(Strings.Format("Basket_LeftOut", string.Join(", ", names.Take(4))));
        }
        if (parts.Count > 0)
        {
            StatusText.Text = string.Join(RichText.Separator, parts);
        }
    }

    /// <summary>The right-click menu's row: the selection goes into the basket.</summary>
    private void AddSelectionToBasket() => AddToBasket(Treemap.SelectedNodes.ToList());

    // ------------------------------------------------------------------ carrying from the map

    /// <summary>Shows the ghost beside the pointer and lights the basket as the place to drop.</summary>
    /// <param name="nodes">The real items of the selection.</param>
    private void StartCarry(IReadOnlyList<FsNode> nodes)
    {
        HideTooltip();
        _carried = nodes.Where(node => node.Parent is not null && !SystemProtection.Current.IsProtected(node)).ToList();
        bool anything = _carried.Count > 0;
        SizeMeasure measure = Treemap.SizeMode;

        CarryIcon.Glyph = Icons.Get(anything ? "Basket" : "Lock");
        _carryIconBrush?.Dispose();
        _carryIconBrush = CarryIcon.Bind(Controls.Icon.ForegroundProperty, this.GetResourceObservable(anything ? "Link" : "TextDim"));
        CarryTitle.Text = anything
            ? Strings.Format("Basket_Carry", _carried.Count, SizeFormatter.Format(_carried.Sum(node => node.SizeFor(measure))))
            : string.Join(", ", nodes.Take(3).Select(node => node.Name));
        CarryHint.Text = Strings.Get(anything ? "Basket_DropHint" : "Basket_Protected");
        CarryGhost.IsVisible = true;
        BasketButton.Classes.Set("primary", anything);
    }

    /// <summary>Moves the ghost with the pointer and says when a release would add.</summary>
    /// <param name="e">The pointer move; the map holds the capture, so it arrives over the toolbar too.</param>
    private void MoveCarry(PointerEventArgs e)
    {
        Point position = e.GetPosition(CarryLayer);
        CarryGhost.Measure(new Size(CarryGhost.MaxWidth, double.PositiveInfinity));
        Size ghost = CarryGhost.DesiredSize;
        // Below and to the left of the pointer: the basket is at the right edge, and the ghost must not cover it.
        double left = Math.Clamp(position.X - ghost.Width - 10, 0, Math.Max(0, CarryLayer.Bounds.Width - ghost.Width));
        double top = Math.Clamp(position.Y + 18, 0, Math.Max(0, CarryLayer.Bounds.Height - ghost.Height));
        Canvas.SetLeft(CarryGhost, Math.Round(left));
        Canvas.SetTop(CarryGhost, Math.Round(top));
        if (_carried.Count > 0)
        {
            CarryHint.Text = Strings.Get(IsOverBasket(e) ? "Basket_ReleaseHint" : "Basket_DropHint");
        }
    }

    /// <summary>Ends the carry: a release over the basket adds the items, anywhere else nothing happens.</summary>
    /// <param name="e">The release, or null when the pointer was taken away.</param>
    private void EndCarry(PointerReleasedEventArgs? e)
    {
        CarryGhost.IsVisible = false;
        BasketButton.Classes.Set("primary", false);
        if (e is not null && _carried.Count > 0 && IsOverBasket(e))
        {
            AddToBasket(_carried);
        }
        _carried = new List<FsNode>();
    }

    /// <summary>Whether the pointer is over the basket button or within a few pixels of it.</summary>
    private bool IsOverBasket(PointerEventArgs e) =>
        new Rect(BasketButton.Bounds.Size).Inflate(DropSlack).Contains(e.GetPosition(BasketButton));

    // ------------------------------------------------------------------ the popup

    /// <summary>Creates the popup under the basket button; its content is rebuilt each time it opens.</summary>
    /// <returns>The flyout, right-aligned because the button sits near the window's edge.</returns>
    private Flyout CreateBasketFlyout()
    {
        var host = new Border { CornerRadius = new CornerRadius(BasketInnerRadius + 1), BorderThickness = new Thickness(1), Width = BasketWidth, ClipToBounds = true };
        host.Bind(Border.BackgroundProperty, this.GetResourceObservable("MenuBg"));
        host.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
        var flyout = new Flyout { Content = host, Placement = PlacementMode.BottomEdgeAlignedRight, ShowMode = FlyoutShowMode.Transient };
        flyout.Opening += (_, _) =>
        {
            PruneBasket();
            host.Child = BuildBasketPopup(host);
        };
        flyout.Closed += (_, _) => _basketLeftOut.Clear();
        return flyout;
    }

    /// <summary>Builds the popup: a header with the total, the items beside the picked item's details, and the two deletes.</summary>
    /// <param name="host">The popup's frame; a click on a row or a remove button rebuilds its content.</param>
    /// <returns>The content for <paramref name="host"/>.</returns>
    private Control BuildBasketPopup(Border host)
    {
        SizeMeasure measure = Treemap.SizeMode;
        void Rebuild() => host.Child = BuildBasketPopup(host);
        host.Width = _basket.Count == 0 ? BasketEmptyWidth : BasketWidth;

        var layout = new DockPanel();
        Border header = BasketBand(BasketHeader(measure), new Thickness(0, 0, 0, 1), new CornerRadius(BasketInnerRadius, BasketInnerRadius, 0, 0));
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);

        if (_basket.Count == 0)
        {
            layout.Children.Add(new TextBlock { Text = Strings.Get("Basket_Empty"), FontSize = FontSizes.Body, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 18, 16, 20), Classes = { "dim" } });
            return layout;
        }

        Border footer = BasketBand(BasketFooter(), new Thickness(0, 1, 0, 0), new CornerRadius(0, 0, BasketInnerRadius, BasketInnerRadius));
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);

        FsNode picked = _basketPicked is not null && _basket.Items.Contains(_basketPicked) ? _basketPicked : _basket.Items[0];
        var rows = new StackPanel();
        foreach (FsNode item in _basket.Items)
        {
            rows.Children.Add(BasketRow(item, ReferenceEquals(item, picked), measure, Rebuild));
        }
        if (_basketLeftOut.Count > 0)
        {
            var note = new StackPanel { Margin = new Thickness(12, 9, 12, 9) };
            TipLine(note, TipGlyph("Lock"), RichText.Dim(Strings.Format("Basket_LeftOut", string.Join(", ", _basketLeftOut.Take(6)))));
            rows.Children.Add(note);
        }
        var list = new Border
        {
            Width = BasketListWidth,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = rows, MaxHeight = 380, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
        };
        list.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
        DockPanel.SetDock(list, Dock.Left);
        layout.Children.Add(list);
        layout.Children.Add(BasketDetails(picked, measure));
        return layout;
    }

    /// <summary>The radius of the popup's corners inside its one-pixel outline.</summary>
    private const double BasketInnerRadius = 7;

    /// <summary>A strip of the popup on the panel color, with a hairline toward the list.</summary>
    /// <param name="content">What the strip holds.</param>
    /// <param name="line">Which of its edges carry the hairline.</param>
    /// <param name="corners">The corners it rounds itself: the popup's clip is rectangular, so a strip at the top or bottom edge would
    /// otherwise poke square corners out of the rounded frame.</param>
    private Border BasketBand(Control content, Thickness line, CornerRadius corners)
    {
        var band = new Border { Child = content, BorderThickness = line, Padding = new Thickness(16, 11, 16, 11), CornerRadius = corners };
        band.Bind(Border.BackgroundProperty, this.GetResourceObservable("Panel"));
        band.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
        return band;
    }

    /// <summary>The header: the basket's name on the left, how many items and how much they free on the right.</summary>
    private Control BasketHeader(SizeMeasure measure)
    {
        var header = new DockPanel();
        if (_basket.Count > 0)
        {
            var total = new TextBlock { FontSize = FontSizes.Body, VerticalAlignment = VerticalAlignment.Center };
            RichText.Fill(total, RichText.Format("Basket_Summary",
                RichText.Plain(_basket.Count.ToString("N0", System.Globalization.CultureInfo.CurrentCulture)),
                RichText.Accent(SizeFormatter.Format(_basket.TotalSize(measure)))), this);
            DockPanel.SetDock(total, Dock.Right);
            header.Children.Add(total);
        }
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
        title.Children.Add(Icons.Make("Basket", 17, "Link"));
        title.Children.Add(new TextBlock { Text = Strings.Get("Basket_Title"), FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        header.Children.Add(title);
        return header;
    }

    /// <summary>One item: icon, name over its folder, size, and a button that takes it out; a click picks it for the details.</summary>
    /// <param name="item">The item.</param>
    /// <param name="picked">True marks the row whose details are showing.</param>
    /// <param name="measure">The size to show.</param>
    /// <param name="rebuild">Redraws the popup after a pick or a removal.</param>
    private Control BasketRow(FsNode item, bool picked, SizeMeasure measure, Action rebuild)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 10, Margin = new Thickness(12, 8, 8, 8) };
        Icon icon = Icons.Make(item.IsDirectory ? "Folder" : "File", 15, item.IsDirectory ? "Link" : "TextDim");
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 2, 0, 0);
        grid.Children.Add(icon);

        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(new TextBlock { Text = item.Name, FontSize = FontSizes.Body, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = item.Parent?.FullPath ?? string.Empty, FontSize = FontSizes.Caption, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } });
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        long bytes = item.IsHardLinkDuplicate ? item.LinkedSize : item.SizeFor(measure);
        var size = new TextBlock { Text = SizeFormatter.Format(bytes), FontSize = FontSizes.Body, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(size, 2);
        grid.Children.Add(size);

        var remove = new Button { Classes = { "tool" }, Width = 26, Height = 26, Padding = new Thickness(0), Content = Icons.Make("Close", 13, "TextDim"), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(remove, Strings.Get("Basket_Remove"));
        Avalonia.Automation.AutomationProperties.SetName(remove, Strings.Get("Basket_Remove"));
        remove.Click += (_, e) =>
        {
            e.Handled = true;
            _basket.Remove(item);
            rebuild();
        };
        Grid.SetColumn(remove, 3);
        grid.Children.Add(remove);

        // The row style is a fixed 50 px with side padding; these rows grow with a wrapped name and path.
        var row = new Button { Classes = { "row", "flat" }, Content = grid, Height = double.NaN, Padding = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Top };
        row.Click += (_, _) =>
        {
            _basketPicked = item;
            rebuild();
        };
        var frame = new Border { Child = row, BorderThickness = new Thickness(picked ? 2 : 0, 0, 0, 1), Padding = new Thickness(picked ? 0 : 2, 0, 0, 0) };
        frame.Bind(Border.BorderBrushProperty, this.GetResourceObservable(picked ? "Accent" : "Stroke"));
        if (picked)
        {
            frame.Bind(Border.BackgroundProperty, this.GetResourceObservable("Control"));
        }
        return frame;
    }

    /// <summary>Everything known about the picked item: name, full path, size, share of the scan and the same fact lines as the map's hover card.</summary>
    /// <param name="item">The picked item.</param>
    /// <param name="measure">The size the figures use.</param>
    private Control BasketDetails(FsNode item, SizeMeasure measure)
    {
        var details = new StackPanel { Margin = new Thickness(16, 14, 16, 16), Spacing = 12 };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        Icon icon = Icons.Make(item.IsDirectory ? "Folder" : "File", 18, item.IsDirectory ? "Link" : "TextDim");
        icon.VerticalAlignment = VerticalAlignment.Top;
        head.Children.Add(icon);
        var names = new StackPanel { Spacing = 3 };
        names.Children.Add(new TextBlock { Text = item.Name, FontSize = 14, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        names.Children.Add(new TextBlock { Text = item.FullPath, FontSize = FontSizes.Caption, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } });
        Grid.SetColumn(names, 1);
        head.Children.Add(names);
        details.Children.Add(head);

        long bytes = item.IsHardLinkDuplicate ? item.LinkedSize : item.SizeFor(measure);
        var size = new TextBlock { Text = SizeFormatter.Format(bytes), FontSize = 20, FontWeight = FontWeight.Bold };
        details.Children.Add(size);
        if (_root is not null && _root.SizeFor(measure) > 0 && !item.IsHardLinkDuplicate)
        {
            var share = new TextBlock { FontSize = FontSizes.Small, Margin = new Thickness(0, -8, 0, 0) };
            string percent = InspectSummary.Percent(InspectSummary.Fraction(item.SizeFor(measure), _root.SizeFor(measure)));
            RichText.Part[] parts = RichText.Format("Inspect_Of", RichText.Accent(percent), RichText.Plain(_root.Name));
            RichText.Fill(share, parts.Select(part => part.Bold ? part : part with { BrushKey = "TextDim" }), this);
            details.Children.Add(share);
        }

        var facts = new StackPanel { Spacing = 6 };
        AddTipFacts(facts, item, measure);
        details.Children.Add(facts);

        var links = new WrapPanel { Orientation = Orientation.Horizontal };
        links.Children.Add(BasketLink("Treemap", "Changes_ShowOnMap", () => ShowOnMap(item)));
        links.Children.Add(BasketLink("Info", "Menu_Inspect", () =>
        {
            Treemap.SelectedNode = item;
            ShowInspect();
        }));
        details.Children.Add(links);
        return details;
    }

    /// <summary>A small button under the details that closes the popup and goes somewhere with the picked item.</summary>
    private Button BasketLink(string icon, string textKey, Action action)
    {
        var button = new Button { Classes = { "tool" }, Height = 30, Padding = new Thickness(10, 0, 12, 0), Margin = new Thickness(0, 0, 8, 6), Content = Icons.WithText(icon, Strings.Get(textKey), 14) };
        button.Click += (_, _) =>
        {
            _basketFlyout?.Hide();
            action();
        };
        return button;
    }

    /// <summary>The foot: empty the basket on the left; delete for good and, as the main button, move to the Recycle Bin on the right.</summary>
    /// <remarks>Both deletes close the popup and go through the map's own: the question with the list and the program-place warning,
    /// progress with Stop, and the report of what was refused. What is gone leaves the basket; what stayed is still in it.</remarks>
    private Control BasketFooter()
    {
        var footer = new DockPanel();
        var empty = new Button { Classes = { "link" }, Content = Strings.Get("Basket_EmptyIt"), FontSize = FontSizes.Body, VerticalAlignment = VerticalAlignment.Center };
        empty.Click += (_, _) =>
        {
            _basketFlyout?.Hide();
            _basket.Clear();
        };
        DockPanel.SetDock(empty, Dock.Left);
        footer.Children.Add(empty);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var forever = new Button { Classes = { "outline" }, Height = 32, Padding = new Thickness(14, 0), Content = Strings.Get("Main_DeletePermanently") };
        forever.Bind(Button.ForegroundProperty, this.GetResourceObservable("Danger"));
        forever.Bind(Button.BorderBrushProperty, this.GetResourceObservable("Danger"));
        ToolTip.SetTip(forever, Strings.Get("Main_DeletePermanentlyTip"));
        forever.Click += (_, _) =>
        {
            _basketFlyout?.Hide();
            DeletePermanentlyAsync(_basket.Items.ToList()).Detach();
        };
        var recycle = new Button { Classes = { "primary" }, Height = 32, Padding = new Thickness(14, 0), Content = Icons.WithText("Delete", Strings.Get("Main_MoveToRecycleBin"), 14) };
        recycle.Click += (_, _) =>
        {
            _basketFlyout?.Hide();
            DeleteNodes(_basket.Items.ToList()).Detach();
        };
        bool busy = _scanCts is not null || _deleteStop is not null;
        forever.IsEnabled = recycle.IsEnabled = !busy;
        actions.Children.Add(forever);
        actions.Children.Add(recycle);
        footer.Children.Add(actions);
        return footer;
    }
}
