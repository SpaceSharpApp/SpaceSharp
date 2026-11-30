using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>Tabs: several scans open at once, one on screen. The strip under the toolbar shows when there is more than one.</summary>
/// <remarks>The window keeps one scan's state in its fields, as it always has. A tab is that state put aside: switching stores the
/// fields in the tab being left and shows the other tab's tree again through <see cref="ShowTree"/>, the way a scan read from a file
/// is shown. Nothing switches while a scan, a load or a delete is running, since those finish into the fields.</remarks>
public partial class MainWindow
{
    /// <summary>Every open scan keeps its whole tree in memory, so the number is capped.</summary>
    private const int MaxTabs = 8;
    private const double TabTile = 20;
    /// <summary>The dark chip under the cube on the yellow tab: the logo's own hollow color, in both themes.</summary>
    private static readonly Color TabChip = Color.FromRgb(0x16, 0x1B, 0x22);

    /// <summary>One open scan's state while another is on screen; a tab without a root shows the start screen.</summary>
    private sealed class ScanTab
    {
        public FsNode? Root { get; set; }
        public string? ScanRoot { get; set; }
        public DateTime ScanTimeUtc { get; set; }
        public string? OpenedScanMethod { get; set; }
        public string ScanMethod { get; set; } = "folder walk";
        public (bool LinksOnce, bool IncludeHidden, bool UseExclusions)? ScanHow { get; set; }
        public ScanFileInfo? BaselineInfo { get; set; }
        public ScanComparison? Comparison { get; set; }
        /// <summary>The folder the map was zoomed to.</summary>
        public FsNode? Focus { get; set; }
        public string FilterText { get; set; } = string.Empty;
        public bool ChangesShowing { get; set; }
        public bool StatisticsShowing { get; set; }
        public string Status { get; set; } = string.Empty;
        /// <summary>The basket's content: it holds nodes of this tab's tree, so it goes with the tab.</summary>
        public List<FsNode> Basket { get; set; } = new();
    }

    private readonly List<ScanTab> _tabs = new();
    private ScanTab _tab = new();

    /// <summary>True while something is running that will finish into the window's fields, so the tab on screen must stay.</summary>
    private bool TabsBusy => _scanCts is not null || _opening || _deleteStop is not null;

    /// <summary>Starts with one tab and takes Ctrl+Tab before the focus does.</summary>
    private void InitTabs()
    {
        _tabs.Add(_tab);
        // Tunneled: on the way back up, Tab is spent on moving the focus.
        AddHandler(KeyDownEvent, TabKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>Ctrl+Tab goes to the next tab, Ctrl+Shift+Tab to the one before.</summary>
    private void TabKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab || !e.KeyModifiers.HasFlag(KeyModifiers.Control) || _tabs.Count < 2)
        {
            return;
        }
        int step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1;
        int next = (_tabs.IndexOf(_tab) + step + _tabs.Count) % _tabs.Count;
        SwitchToTab(_tabs[next]);
        e.Handled = true;
    }

    /// <summary>Puts the window's scan state into the tab on screen.</summary>
    private void StoreTab()
    {
        _tab.Root = _root;
        _tab.ScanRoot = _scanRoot;
        _tab.ScanTimeUtc = _scanTimeUtc;
        _tab.OpenedScanMethod = _openedScanMethod;
        _tab.ScanMethod = _scanMethod;
        _tab.ScanHow = _scanHow;
        _tab.BaselineInfo = _baselineInfo;
        _tab.Comparison = _comparison;
        _tab.Focus = Treemap.FocusedFolder;
        _tab.FilterText = FilterBox.Text ?? string.Empty;
        _tab.ChangesShowing = _changesShowing;
        _tab.StatisticsShowing = _statisticsShowing;
        _tab.Status = StatusText.Text ?? string.Empty;
        _tab.Basket = _basket.Items.ToList();
    }

