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

/// <summary>The window's look: fitting the screen, theme, palette, text and the dimming behind dialogs.</summary>
public partial class MainWindow
{
    private int _dimDepth;

    /// <summary>The room kept between a window that is not maximized and the edges of the screen's working area.</summary>
    private const double ScreenGap = 32;
    /// <summary>The part of the working area the window takes when it is restored from the maximized state it opened in.</summary>
    private const double RestoredShare = 0.86;

    /// <summary>Makes the window suit the screen it opens on. A screen with room for the default size keeps it. On a smaller one, a
    /// 1080p screen or a laptop for instance, the default would be a window almost as large as the screen with a strip of desktop
    /// around it, so the window opens maximized; restored, it takes most of the working area, centered. A posed screenshot or a
    /// layout audit is never maximized: it shrinks to the screen in its 16:9 shape, as it always did.</summary>
    private void FitToScreen()
    {
        if (WindowState != WindowState.Normal || Screens.ScreenFromWindow(this) is not { } screen)
        {
            return;
        }

        double workWidth = screen.WorkingArea.Width / RenderScaling;
        double workHeight = screen.WorkingArea.Height / RenderScaling;
        if (Bounds.Width <= workWidth - ScreenGap && Bounds.Height <= workHeight - ScreenGap)
        {
            return;
        }

        bool posed = App.Args.Scene is not null || App.Args.Audit is not null;
        double width;
        double height;
        if (posed)
        {
            double scale = Math.Min(1, Math.Min((workWidth - ScreenGap) / Bounds.Width, (workHeight - ScreenGap) / Bounds.Height));
            width = Math.Max(MinWidth, Math.Round(Bounds.Width * scale));
            height = Math.Max(MinHeight, Math.Round(Bounds.Height * scale));
        }
        else
        {
            width = Math.Max(MinWidth, Math.Round(Math.Min(Bounds.Width, workWidth * RestoredShare)));
            height = Math.Max(MinHeight, Math.Round(Math.Min(Bounds.Height, workHeight * RestoredShare)));
        }

        Width = width;
        Height = height;
        Position = new PixelPoint(
            screen.WorkingArea.X + (int)((screen.WorkingArea.Width - width * RenderScaling) / 2),
            screen.WorkingArea.Y + (int)((screen.WorkingArea.Height - height * RenderScaling) / 2));
        if (!posed)
        {
            // The size above is what the window returns to; it opens filling the screen.
            WindowState = WindowState.Maximized;
        }
    }

    /// <summary>Dims the window while a dialog is open over it; nested calls are counted.</summary>
    /// <param name="on">True when a dialog opens, false when it closes; the overlay shows while more dialogs have opened than closed and the Dialog dim setting is above 0.</param>
    public void Dim(bool on)
    {
        _dimDepth = Math.Max(0, _dimDepth + (on ? 1 : -1));
        DimOverlay.Opacity = Math.Clamp(_settings.DialogDim, 0, 90) / 100.0;
        DimOverlay.IsVisible = _dimDepth > 0 && DimOverlay.Opacity > 0;
    }

    /// <summary>Re-reads every setting that shows on screen after the Settings window changed one: palettes, toolbar, map look, free space, lists and views.</summary>
    public void ApplySettings()
    {
        UpdateMinimap();
        _building = true;
        FillPalettes();
        _building = false;
        FitToolbar();
        UpdateCompareUi();
        ApplyLook();
        _root?.SetFreeSpaceVisible(_settings.ShowFreeSpace, Treemap.SizeMode);
        Treemap.Refresh();
        RefreshTopList();
        RefreshInsights();
        ChangesView.Refresh();
        ShowThemeButton();
        if (_dimDepth > 0)
        {
            DimOverlay.Opacity = Math.Clamp(_settings.DialogDim, 0, 90) / 100.0;
            DimOverlay.IsVisible = DimOverlay.Opacity > 0;
        }
    }

    /// <summary>Makes the side panel's edge and the drive list's bottom edge draggable, within limits that keep the map and the lists usable.</summary>
    private void HookResizeHandles()
    {
        Drag(PanelResizeHandle, horizontal: true, () => SidePanel.Bounds.Width, panelWidth =>
        {
            panelWidth = Math.Clamp(panelWidth, SidePanelMinWidth, Math.Max(SidePanelMinWidth, Bounds.Width - 400));
            SidePanel.Width = panelWidth;
            _settings.SidePanelWidth = panelWidth;
        });
        Drag(DriveResizeHandle, horizontal: false, () => DriveScroller.Bounds.Height, listHeight =>
        {
            listHeight = Math.Clamp(listHeight, 72, Math.Max(72, SidePanel.Bounds.Height - 200));
            DriveScroller.MaxHeight = listHeight;
            _settings.DriveListHeight = listHeight;
        });
    }

