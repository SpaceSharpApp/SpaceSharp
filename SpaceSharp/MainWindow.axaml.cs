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

/// <summary>The app's one window: toolbar, map, side panel, status bar, scanning card and the start screen, split across partial files by feature.
/// This file holds the construction, the path row and the filter box.</summary>
public partial class MainWindow : Window
{
    private readonly AppSettings _settings = AppSettings.Current;
    private readonly FolderWalker _scanner = new(PlatformFiles.Current);
    private readonly DispatcherTimer _progressTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private readonly Stopwatch _scanClock = new();
    private CancellationTokenSource? _scanCts;
    private FsNode? _root;
    private string? _scanRoot;
    private long? _scanExpectedBytes;
    private string _scanMethod = "folder walk";
    private WalkProgress _mftProgress;   // MFT scan progress
    private bool _building;   // suppresses combo change handlers
    private readonly DispatcherTimer _filterTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _memoryTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private FileFilter? _filter;
    private FilterResult? _filterResult;

    /// <summary>Builds the window, wires the map's events and the timers, and on open runs what the command line asked for (audit, scene, mock, open or scan) before the update check.</summary>
    public MainWindow()
    {
        InitializeComponent();
        InitTabs();
        ScrollGutter.Reserve(DriveScroller, DriveList);
        ScrollGutter.Reserve(TopListScroller, TopList);
        StatisticsView.Attach(this);
        FolderTreeView.Attach(this);
        InsightsView.Attach(this);
        _filterPanel = new FilterPanel(this, new FilterPanelParts(FilterBox, FilterToggleButton, FilterDrawer, DrawerContent, DrawerFooter, DrawerClearButton));
        _deleteBusy.Width = 460;
        _deleteBusy.Margin = new Thickness(18);
        _deleteBusy.HorizontalAlignment = HorizontalAlignment.Right;
        _deleteBusy.VerticalAlignment = VerticalAlignment.Bottom;
        _deleteBusy.BoxShadow = Chrome.CardShadow();
        _deleteBusy.CornerRadius = new CornerRadius(12);
        _deleteBusy.Padding = new Thickness(18, 16, 18, 14);
        _deleteBusy.BorderThickness = new Thickness(1);
        _deleteBusy.Bind(BackgroundProperty, this.GetResourceObservable("Panel"));
        _deleteBusy.Bind(BorderBrushProperty, this.GetResourceObservable("Stroke"));
        _deleteBusy.Stopped += (_, _) => _deleteStop?.Cancel();
        MapHost.Children.Add(_deleteBusy);
        RestorePlacement();
        TitleBarTheme.Attach(this);
        BuildStatusRight();   // before Build and ApplyLook, which refresh it
        ChangesView.Attach(this);
        Build();
        BuildDrives();
        ApplyLook();

        Treemap.FocusChanged += (_, _) => UpdateNavigation();
        Treemap.ZoomChanged += (_, _) => UpdateZoomControls();
        BuildMinimap();
        Treemap.HoveredNodeChanged += (_, node) => ShowStatus(node);
        WireTooltip();
        WireBasket();
        Treemap.SelectionChanged += (_, node) => ShowStatus(node ?? Treemap.HoveredNode);
        Treemap.NodeActivated += (_, node) => Treemap.FocusOn(node);
        Activated += (_, _) => ReloadNotesIfChanged();
        _progressTimer.Tick += (_, _) => UpdateProgress();
        _liveTimer.Tick += (_, _) => DrawLiveMap();
        _filterTimer.Tick += (_, _) => { _filterTimer.Stop(); ApplyFilter(); };
        _memoryTimer.Tick += (_, _) => UpdateMemory();
        _memoryTimer.Start();
        Treemap.ContextMenu = BuildMenu();
        FolderTreeView.UseMenu(Treemap.ContextMenu);
        ApplyView();
        ShowThemeButton();

        HookResizeHandles();
        HookScanCardDrag();
        HookAchievements();
        // The line between the path and the status text is only there while there is text to set apart.
        StatusText.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty)
            {
                StatusDivider.IsVisible = !string.IsNullOrEmpty(StatusText.Text);
            }
        };
        KeyDown += OnKeyDown;
        Closing += (_, _) =>
        {
            _scanCts?.Cancel();
            KeepPlacement();
            _settings.Save();
        };
        UpdateNavigation();

        Opened += async (_, _) =>
        {
            FitToScreen();
            Task.Run(() => ScanFile.Prune(_settings.KeepScansDays)).Detach();
            if (App.Args.Audit is { } auditFile)
            {
                await RunAuditAsync(auditFile);
                return;
            }
            if (App.Args.Scene is { } scene)
            {
                await PoseAsync(scene);
                return;
            }
            if (App.Args.Mock)
            {
                LoadMock(MockSystem.Drives[0].Root);
            }
            else if (App.Args.OpenFile is { } openFile)
            {
                await OpenScanFileAsync(openFile);
            }
            else if (App.Args.ScanPath is { } startPath)
            {
                await ScanAsync(startPath);
                if (App.Args.CompareFile is { } compareFile && _root is not null)
                {
                    await CompareWithFileAsync(compareFile);
                }
            }
            await CheckForUpdatesAsync();
        };

        App.Instance.ArgumentsReceived += args => Dispatcher.UIThread.Post(() => _ = HandleForwardedArgumentsAsync(args));
        App.Instance.Listen();
        if (OperatingSystem.IsWindows() && _settings.ExplorerMenu)
        {
            // Reinstalled on every start so the Explorer entry keeps pointing at this exe.
            try
            {
                ExplorerIntegration.Install(Strings.Get("Explorer_ScanWith"));
            }
            catch (Exception ex) when (ex.IsFileSystemFailure() || ex is System.Security.SecurityException)
            {
                // A locked-down registry only costs the Explorer entry; the app itself is unaffected.
            }
        }
        if (OperatingSystem.IsWindows())
        {
            // Saved scans open here on a double-click and carry their own icon; refreshed on every start like the Explorer entry.
            try
            {
                FileAssociation.Register();
            }
            catch (Exception ex) when (ex.IsFileSystemFailure() || ex is System.Security.SecurityException)
            {
                // Without it the files still open from the app; only the icon and the double-click are missing.
            }
        }
    }

    // ------------------------------------------------------------------ path row and status

    /// <summary>Enables the Up, Rescan and Close buttons for the current state and rebuilds the breadcrumbs and zoom controls.</summary>
    private void UpdateNavigation()
    {
        bool scanning = _scanCts is not null;
        UpButton.IsEnabled = !scanning && Treemap.FocusedFolder?.Parent is not null;
        RescanButton.IsEnabled = !scanning && _scanRoot is not null;
        CloseScanButton.IsEnabled = !scanning && _root is not null;
        BuildCrumbs();
        UpdateZoomControls();
        UpdateTitle();
    }

    /// <summary>The theme button's icon and tip name what a click gives you: the sun and "light" in the dark theme, the moon and "dark" in the light one.</summary>
    private void ShowThemeButton()
    {
        ThemeIcon.Glyph = Icons.Get(App.IsDark ? "Sun" : "Moon");
        ToolTip.SetTip(ThemeButton, Strings.Get(App.IsDark ? "Main_ThemeToLight" : "Main_ThemeToDark"));
    }

    /// <summary>The window title: the focused folder's path before the app name and version ("C: - SpaceSharp 2.10.0"), or the app alone without a map.</summary>
    private void UpdateTitle()
    {
        string app = WindowBar.AppTitle;   // the title bar reads the folder back out of the title by this ending
        string? path = Treemap.FocusedFolder?.FullPath;
        if (!string.IsNullOrEmpty(path))
        {
            string trimmed = path.TrimEnd('\\', '/');   // "C:\" reads as "C:"
            path = trimmed.Length > 0 ? trimmed : path;
        }
        Title = string.IsNullOrEmpty(path) ? app : $"{path} - {app}";
    }

    /// <summary>The zoom label ("75%" below 1, "3×" above) and the zoom in, out and home buttons; all disabled without a map or during a scan.</summary>
    private void UpdateZoomControls()
    {
        bool hasMap = Treemap.Root is not null && _scanCts is null;
        double zoom = Treemap.Zoom;
        ZoomLabel.Text = !hasMap ? "—" : zoom < 100 ? $"{zoom * 100:0}%" : $"{zoom:N0}×";
        ZoomInButton.IsEnabled = hasMap && zoom < TreemapControl.MaxZoom;
        ZoomOutButton.IsEnabled = hasMap && zoom > 1.0001;
        HomeButton.IsEnabled = hasMap && zoom > 1.0001;
        PictureButton.IsEnabled = hasMap;
    }

    /// <summary>Rebuilds the path at the start of the status bar: a button per step from the root to the folder the map shows, with a
    /// long path folded to its root and last steps, and sets that folder's size and file count in the scan row.</summary>
    private void BuildCrumbs()
    {
        Crumbs.Children.Clear();
        FsNode? focus = Treemap.FocusedFolder;
        if (focus is null)
        {
            Crumbs.Children.Add(new TextBlock { Text = Strings.Get("Crumb_NoScan"), Classes = { "dim" }, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            BreadcrumbInfo.Text = string.Empty;
            return;
        }
        BreadcrumbInfo.Text = Strings.Format("Crumb_Info", SizeFormatter.Format(focus.SizeFor(Treemap.SizeMode)), focus.FileCount);
        var rootToFocus = new List<FsNode>();
        for (FsNode? ancestor = focus; ancestor is not null; ancestor = ancestor.Parent)
        {
            rootToFocus.Add(ancestor);
        }
        rootToFocus.Reverse();

        // The status bar shares its width with the hover text, so a deep path keeps its root and its last steps and folds the rest.
        IReadOnlyList<int?> shown = CrumbTrail.Shown(rootToFocus.Count);
        for (int position = 0; position < shown.Count; position++)
        {
            bool isLast = position == shown.Count - 1;
            if (shown[position] is not { } i)
            {
                var gap = new TextBlock { Text = "…", Classes = { "dim" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(6, 0) };
                ToolTip.SetTip(gap, focus.FullPath);
                Crumbs.Children.Add(gap);
                Crumbs.Children.Add(new TextBlock { Text = "›", Classes = { "dim" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(2, 0) });
                continue;
            }
            FsNode node = rootToFocus[i];
            var button = new Button { Classes = { "crumb" }, Content = node.Name, Tag = node };
            if (isLast)
            {
                button.Classes.Add("last");
            }
            button.Click += (_, _) => Treemap.FocusOn((FsNode)button.Tag!);
            Crumbs.Children.Add(button);
            if (!isLast)
            {
                Crumbs.Children.Add(new TextBlock
                {
                    Text = "›",
                    Classes = { "dim" },
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Margin = new Thickness(2, 0)
                });
            }
        }
    }

    // ------------------------------------------------------------------ filter

    private void FilterBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        _filterTimer.Stop();
        _filterTimer.Start();
    }

    private void ClearFilter_Click(object? sender, RoutedEventArgs e)
    {
        FilterBox.Text = string.Empty;
        Treemap.Focus();
    }

    private void SelectMatches_Click(object? sender, RoutedEventArgs e)
    {
        if (_filterResult is null || _filter is null)
        {
            return;
        }
        Treemap.SelectMany(_filterResult.Matches.Where(n => !n.IsDirectory && _filter.Matches(n)));
    }

    /// <summary>Parses the filter box and applies it to the map; an empty or no-op filter clears the matches.</summary>
    private void ApplyFilter()
    {
        string text = (FilterBox.Text ?? string.Empty).Trim();
        _filter = text.Length == 0 ? null : new FileFilter(FilterSpec.Parse(text), Treemap.SizeMode);
        if (_filter is null || _filter.IsEmpty || _root is null)
        {
            _filterResult = null;
            Treemap.SetFilterMatches(null);
            SyncFilterUi();
            return;
        }
        _filterResult = _filter.Evaluate(_root);
        Treemap.SetFilterMatches(_filterResult.Matches);
        SyncFilterUi();
    }
}