    /// <summary>Makes a tab the one on screen: its scan state into the window's fields, then its tree shown the way an opened scan is.</summary>
    /// <param name="tab">The tab to show; the caller has stored or dropped the one that was on screen.</param>
    private void LoadTab(ScanTab tab)
    {
        _tab = tab;
        Treemap.ClearSelection();
        AccessBar.IsVisible = false;
        if (tab.Root is not { } root)
        {
            // An empty tab is the start screen.
            CloseScan(evenWithoutScan: true);
            return;
        }

        _scanRoot = tab.ScanRoot;
        _scanTimeUtc = tab.ScanTimeUtc;
        _openedScanMethod = tab.OpenedScanMethod;
        _scanMethod = tab.ScanMethod;
        _scanHow = tab.ScanHow;
        _baselineInfo = tab.BaselineInfo;
        _comparison = tab.Comparison;
        _changesShowing = tab.ChangesShowing;
        _statisticsShowing = tab.StatisticsShowing;
        // ShowTree applies the filter in the box, so the tab's text goes in first.
        FilterBox.Text = tab.FilterText;
        _filterTimer.Stop();
        ShowTree(root);

        // ShowTree emptied the basket of the other tree's items.
        _basket.Add(tab.Basket, SystemProtection.Current);
        if (tab.Focus is { } focus && !ReferenceEquals(focus, root) && root.IsAncestorOf(focus))
        {
            Treemap.FocusOn(focus, animate: false);
        }
        StatusText.Text = tab.Status;
    }

    /// <summary>Shows another open tab; nothing while a scan, a load or a delete runs.</summary>
    /// <param name="tab">One of the open tabs.</param>
    private void SwitchToTab(ScanTab tab)
    {
        if (ReferenceEquals(tab, _tab) || TabsBusy)
        {
            return;
        }
        StoreTab();
        LoadTab(tab);
    }

    /// <summary>Opens a new tab on the start screen and shows it.</summary>
    /// <returns>True when the tab on screen is now an empty one; false while something runs or when <see cref="MaxTabs"/> are open.</returns>
    private bool NewTab()
    {
        if (TabsBusy)
        {
            return false;
        }
        if (_root is null)
        {
            // The tab on screen is empty already.
            return true;
        }
        if (_tabs.Count >= MaxTabs)
        {
            StatusText.Text = Strings.Format("Tabs_Limit", MaxTabs);
            return false;
        }
        StoreTab();
        var tab = new ScanTab();
        _tabs.Add(tab);
        LoadTab(tab);
        return true;
    }

    /// <summary>Closes a tab and frees its tree; the last tab is emptied instead, which is the start screen.</summary>
    /// <param name="tab">One of the open tabs.</param>
    private void CloseTab(ScanTab tab)
    {
        if (TabsBusy)
        {
            return;
        }
        if (_tabs.Count == 1)
        {
            CloseScan();
            return;
        }
        int index = _tabs.IndexOf(tab);
        _tabs.RemoveAt(index);
        if (ReferenceEquals(tab, _tab))
        {
            LoadTab(_tabs[Math.Min(index, _tabs.Count - 1)]);
            return;
        }
        BuildTabs();
        BuildDrives();
    }

    /// <summary>The open tab that shows a place, if any.</summary>
    /// <param name="rootPath">A scan's root path.</param>
    /// <returns>The tab, the one on screen included; null when no tab has that place open.</returns>
    private ScanTab? TabFor(string rootPath)
    {
        _tab.Root = _root;
        _tab.ScanRoot = _scanRoot;
        return _tabs.FirstOrDefault(tab => tab.Root is not null && tab.ScanRoot is { } place && ScanSwitch.SamePlace(place, rootPath));
    }

    /// <summary>Hands a finished comparison to the tab its scan went to while the comparison ran.</summary>
    /// <param name="root">The scan's tree.</param>
    /// <param name="baseline">The earlier scan it was compared with, or null.</param>
    /// <param name="comparison">The comparison, or null.</param>
    private void KeepComparisonFor(FsNode root, ScanFileInfo? baseline, ScanComparison? comparison)
    {
        if (_tabs.FirstOrDefault(tab => ReferenceEquals(tab.Root, root)) is { } tab)
        {
            tab.BaselineInfo = baseline;
            tab.Comparison = baseline is null ? null : comparison;
        }
    }

