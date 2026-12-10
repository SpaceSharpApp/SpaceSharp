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

/// <summary>The toolbar: how it gives way when the window is narrow, and what its buttons do.</summary>
public partial class MainWindow
{
    // ------------------------------------------------------------------ the toolbar's room

    private int _toolbarStage;
    private TextBlock? _paletteName;

    private void TopBar_SizeChanged(object? sender, SizeChangedEventArgs e) => FitToolbar();

    /// <summary>The tightest fit the toolbar has.</summary>
    private const int LastToolbarStage = 5;

    /// <summary>Makes the toolbar's two groups fit side by side: drops the labels, then the view buttons' text, then the palette's name,
    /// then the zoom buttons, then the Scan folder button's text, so nothing is cut off down to the window's smallest width.</summary>
    private void FitToolbar()
    {
        double width = TopBar.Bounds.Width - TopBar.Padding.Left - TopBar.Padding.Right;
        if (width <= 0)
        {
            return;
        }
        for (int stage = 0; stage <= LastToolbarStage; stage++)
        {
            ApplyToolbarStage(stage);
            ToolbarLeft.Measure(Size.Infinity);
            ToolbarRight.Measure(Size.Infinity);
            if (ToolbarLeft.DesiredSize.Width + ToolbarRight.DesiredSize.Width + 16 <= width)
            {
                return;
            }
        }
    }

    /// <summary>Puts the toolbar in one of its six fits.</summary>
    /// <param name="stage">0 shows everything; 1 drops the "Color by" and "Palette" labels; 2 also reduces the view buttons to icons; 3 also hides the palette's name;
    /// 4 also hides the zoom buttons, which the mouse wheel and the plus and minus keys stand in for; 5 also reduces Scan folder to its icon.
    /// On any view but the map, Color by and Palette are hidden at every stage.</param>
    private void ApplyToolbarStage(int stage)
    {
        _toolbarStage = stage;
        // Color by and Palette color the map, so they are in the way on every other view.
        bool showsMapColors = Treemap.IsVisible;
        ColorCombo.IsVisible = PaletteButton.IsVisible = MapColorsDivider.IsVisible = showsMapColors;
        ColorLabel.IsVisible = PaletteLabel.IsVisible = showsMapColors && stage < 1;
        PaletteButton.Margin = stage < 1 ? default : new Thickness(10, 0, 0, 0);   // the label carried the gap

        bool showViewText = stage < 2;
        MapViewButton.Content = showViewText ? Icons.WithText("Treemap", Strings.Get("Main_ViewMap")) : Icons.Make("Treemap", 15);
        TreeButton.Content = showViewText ? Icons.WithText("Tree", Strings.Get("Main_ViewTree")) : Icons.Make("Tree", 15);
        InsightsButton.Content = showViewText ? Icons.WithText("Info", Strings.Get("Main_ViewInsights")) : Icons.Make("Info", 15);
        StatisticsButton.Content = showViewText ? Icons.WithText("Statistics", Strings.Get("Main_ViewStatistics")) : Icons.Make("Statistics", 15);
        ChangesButton.Content = showViewText ? Icons.WithText("Sync", Strings.Get("Main_ViewChanges")) : Icons.Make("Sync", 15);

        if (_paletteName is not null)
        {
            _paletteName.IsVisible = stage < 3;
        }
        PaletteButton.Width = stage < 3 ? 250 : 150;

        ZoomDivider.IsVisible = ZoomOutButton.IsVisible = ZoomLabel.IsVisible = ZoomInButton.IsVisible = stage < 4;

        bool showScanText = stage < 5;
        ScanFolderButton.Content = showScanText ? Icons.WithText("ScanFolder", Strings.Get("Main_ScanFolder")) : Icons.Make("ScanFolder", 15);
        // Without its text the button says what it does in a tooltip.
        ToolTip.SetTip(ScanFolderButton, showScanText ? null : Strings.Get("Main_ScanFolder"));
    }

    // ------------------------------------------------------------------ toolbar

    private async void ScanFolder_Click(object? sender, RoutedEventArgs e)
    {
        var pickerOptions = new FolderPickerOpenOptions { Title = Strings.Get("Main_ScanFolder"), AllowMultiple = false };
        IReadOnlyList<IStorageFolder> picked = await StorageProvider.OpenFolderPickerAsync(pickerOptions);
        IStorageFolder? folder = picked.Count > 0 ? picked[0] : null;
        string? folderPath = folder?.TryGetLocalPath();
        if (folderPath is not null)
        {
            await ScanAsync(folderPath);
        }
    }

    private void Rescan_Click(object? sender, RoutedEventArgs e)
    {
        if (_scanRoot is not null)
        {
            ScanAsync(_scanRoot).Detach();
        }
    }

