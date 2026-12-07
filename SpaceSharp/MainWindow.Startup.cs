using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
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

/// <summary>What reaches the window from outside the scan: a second instance's arguments and updates.</summary>
public partial class MainWindow
{
    /// <summary>Acts on the arguments a second instance forwarded: brings the window forward, then opens or scans as asked; a running scan drops the request.</summary>
    /// <param name="rawArgs">The other process's command line as it received it, parsed here with <see cref="CommandLine.Parse"/>.</param>
    private async Task HandleForwardedArgumentsAsync(string[] rawArgs)
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
        Topmost = true;
        Topmost = false; // Activate alone does not reliably bring the window forward

        var arguments = CommandLine.Parse(rawArgs);
        if (arguments.ShowHelp)
        {
            await Dialog.Info(this, "SpaceSharp", CommandLine.HelpText.TrimEnd());
            return;
        }

        // A running scan keeps the window; the forwarded request is dropped.
        if (_scanCts is not null)
        {
            return;
        }

        if (arguments.OpenFile is { } openFile)
        {
            await OpenScanFileAsync(openFile);
        }
        else if (arguments.ScanPath is { } scanPath)
        {
            await ScanAsync(scanPath);
            if (arguments.CompareFile is { } compareFile && _root is not null)
            {
                await CompareWithFileAsync(compareFile);
            }
        }
    }

    /// <summary>Four seconds after startup, asks the updater once and shows the update dialog if a release is available; nothing for portable builds or when the setting is off.</summary>
    private async Task CheckForUpdatesAsync()
    {
        if (!_settings.CheckForUpdates || !Updater.Instance.IsInstalled)
        {
            return;
        }
        await Task.Delay(TimeSpan.FromSeconds(4));
        if (await Updater.Instance.CheckAsync() is null)
        {
            return;
        }
        await UpdateWindow.Show(this);
    }

    /// <summary>Applies the localized strings to the window.</summary>
    private void Build()
    {
        _building = true;
        UpdateTitle();
        ScanFolderButton.Content = Icons.WithText("ScanFolder", Strings.Get("Main_ScanFolder"));
        MapViewButton.Content = Icons.WithText("Treemap", Strings.Get("Main_ViewMap"));
        TreeButton.Content = Icons.WithText("Tree", Strings.Get("Main_ViewTree"));
        InsightsButton.Content = Icons.WithText("Info", Strings.Get("Main_ViewInsights"));
        StatisticsButton.Content = Icons.WithText("Statistics", Strings.Get("Main_ViewStatistics"));
        ChangesButton.Content = Icons.WithText("Sync", Strings.Get("Main_ViewChanges"));
        ToolTip.SetTip(RescanButton, Strings.Get("Main_RescanThisFolder"));
        ToolTip.SetTip(CloseScanButton, Strings.Get("Main_CloseScan") + " (Ctrl+W)");
        ToolTip.SetTip(UpButton, Strings.Get("Main_UpOneFolderBackspace"));
        ToolTip.SetTip(HomeButton, Strings.Get("Main_ShowWholeMapHome"));
        ToolTip.SetTip(PanelButton, Strings.Get("Main_DrivesAndLargestItems"));
        ToolTip.SetTip(ZoomInButton, Strings.Get("Main_ZoomInMouseWheel"));
        PictureButton.Content = Icons.WithText("Camera", Strings.Get("Main_Snapshot"));
        ToolTip.SetTip(PictureButton, Strings.Get("Main_SavePicture"));
        ToolTip.SetTip(ZoomOutButton, Strings.Get("Main_ZoomOutMouseWheel"));
        ToolTip.SetTip(SettingsButton, Strings.Get("Main_SettingsCtrl"));
        ToolTip.SetTip(AboutButton, Strings.Get("About_AboutSpaceSharp"));
        ColorLabel.Text = Strings.Get("Main_ColorBy");
        PaletteLabel.Text = Strings.Get("Main_Palette");
        SetDrivesHeading();
        ScanSizeLabel.Text = Strings.Get("Scan_FoundSoFar");
        ScanRateLabel.Text = Strings.Get("Scan_FilesPerSecond");
        ScanElapsedLabel.Text = Strings.Get("Scan_Elapsed");
        CancelButton.Content = Icons.WithText("Close", Strings.Get("Scan_Stop"), 13);
        ToolTip.SetTip(CancelButton, Strings.Get("Scan_StopTip"));
        StageFindText.Text = Strings.Get("Scan_StageFind");
        StageBuildText.Text = Strings.Get("Scan_StageBuild");
        StageDrawText.Text = Strings.Get("Scan_StageDraw");
        FilterToggleButton.Content = Icons.WithText("Filter", Strings.Get("Main_Filter"));
        ToolTip.SetTip(FilterToggleButton, Strings.Get("Filter_ToggleTip"));
        EmptyScanContent.Children.Clear();
        EmptyScanContent.Children.Add(Icons.Make("ScanFolder", 15));
        EmptyScanContent.Children.Add(new TextBlock { Text = Strings.Get("Start_ScanAFolder"), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        EmptyOpenContent.Children.Clear();
        EmptyOpenContent.Children.Add(Icons.Make("Open", 15));
        EmptyOpenContent.Children.Add(new TextBlock { Text = Strings.Get("Start_OpenASavedScan"), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        DrawerTitle.Text = Strings.Get("Main_Filter");
        DrawerClearButton.Content = Strings.Get("Drawer_ClearAll");
        ToolTip.SetTip(DrawerCloseButton, Strings.Get("Main_Close"));
        ListsTitle.Text = Strings.Get("Notes_Title");
        RefreshTopList();   // hides the section until a scan loads
        ToolTip.SetTip(MapViewButton, Strings.Get("Main_ViewMapTip"));
        ToolTip.SetTip(TreeButton, Strings.Get("Main_ViewTreeTip"));
        ToolTip.SetTip(InsightsButton, Strings.Get("Main_ViewInsightsTip"));
        ToolTip.SetTip(StatisticsButton, Strings.Get("Main_ViewStatisticsTip"));
        ToolTip.SetTip(ChangesButton, Strings.Get("Main_ViewChangesTip"));

        FillPalettes();
        _building = false;
        FitToolbar();
        UpdateCompareUi();
        BuildRecentScans();
    }
}
