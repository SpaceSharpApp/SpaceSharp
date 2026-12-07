using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;
using static SpaceSharp.Views.ViewParts;

namespace SpaceSharp.Views;

/// <summary>The Changes view: the summary it opens with. One sentence says how much fuller or emptier the drive is, a timeline
/// shows every scan made of it, and two short lists name what is responsible, followed down to the folder or file that explains it.</summary>
public sealed partial class ChangesPage
{
    /// <summary>How many items each of the two lists names.</summary>
    private const int SummaryItems = 4;

    private ScrollViewer _summaryView = null!;
    private TextBlock _summaryHeadline = null!, _summarySub = null!, _paceNote = null!;
    private TextBlock _historyHigh = null!, _historyLow = null!, _historyFirst = null!, _historyLast = null!, _historyNote = null!, _historyLoading = null!;
    private HistoryChart _historyChart = null!;
    private Grid _historyBody = null!;
    /// <summary>The scan file behind each dot of the timeline that can be clicked, by the dot's place in the history.</summary>
    private Dictionary<int, string> _historyPicks = new();
    private StackPanel _grewList = null!, _shrankList = null!;
    private Button _summaryButton = null!, _everyButton = null!;
    private Panel _tableTools = null!;
    private bool _summaryMode = true;
    private (FsNode Root, SizeMeasure Measure, ScanComparison? Comparison, ChangeSummary Summary)? _summaryFor;

    /// <summary>The two buttons that choose between the summary and the table of every change.</summary>
    /// <returns>The pair, to go first in the tool row.</returns>
    private StackPanel BuildViewButtons()
    {
        _summaryButton = new Button { Content = Strings.Get("Changes_ViewSummary"), Classes = { "segment" }, Height = 28 };
        _everyButton = new Button { Content = Strings.Get("Changes_ViewEvery"), Classes = { "segment" }, Height = 28 };
        _summaryButton.Click += (_, _) => { _summaryMode = true; Refresh(); };
        _everyButton.Click += (_, _) => { _summaryMode = false; Refresh(); };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        buttons.Children.Add(_summaryButton);
        buttons.Children.Add(_everyButton);

        return buttons;
    }

    /// <summary>Builds the summary: the sentence, the timeline, and the two lists side by side.</summary>
    /// <returns>The scrolling view to put in the page's body.</returns>
    private ScrollViewer BuildSummary()
    {
        _summaryHeadline = new TextBlock { FontSize = 30, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };
        _summarySub = new TextBlock { FontSize = FontSizes.Large, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } };
        var sentence = new StackPanel { Spacing = 6 };
        sentence.Children.Add(_summaryHeadline);
        sentence.Children.Add(_summarySub);

        _grewList = new StackPanel { Spacing = 8 };
        _shrankList = new StackPanel { Spacing = 8 };
        var lists = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,2*"), ColumnSpacing = 24 };
        lists.Children.Add(_grewList);
        Grid.SetColumn(_shrankList, 1);
        lists.Children.Add(_shrankList);

        _paceNote = new TextBlock { FontSize = FontSizes.Emphasis, TextWrapping = TextWrapping.Wrap, IsVisible = false, Classes = { "dim" } };

        // The whole width of the view: on a wide window the lists and the timeline get the room, and nothing is cut short.
        var content = new StackPanel { Spacing = 20, Margin = new Thickness(24, 22, 24, 24) };
        content.Children.Add(sentence);
        content.Children.Add(BuildHistory());
        content.Children.Add(lists);
        content.Children.Add(_paceNote);