    /// <summary>Lets a handle drag a size: the size at the press plus the pointer's travel is passed to <paramref name="applySize"/>.</summary>
    /// <param name="handle">The control to press and drag; it captures the pointer for the duration.</param>
    /// <param name="horizontal">True to follow the pointer's X (mirrored in right-to-left layouts), false to follow its Y.</param>
    /// <param name="currentSize">Read once at the press, in device-independent pixels, as the base the travel is added to.</param>
    /// <param name="applySize">
    /// Called on the UI thread for every move with the new size, which may exceed the caller's limits; the caller clamps and applies it.
    /// Settings are saved when the drag ends.
    /// </param>
    private void Drag(Control handle, bool horizontal, Func<double> currentSize, Action<double> applySize)
    {
        double pressPosition = 0;
        double sizeAtPress = 0;
        bool dragging = false;

        double Along(PointerEventArgs e)
        {
            Point position = e.GetPosition(this);
            if (!horizontal)
            {
                return position.Y;
            }
            return FlowDirection == FlowDirection.RightToLeft ? -position.X : position.X;
        }

        handle.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)
            {
                return;
            }
            dragging = true;
            pressPosition = Along(e);
            sizeAtPress = currentSize();
            e.Pointer.Capture(handle);
            e.Handled = true;
        };
        handle.PointerMoved += (_, e) =>
        {
            if (dragging)
            {
                applySize(sizeAtPress + Along(e) - pressPosition);
            }
        };
        handle.PointerReleased += (_, e) =>
        {
            if (!dragging)
            {
                return;
            }
            dragging = false;
            e.Pointer.Capture(null);
        };
        handle.PointerCaptureLost += (_, _) => dragging = false;
    }

    /// <summary>Applies the settings to this window's map, side panel, drive list and filter layout.</summary>
    private void ApplyLook()
    {
        ApplyLook(Treemap, _settings, App.IsDark);
        ShowSidePanelUnlessScanning();
        SidePanel.Width = Math.Max(SidePanelMinWidth, _settings.SidePanelWidth);
        PanelButton.Classes.Set("primary", _settings.ShowSidePanel);
        PanelButton.Classes.Set("tool", !_settings.ShowSidePanel);
        SizeDriveList();
        ApplyFilterLayout();
        RecolorFilterSwatches();
    }

    /// <summary>Applies the map options from the settings to a treemap control.</summary>
    /// <param name="map">The map to configure: the main one or the Settings preview.</param>
    /// <param name="settings">The values to read; unparseable color strings fall back to the control's defaults or to the theme's text color.</param>
    /// <param name="dark">Which theme's palette choice applies.</param>
    internal static void ApplyLook(TreemapControl map, AppSettings settings, bool dark)
    {
        map.Scheme = Palette.Find(settings.PaletteFor(dark), dark);
        map.ColorMode = settings.ColorMode switch
        {
            "ByDepth" => ColorMode.ByDepth,
            "ByFileType" => ColorMode.ByFileType,
            _ => ColorMode.ByBranch
        };
        map.SizeMode = settings.SizeOnDisk ? SizeMeasure.SizeOnDisk : SizeMeasure.FileSize;
        map.LabelScale = settings.LabelSize switch
        {
            "Smallest" => 0.8,
            "Smaller" => 0.9,
            "Large" => 1.15,
            "Larger" => 1.3,
            _ => 1.0
        };
        map.LabelHalo = settings.LabelHalo;
        map.MergeSingleFolderChains = settings.MergeChains;
        map.AnimateZoom = settings.AnimateZoom && !settings.ReduceMotion;
        map.ReduceMotion = settings.ReduceMotion;
        map.Density = Enum.TryParse<MapDensity>(settings.Density, out MapDensity density) ? density : MapDensity.Normal;
        map.Bias = settings.Bias;
        map.Padding = settings.Padding;
        map.FontFamilyName = Accessibility.MapFontName(settings);
        map.Style = Enum.TryParse<MapStyle>(settings.MapStyle, out MapStyle style) ? style : MapStyle.Modern;
        map.Layout = Enum.TryParse<MapLayout>(settings.MapLayout, out MapLayout layout) ? layout : MapLayout.Uniform;
        map.SizesAsBytes = settings.SizesAsBytes;
        map.ShowFileIcons = settings.FileIcons;
        map.FileCenterNames = settings.FileCenterNames;
        map.FileShowSizes = settings.FileShowSizes;
        map.FileShowDates = settings.FileShowDates;
        map.FolderCenterNames = settings.FolderCenterNames;
        map.FolderShowSizes = settings.FolderShowSizes;
        map.FolderShowCounts = settings.FolderShowCounts;
        // Each look has its own settings; the map takes the chosen look's as strength, detail and whether folders join in.
        ShadingLook look = Enum.TryParse(settings.ShadingLook, out ShadingLook parsedLook) ? parsedLook : ShadingLook.Off;
        (int strength, int detail, bool folders) = look switch
        {
            ShadingLook.Edges => (settings.EdgeStrength, 0, settings.EdgeFolders),
            ShadingLook.Pillow => (settings.PillowDepth, settings.PillowSoftness, false),
            ShadingLook.Sheen => (settings.SheenStrength, settings.SheenSpread, false),
            ShadingLook.Layers => (settings.LayerLift, 0, settings.LayerSinkFolders),
            _ => (settings.SideStrength, 0, false)
        };
        map.ShadingLook = look;
        map.ShadingStrength = strength;
        map.ShadingDetail = detail;
        map.ShadingFolders = folders;
        map.Brightness = settings.Brightness;
        map.ShadingScale = settings.ShadingScale;
        map.SetLight(settings.LightX, settings.LightY);
        map.ShowGrid = settings.ShowGrid;
        map.GridThickness = settings.BorderThickness;
        map.GridColor = ParseColor(settings.GridColor) ?? TreemapControl.DefaultGridColor;
        map.HighlightColor = ParseColor(settings.HighlightColor) ?? TreemapControl.DefaultHighlightColor;
        map.TitlePadding = settings.TitlePadding;
        map.TitleBarTint = settings.TitleBarTint;
        map.FolderTextColor = ParseColor(settings.FolderTextColor);
        map.FileTextColor = ParseColor(settings.FileTextColor);
    }

    /// <summary>Parses a color setting such as "#RRGGBB".</summary>
    /// <param name="hex">The stored text; null, blank or unparseable gives null.</param>
    /// <returns>The color, or null when the setting is unset or invalid.</returns>
    private static Color? ParseColor(string? hex) =>
        !string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex, out Color color) ? color : null;
}