    // ------------------------------------------------------------------ the strip

    /// <summary>Rebuilds the strip: one tab per open scan and the button for a new one. It shows as soon as a scan is open, even a
    /// single one, so the button for a second tab is always there; only the bare start screen, one empty tab, goes without it.</summary>
    private void BuildTabs()
    {
        // The tab on screen is named from the window's own fields, which a scan or a load has just set.
        _tab.Root = _root;
        _tab.ScanRoot = _scanRoot;
        TabList.Children.Clear();
        bool scanning = _scanCts is not null;
        bool hasSomethingOpen = _tabs.Count > 1 || _root is not null || scanning;
        TabStrip.IsVisible = hasSomethingOpen;
        if (!hasSomethingOpen)
        {
            return;
        }
        foreach (ScanTab tab in _tabs)
        {
            Button button = TabButton(tab);
            // While a scan runs the window is the scan's alone: its own tab stays lit and says what is being scanned, the others wait.
            button.IsEnabled = !scanning || ReferenceEquals(tab, _tab);
            TabList.Children.Add(button);
        }

        var add = new Button { Classes = { "tool" }, Width = 28, Height = 28, MinWidth = 28, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center, Content = Icons.Make("Add", 14, "TextDim") };
        string tip = Strings.Get("Tabs_New");
        ToolTip.SetTip(add, tip);
        AutomationProperties.SetName(add, tip);
        add.Click += (_, _) => NewTab();
        add.IsEnabled = !scanning;
        TabList.Children.Add(add);
    }