        _summaryView = new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, IsVisible = false };

        return _summaryView;
    }

    /// <summary>The timeline: the chart with its highest and lowest size on the left and its first and last date under it.</summary>
    /// <returns>The panel; <see cref="FillHistory"/> fills it.</returns>
    private Border BuildHistory()
    {
        var caption = new TextBlock { Text = Strings.Get("Changes_History").ToUpperInvariant(), FontSize = FontSizes.Caption, FontWeight = FontWeight.SemiBold, Classes = { "dim" } };
        _historyNote = new TextBlock { FontSize = FontSizes.Body, TextWrapping = TextWrapping.Wrap, IsVisible = false, Classes = { "dim" } };

        _historyHigh = new TextBlock { FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Top, TextAlignment = TextAlignment.Right, Classes = { "dim" } };
        _historyLow = new TextBlock { FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Bottom, TextAlignment = TextAlignment.Right, Classes = { "dim" } };
        _historyFirst = new TextBlock { FontSize = FontSizes.Small, HorizontalAlignment = HorizontalAlignment.Left, Classes = { "dim" } };
        _historyLast = new TextBlock { FontSize = FontSizes.Small, HorizontalAlignment = HorizontalAlignment.Right, Classes = { "dim" } };
        _historyChart = new HistoryChart { Height = 130 };
        _historyChart.Picked += index =>
        {
            if (_historyPicks.TryGetValue(index, out string? scanPath))
            {
                PickScanAsync(index, scanPath).Detach();
            }
        };
        _historyChart.Bind(HistoryChart.LineProperty, this.GetResourceObservable("Text"));
        _historyChart.Bind(HistoryChart.RuleProperty, this.GetResourceObservable("Stroke"));
        _historyChart.Bind(HistoryChart.MarkProperty, this.GetResourceObservable("Accent"));
        _historyChart.Bind(HistoryChart.GroundProperty, this.GetResourceObservable("Panel"));

        // Sizes on the left of the chart, dates under it.
        _historyBody = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 12, RowSpacing = 4 };
        var sizes = new Panel();
        sizes.Children.Add(_historyHigh);
        sizes.Children.Add(_historyLow);
        _historyBody.Children.Add(sizes);
        Grid.SetColumn(_historyChart, 1);
        _historyBody.Children.Add(_historyChart);
        var dates = new Panel();
        dates.Children.Add(_historyFirst);
        dates.Children.Add(_historyLast);
        Grid.SetColumn(dates, 1);
        Grid.SetRow(dates, 1);
        _historyBody.Children.Add(dates);

        // Beside the caption while a clicked scan is read: the click shows at once, where reading a large scan takes seconds.
        _historyLoading = new TextBlock { FontSize = FontSizes.Small, FontWeight = FontWeight.SemiBold, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Right };
        _historyLoading.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("Accent"));
        var head = new Panel();
        head.Children.Add(caption);
        head.Children.Add(_historyLoading);

        var lines = new StackPanel { Spacing = 10 };
        lines.Children.Add(head);
        lines.Children.Add(_historyBody);
        lines.Children.Add(_historyNote);

        var panel = new Border { Padding = new Thickness(18, 14, 18, 14), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Child = lines };
        panel.Bind(Border.BackgroundProperty, this.GetResourceObservable("Panel"));
        panel.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));

        return panel;
    }

    /// <summary>Compares with the scan behind a clicked dot. The dot is marked and a line says which scan is being read from the
    /// moment of the click until the comparison is on screen, or until it is given up.</summary>
    /// <param name="index">The dot's place in the history.</param>
    /// <param name="scanPath">The scan file behind it.</param>
    private async Task PickScanAsync(int index, string scanPath)
    {
        if (_historyChart.Loading >= 0)
        {
            return;
        }
        IReadOnlyList<ScanPoint> history = Host.History;
        string when = index < history.Count
            ? history[index].ScannedUtc.ToLocalTime().ToString("d MMM HH:mm", System.Globalization.CultureInfo.CurrentCulture)
            : string.Empty;
        _historyLoading.Text = Strings.Format("Changes_HistoryLoading", when);
        _historyLoading.IsVisible = true;
        _historyChart.Motion = !AppSettings.Current.ReduceMotion;
        _historyChart.Loading = index;
        try
        {
            await Host.CompareWithFileAsync(scanPath);
        }
        finally
        {
            _historyChart.Loading = -1;
            _historyLoading.IsVisible = false;
        }
    }

    /// <summary>Fills the summary from the comparison.</summary>
    /// <param name="root">The scan root.</param>
    /// <param name="measure">File size or size on disk.</param>
    private void RefreshSummary(FsNode root, SizeMeasure measure)
    {
        // The digest walks the whole tree, so it is kept until the scan, the measure or the comparison changes.
        if (_summaryFor is not { } kept || !ReferenceEquals(kept.Root, root) || kept.Measure != measure || !ReferenceEquals(kept.Comparison, Differences))
        {
            _summaryFor = (root, measure, Differences, ChangeDigest.Summarize(root, measure, Differences, SummaryItems));
        }
        ChangeSummary summary = _summaryFor.Value.Summary;

        string name = MainWindow.DisplayName(root.FullPath);
        string ago = ComparedScan is null ? string.Empty : MainWindow.Ago(ComparedScan.ScannedUtc);
        long net = ScannedBytes(root, measure) - ThenOf(root, measure);
        if (net == 0)
        {
            _summaryHeadline.Inlines?.Clear();
            _summaryHeadline.Text = Strings.Format("Changes_SameSize", name, ago);
        }
        else
        {
            RichText.Part amount = RichText.Colored(SizeFormatter.Format(Math.Abs(net)), net > 0 ? Palette.GrewBrush : Palette.ShrankBrush);
            RichText.Fill(_summaryHeadline, RichText.Format(net > 0 ? "Changes_Fuller" : "Changes_Emptier", RichText.Plain(name), amount, RichText.Plain(ago)), this);
        }
        _summarySub.Text = Strings.Format("Changes_InOut", SizeFormatter.Format(summary.Totals.Grew), SizeFormatter.Format(summary.Totals.Shrank), summary.UnchangedFiles);

        FillList(_grewList, Strings.Get("Changes_WhereItWent"), Palette.GrewBrush, summary.Grew, summary.GrewRest, Strings.Get("Changes_NothingIn"), measure, grew: true);
        FillList(_shrankList, Strings.Get("Changes_WhatLeft"), Palette.ShrankBrush, summary.Shrank, summary.ShrankRest, Strings.Get("Changes_NothingOut"), measure, grew: false);
        FillHistory(root, name);
    }

    /// <summary>Fills the timeline, or says that it takes more than one scan to draw one.</summary>
    /// <param name="root">The scan root.</param>
    /// <param name="name">The drive's or folder's name, for the note on how soon it is full.</param>
    private void FillHistory(FsNode root, string name)
    {
        IReadOnlyList<ScanPoint> history = Host.History;
        bool enough = history.Count >= 2;
        _historyBody.IsVisible = enough;
        _historyNote.IsVisible = !enough;
        _historyNote.Text = enough ? string.Empty : Strings.Get("Changes_HistoryOne");
        _paceNote.IsVisible = false;
        if (!enough)
        {
            return;
        }

        (long low, long high) = ScanHistory.Range(history);
        _historyHigh.Text = SizeFormatter.Format(high);
        _historyLow.Text = SizeFormatter.Format(low);
        _historyFirst.Text = history[0].ScannedUtc.ToLocalTime().ToString("d MMM", System.Globalization.CultureInfo.CurrentCulture);
        _historyLast.Text = history[^1].ScannedUtc.ToLocalTime().ToString("d MMM", System.Globalization.CultureInfo.CurrentCulture);

        // A dot can be clicked when its scan is still kept whole, and is not the one on screen or the one already compared with.
        IReadOnlyList<KeptScan> kept = Host.KeptScans;
        _historyPicks = new Dictionary<int, string>();
        for (int i = 0; i < history.Count - 1; i++)
        {
            DateTime at = history[i].ScannedUtc;
            bool compared = ComparedScan is { } current && Math.Abs((current.ScannedUtc - at).TotalSeconds) < 1.5;
            KeptScan? match = kept.FirstOrDefault(scan => Math.Abs((scan.ScannedUtc - at).TotalSeconds) < 1.5);
            if (!compared && match is not null)
            {
                _historyPicks[i] = match.Path;
            }
        }
        _historyChart.Pickable = _historyPicks.Keys.ToHashSet();
        ToolTip.SetTip(_historyChart, _historyPicks.Count > 0 ? Strings.Get("Changes_HistoryTip") : null);

        _historyChart.Points = history;
        _historyChart.ComparedUtc = ComparedScan?.ScannedUtc;
        _historyChart.InvalidateVisual();

        if (ScanHistory.DaysUntilFull(history, root.FreeSpaceNode?.Size ?? 0) is { } days)
        {
            _paceNote.Text = Strings.Format("Changes_Pace", name, days);
            _paceNote.IsVisible = true;
        }
    }

    /// <summary>Fills one of the two lists: its heading, a card per item, and what the items leave unexplained.</summary>
    /// <param name="list">The list's panel.</param>
    /// <param name="heading">The heading over it.</param>
    /// <param name="color">The side's color: grew or shrank.</param>
    /// <param name="drivers">The items, largest first.</param>
    /// <param name="rest">The bytes the items do not account for.</param>
    /// <param name="none">What to say when there are no items.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="grew">True for the list of what grew, which says what is new; false for what left, which says what is gone.</param>
    private void FillList(StackPanel list, string heading, IBrush color, IReadOnlyList<ChangeDriver> drivers, long rest, string none, SizeMeasure measure, bool grew)
    {
        list.Children.Clear();
        list.Children.Add(new TextBlock { Text = heading.ToUpperInvariant(), FontSize = FontSizes.Caption, FontWeight = FontWeight.SemiBold, Foreground = color, Margin = new Thickness(0, 0, 0, 2) });
        if (drivers.Count == 0)
        {
            list.Children.Add(new TextBlock { Text = none, FontSize = FontSizes.Emphasis, Classes = { "dim" } });
            return;
        }

        long largest = Math.Max(1, Math.Abs(drivers[0].Change));
        foreach (ChangeDriver driver in drivers)
        {
            list.Children.Add(DriverCard(driver, color, Math.Abs(driver.Change) / (double)largest, measure, grew));
        }
        if (rest > 0)
        {
            list.Children.Add(new TextBlock { Text = Strings.Format("Changes_Rest", SizeFormatter.Format(rest)), FontSize = FontSizes.Body, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 4, 0, 0), Classes = { "dim" } });
        }
    }

    /// <summary>One item of a list: how much, what, where and why, a bar against the list's largest, and the way to the map.</summary>
    /// <param name="driver">The item.</param>
    /// <param name="color">The side's color.</param>
    /// <param name="share">The item's change against the largest in its list, 0 to 1.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="grew">True in the list of what grew.</param>
    /// <returns>The card.</returns>
    private Border DriverCard(ChangeDriver driver, IBrush color, double share, SizeMeasure measure, bool grew)
    {
        var amount = new TextBlock
        {
            Text = (grew ? "+" : "−") + SizeFormatter.Format(Math.Abs(driver.Change)),
            FontSize = FontSizes.Display,
            FontWeight = FontWeight.Bold,
            Foreground = color,
            MinWidth = 118,
            VerticalAlignment = VerticalAlignment.Center
        };

        var name = new TextBlock { Text = driver.Name, FontSize = FontSizes.Large, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        string where = driver.Folder.FullPath;
        string why = Why(driver, measure, grew);
        var detail = new TextBlock { Text = why.Length == 0 ? where : where + RichText.Separator + why, FontSize = FontSizes.Small, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } };
        ToolTip.SetTip(detail, detail.Text);
        ToolTip.SetTip(name, driver.Node?.FullPath ?? System.IO.Path.Combine(where, driver.Name));

        var middle = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        middle.Children.Add(name);
        middle.Children.Add(detail);
        Border bar = Bar(share, color, 6, 3);
        bar.Margin = new Thickness(0, 4, 0, 0);
        middle.Children.Add(bar);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 14 };
        row.Children.Add(amount);
        Grid.SetColumn(middle, 1);
        row.Children.Add(middle);
        if (driver.Node is { } node)
        {
            var show = new Button { Content = Strings.Get("Changes_ShowOnMap"), Classes = { "tool" }, Height = 28, Padding = new Thickness(10, 0), VerticalAlignment = VerticalAlignment.Center };
            show.Click += (_, _) => Host.ShowOnMap(node);
            Grid.SetColumn(show, 2);
            row.Children.Add(show);
        }

        var card = new Border { Padding = new Thickness(16, 13, 16, 13), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Child = row };
        card.Bind(Border.BackgroundProperty, this.GetResourceObservable("Panel"));
        card.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));

        return card;
    }

    /// <summary>Why an item changed, in a few words: what is new in it or grew, or what is gone from it or shrank.</summary>
    /// <param name="driver">The item.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="grew">True in the list of what grew.</param>
    /// <returns>The words, such as "4,312 new · 18 grew" or "Was 8.12 GB".</returns>
    private static string Why(ChangeDriver driver, SizeMeasure measure, bool grew)
    {
        if (driver.Gone is not null)
        {
            return driver.GoneFiles > 1 ? Strings.Format("Changes_CountGone", driver.GoneFiles) : Strings.Get("Changes_Gone");
        }
        if (driver.Node is { IsDirectory: false } file)
        {
            return file.BaselineSize is null ? Strings.Get("Changes_FileNew") : Strings.Format("Changes_FileWas", SizeFormatter.Format(ThenOf(file, measure)));
        }

        var parts = new List<string>();
        if (grew)
        {
            if (driver.NewFiles > 0)
            {
                parts.Add(Strings.Format("Changes_CountNew", driver.NewFiles));
            }
            if (driver.GrewFiles > 0)
            {
                parts.Add(Strings.Format("Changes_CountGrew", driver.GrewFiles));
            }
        }
        else
        {
            if (driver.GoneFiles > 0)
            {
                parts.Add(Strings.Format("Changes_CountGone", driver.GoneFiles));
            }
            if (driver.ShrankFiles > 0)
            {
                parts.Add(Strings.Format("Changes_CountShrank", driver.ShrankFiles));
            }
        }

        return string.Join(RichText.Separator, parts);
    }
}