    private void Up_Click(object? sender, RoutedEventArgs e)
    {
        FsNode? focus = Treemap.FocusedFolder;
        if (focus?.Parent is { } parent)
        {
            Treemap.FocusOn(parent);
        }
    }

    private void Fit_Click(object? sender, RoutedEventArgs e) => Treemap.ShowAll();
    private void ZoomIn_Click(object? sender, RoutedEventArgs e) => Treemap.ZoomBy(1.25);
    private async void SavePicture_Click(object? sender, RoutedEventArgs e) => await SavePictureAsync();

    /// <summary>Saves the map as it is on screen to a PNG the user names, at twice the screen's pixels so it prints and zooms well.</summary>
    private async Task SavePictureAsync()
    {
        if (_root is null || Treemap.Bounds.Width < 1 || Treemap.Bounds.Height < 1)
        {
            return;
        }
        string suggestedName = DisplayName(_root.FullPath).Replace(':', ' ').Trim();
        string? path = await this.PickSavePathAsync(
            Strings.Get("Main_SavePicture"),
            $"SpaceSharp {suggestedName} {DateTime.Now:yyyy-MM-dd HH.mm}.png",
            "PNG",
            "png",
            mimeType: "image/png");
        if (path is null)
        {
            return;
        }
        try
        {
            using Avalonia.Media.Imaging.RenderTargetBitmap bitmap = Treemap.Snapshot(Math.Max(2, RenderScaling));
            bitmap.Save(path, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            StatusText.Text = Strings.Format("Status_Saved", path);
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is InvalidOperationException)
        {
            await Dialog.Error(this, Strings.Get("Main_SavePicture"), ex.Message);
        }
    }
    private void ZoomOut_Click(object? sender, RoutedEventArgs e) => Treemap.ZoomBy(1 / 1.25);
    private void Cancel_Click(object? sender, RoutedEventArgs e) => _scanCts?.Cancel();

    /// <summary>Shows the side panel when the setting says so and no scan is running. While a scan runs it is hidden: its drives
    /// and scans cannot be acted on until the scan ends, and the window is the scan's alone. The tab strip is rebuilt for the same reason.</summary>
    private void ShowSidePanelUnlessScanning()
    {
        bool scanning = _scanCts is not null;
        SidePanel.IsVisible = _settings.ShowSidePanel && !scanning;
        PanelButton.IsEnabled = !scanning;
        // The tabs follow a scan starting and ending: the scanning tab takes the name of what is scanned and the others wait.
        BuildTabs();
    }

    private void Panel_Click(object? sender, RoutedEventArgs e)
    {
        _settings.ShowSidePanel = !_settings.ShowSidePanel;
        ApplyLook();
    }

    private void ColorMode_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_building)
        {
            return;
        }
        _settings.ColorMode = ColorCombo.SelectedIndex switch
        {
            1 => "ByDepth",
            2 => "ByFileType",
            _ => "ByBranch"
        };
        ApplyLook();
    }

    private void Settings_Click(object? sender, RoutedEventArgs e) => _ = new SettingsWindow(this).ShowModal(this);
    private void About_Click(object? sender, RoutedEventArgs e) => _ = new AboutWindow().ShowModal(this);

    /// <summary>Saves the settings and starts a new instance of this exe, then shuts this one down (used after a language change); a failed start is reported in the status bar.</summary>
    public void RestartApp()
    {
        if (Environment.ProcessPath is not { } exe)
        {
            return;
        }
        _settings.Save();
        App.Instance.Release();
        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.Shutdown();
            }
        }
        catch (Exception ex) when (ex.IsLaunchFailure())
        {
            StatusText.Text = ex.Message;
        }
    }

    private void Theme_Click(object? sender, RoutedEventArgs e)
    {
        bool dark = !App.IsDark;   // Gold counts as dark, so the toggle leaves it for Light
        _settings.Theme = dark ? "Dark" : "Light";
        App.ApplyTheme();
        ApplySettings();
    }

    /// <summary>Runs the keyboard shortcut for a key press and marks the press handled; a key with no shortcut passes through.</summary>
    /// <param name="sender">The window; unused.</param>
    /// <param name="e">The key and modifiers.</param>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (ShortcutFor(e) is not { } run)
        {
            return;
        }
        run();
        e.Handled = true;
    }

    /// <summary>The table of keyboard shortcuts: the first line that matches the key, its modifiers and where the focus is wins.</summary>
    /// <param name="e">The key and modifiers pressed.</param>
    /// <returns>What the shortcut does; null when the press is not a shortcut here, such as a letter typed into the filter box.</returns>
    private Action? ShortcutFor(KeyEventArgs e)
    {
        bool typing = FilterHasFocus;
        bool onMap = !typing && !ChangesShowing && !TreeShowing;
        bool onItems = onMap || (TreeShowing && !typing);   // the Tree view's selected line is the selection too; Enter alone is its own
        bool control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        bool bare = e.KeyModifiers == KeyModifiers.None;
        bool debug = e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Alt);
        bool filterEmpty = string.IsNullOrEmpty(FilterBox.Text);

        return e.Key switch
        {
            Key.Escape when _scanCts is not null => () => _scanCts?.Cancel(),
            Key.Escape when FilterDrawer.IsVisible && !typing && filterEmpty => () => FilterDrawer.IsVisible = false,
            Key.Escape when !filterEmpty && !typing => () => FilterBox.Text = string.Empty,

            // The selection.
            Key.Delete when onItems => () => DeleteNodes(Treemap.SelectedNodes.ToList()).Detach(),
            Key.Enter when alt && onItems => () => ShowProperties(),
            Key.Enter when onMap => () => OpenSelected(),
            Key.C when control && !typing => () => CopyToClipboard(Treemap.SelectedNode?.FullPath),

            // Moving around the map.
            Key.Back when onMap => () => Up_Click(null, new RoutedEventArgs()),
            Key.Home when onMap => () => Treemap.ShowAll(),
            Key.Add or Key.OemPlus when !typing => () => Treemap.ZoomBy(1.25),
            Key.Subtract or Key.OemMinus when !typing => () => Treemap.ZoomBy(1 / 1.25),
            Key.F5 => () => Rescan_Click(null, new RoutedEventArgs()),

            // Hidden debug shortcuts; they come before the plain letters they share.
            Key.U when debug => () => UpdateWindow.ShowPreview(this).Detach(),
            Key.M when debug => () => LoadMock(MockSystem.Drives[0].Root),
            Key.R when debug => () => ToggleRightToLeft(),
            Key.L when debug => () => AuditLayoutAsync().Detach(),

            // Scans and windows.
            Key.I when control => () => ShowInspect(),
            Key.S when control => () => SaveScanAsAsync().Detach(),
            Key.O when control => () => OpenScanAsync().Detach(),
            Key.W when control => () => CloseTab(_tab),
            Key.F when control => () => FocusFilter(),
            Key.D when control && !typing => () => OpenDuplicatesAsync().Detach(),
            Key.P when control && !typing => () => OpenReportAsync().Detach(),
            Key.A when control && !typing => () => SelectMatches_Click(null, new RoutedEventArgs()),
            Key.OemComma when control => () => Settings_Click(null, new RoutedEventArgs()),
            Key.F1 => () => About_Click(null, new RoutedEventArgs()),

            // How the map looks.
            Key.K when !typing => () => ColorCombo.SelectedIndex = (ColorCombo.SelectedIndex + 1) % ColorCombo.ItemCount,
            Key.L when !typing => () => Panel_Click(null, new RoutedEventArgs()),
            Key.G when !typing && bare => ToggleFreeSpace,
            Key.U when !typing && bare => ToggleMapLayout,
            Key.M when !typing && bare => ToggleMapStyle,
            Key.B when !typing => () => NextView(),
            Key.T when !typing && bare => () => new AchievementsWindow().ShowDialog(this),

            _ => null
        };
    }

    /// <summary>G: shows or hides the free space box and says which in the status bar.</summary>
    private void ToggleFreeSpace()
    {
        _settings.ShowFreeSpace = !_settings.ShowFreeSpace;
        ApplySettings();
        StatusText.Text = Strings.Get(_settings.ShowFreeSpace ? "Status_FreeSpaceShown" : "Status_FreeSpaceHidden");
    }

    /// <summary>U: switches the map between boxes by size and uniform boxes and says which in the status bar.</summary>
    private void ToggleMapLayout()
    {
        bool uniform = string.Equals(_settings.MapLayout, "Uniform", StringComparison.OrdinalIgnoreCase);
        _settings.MapLayout = uniform ? "BySize" : "Uniform";
        ApplySettings();
        StatusText.Text = Strings.Format("Status_MapLayout", Strings.Get(uniform ? "MapLayout_BySize" : "MapLayout_Uniform"));
    }

    /// <summary>M: switches the map between the modern and the classic style and says which in the status bar.</summary>
    private void ToggleMapStyle()
    {
        bool classic = string.Equals(_settings.MapStyle, "Classic", StringComparison.OrdinalIgnoreCase);
        _settings.MapStyle = classic ? "Modern" : "Classic";
        ApplySettings();
        StatusText.Text = Strings.Format("Status_MapStyle", Strings.Get(classic ? "MapStyle_Modern" : "MapStyle_Classic"));
    }
}