    /// <summary>One tab: a button like the toolbar's view buttons, with the drive's cube, the name and a close button. The tab on
    /// screen is in the accent color, like the picked view.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The tab as a button; the close button inside it takes its own clicks.</returns>
    private Button TabButton(ScanTab tab)
    {
        bool isOpen = ReferenceEquals(tab, _tab);
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(TabMark(tab, isOpen));

        var name = new TextBlock { FontSize = FontSizes.Body, VerticalAlignment = VerticalAlignment.Center };
        (string title, string detail) = TabNames(tab);
        name.Inlines!.Add(new Run(title) { FontWeight = FontWeight.SemiBold });
        if (detail.Length > 0)
        {
            // On the yellow tab the label takes the tab's own text color; a dimmed gray would not read on it.
            var detailRun = new Run("  " + detail) { FontWeight = isOpen ? FontWeight.Medium : FontWeight.Normal };
            if (!isOpen)
            {
                detailRun.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("TextDim"));
            }
            name.Inlines.Add(detailRun);
        }
        name.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(isOpen ? "AccentText" : "Text"));
        content.Children.Add(name);

        // A tab cannot be closed under a running scan; Stop on the scanning card ends it.
        var close = new Button { Classes = { "tabclose" }, Content = Icons.Make("Close", 11, isOpen ? "AccentText" : "TextDim"), IsVisible = _scanCts is null };
        string closeTip = Strings.Get("Tabs_Close");
        ToolTip.SetTip(close, closeTip);
        AutomationProperties.SetName(close, closeTip);
        close.Click += (_, e) =>
        {
            // Inside the tab, which is itself a button: the click is this button's alone.
            e.Handled = true;
            CloseTab(tab);
        };
        content.Children.Add(close);

        // Not "tab": that class is the Settings window's, whose style would win over this one.
        var button = new Button { Classes = { "scantab" }, Content = content };
        if (isOpen)
        {
            button.Classes.Add("open");
        }
        button.Click += (_, _) => SwitchToTab(tab);
        // The middle button closes a tab, as it does in a browser.
        button.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(button).Properties.IsMiddleButtonPressed)
            {
                e.Handled = true;
                CloseTab(tab);
            }
        };
        return button;
    }

    /// <summary>The picture at the start of a tab: the drive's cube with how full it is now, a folder, or the home sign of an empty tab.
    /// On the yellow tab the cube sits on a dark chip, since an amber cube would be lost on yellow.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="isOpen">True for the tab on screen.</param>
    private Control TabMark(ScanTab tab, bool isOpen)
    {
        string iconBrush = isOpen ? "AccentText" : "TextDim";
        if (TabPlace(tab) is not { } place)
        {
            return TabIcon("Home", iconBrush);
        }
        if (!PlatformFiles.Current.IsVolumeRoot(place))
        {
            return TabIcon("Folder", iconBrush);
        }
        if (TabDrive(place) is not { } drive)
        {
            // A drive that is gone keeps its tab, with a plain icon.
            return TabIcon("Drive", iconBrush);
        }
        Control cube = DriveTile(DriveKinds.TintColor(drive.Kind), drive.Fraction, FullnessAlarm(drive.Fraction), isOpen ? TabTile - 6 : TabTile - 2);
        if (!isOpen)
        {
            return cube;
        }
        cube.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { Width = TabTile, Height = TabTile, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(TabChip), Child = cube };
    }

    /// <summary>What a tab shows of the drive behind a place: its label, how full it is and its kind. The pretend PC answers in mock
    /// mode, so its tabs never show this PC's own drives.</summary>
    /// <param name="place">A drive root.</param>
    /// <returns>The label (possibly blank), the used share from 0 to 1 and the kind; null for a drive that is not ready, reports no
    /// size, or is unknown to the mock.</returns>
    private (string? Label, double Fraction, DriveKind Kind)? TabDrive(string place)
    {
        if (_mock)
        {
            MockSystem.Drive? mockDrive = MockSystem.Drives.FirstOrDefault(candidate => string.Equals(candidate.Root, place, StringComparison.OrdinalIgnoreCase));
            if (mockDrive is null)
            {
                return null;
            }
            DriveKind mockKind = Enum.TryParse<DriveKind>(mockDrive.Kind, out DriveKind parsedKind) ? parsedKind : DriveKind.Unknown;
            return (mockDrive.Label, (double)mockDrive.Used / mockDrive.Total, mockKind);
        }

        try
        {
            var drive = new DriveInfo(place);
            if (drive.IsReady && drive.TotalSize > 0)
            {
                return (drive.VolumeLabel, 1 - (double)drive.AvailableFreeSpace / drive.TotalSize, DriveKinds.Detect(place));
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is ArgumentException)
        {
            // The caller draws a plain icon and leaves the label out.
        }
        return null;
    }

    /// <summary>An icon the size of a tab's drive tile.</summary>
    /// <param name="name">The icon's name.</param>
    /// <param name="brushKey">The theme brush it is drawn in.</param>
    private static Control TabIcon(string name, string brushKey)
    {
        Icon icon = Icons.Make(name, 14, brushKey);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Width = TabTile, Height = TabTile, Child = icon };
    }

    /// <summary>The place a tab is named and drawn for: the scan it holds, or, for the tab on screen while a scan runs, the place
    /// being scanned, so that tab does not read "New tab" until the scan is done.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The scan's root path, or null for an empty tab.</returns>
    private string? TabPlace(ScanTab tab)
    {
        if (ReferenceEquals(tab, _tab) && _scanCts is not null && _scanRoot is not null)
        {
            return _scanRoot;
        }
        return tab.Root is null ? null : tab.ScanRoot;
    }

    /// <summary>What a tab is called.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The drive or folder name and, for a drive with a label, the label; "New tab" and nothing for an empty tab.</returns>
    private (string Title, string Detail) TabNames(ScanTab tab)
    {
        if (TabPlace(tab) is not { } place)
        {
            return (Strings.Get("Tabs_New"), string.Empty);
        }
        string title = DisplayName(place);
        if (!PlatformFiles.Current.IsVolumeRoot(place))
        {
            return (title, string.Empty);
        }
        // Without the drive, or without a label, only its name is shown.
        string? label = TabDrive(place)?.Label;
        return (title, string.IsNullOrWhiteSpace(label) ? string.Empty : label);
    }
}
