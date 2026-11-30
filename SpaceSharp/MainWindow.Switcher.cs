using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>The scan switcher: while a scan is open, the side panel lists the saved scans where the start screen lists the drives, so
/// another drive opens without a scan.</summary>
/// <remarks>Opening a saved scan and starting a scan are kept apart on purpose: saved scans open from their file, drives that have no
/// save sit under their own heading with "Scan now", and scanning a saved one again is the small button on its row.</remarks>
public partial class MainWindow
{
    /// <summary>How many saved scans the panel offers; more than the start screen, which shows the newest few.</summary>
    private const int SwitcherScans = 24;
    private const double SwitcherTile = 46;
    /// <summary>The width of the edge that marks the open scan; the other rows keep the space so every tile lines up.</summary>
    private const double SwitcherEdge = 3;

    /// <summary>Sets the heading over the list: "Drives" on the start screen, "Scans" while a scan is open.</summary>
    private void SetDrivesHeading()
    {
        bool scanOpen = _root is not null;
        DrivesTitle.Text = Strings.Get(scanOpen ? "Switch_Scans" : "Main_Drives");
        DrivesHint.Text = Strings.Get(scanOpen ? "Switch_ScansHint" : "Main_ClickADriveTo");
    }

    /// <summary>Fills the side panel's list with the saved scans, the open one first, and under them the drives that have none.</summary>
    /// <param name="openRoot">The root path of the scan on screen.</param>
    private void BuildScanList(string openRoot)
    {
        // The open scan leads the list, so "where am I" is answered before "where can I go".
        var saved = SavedScans(SwitcherScans)
            .OrderByDescending(scan => ScanSwitch.SamePlace(scan.Info.RootPath, openRoot))
            .ToList();
        foreach (RecentScan scan in saved)
        {
            DriveList.Children.Add(SwitcherScanRow(scan, ScanSwitch.SamePlace(scan.Info.RootPath, openRoot)));
        }

        List<ReadyDrive> drives = ReadyDrives();
        List<string> notScanned = ScanSwitch.NotScanned(drives.Select(drive => drive.Root), saved.Select(scan => scan.Info.RootPath));
        if (notScanned.Count == 0)
        {
            return;
        }
        DriveList.Children.Add(new TextBlock
        {
            Text = Strings.Get("Switch_NotScanned").ToUpper(System.Globalization.CultureInfo.CurrentCulture),
            FontSize = FontSizes.Caption,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.4,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(10, 12, 10, 2),
            Classes = { "dim" }
        });
        foreach (ReadyDrive drive in drives.Where(drive => notScanned.Contains(drive.Root)))
        {
            DriveList.Children.Add(SwitcherDriveRow(drive));
        }
    }

    /// <summary>One saved scan: the drive's tile, its name, how full the drive is now, when it was scanned, and at the end either the
    /// mark of the open scan or the button that scans the place again.</summary>
    /// <param name="scan">The entry.</param>
    /// <param name="isOpen">True for the scan on screen; its row leads to the top of that scan instead of loading it again.</param>
    /// <returns>A drive-styled button; the whole row is the target.</returns>
    private Button SwitcherScanRow(RecentScan scan, bool isOpen)
    {
        (string name, string detail) = Names(scan);
        var nameText = new TextBlock { FontSize = FontSizes.Large, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        nameText.Inlines!.Add(new Run(name) { FontWeight = FontWeight.Bold });
        if (detail.Length > 0)
        {
            // A folder's detail is its full path, which is long: dimmed and wrapped, never cut.
            var detailRun = new Run(" " + detail);
            if (!scan.IsDrive)
            {
                detailRun.FontSize = FontSizes.Small;
                detailRun.FontWeight = FontWeight.Normal;
                detailRun.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("TextDim"));
            }
            nameText.Inlines.Add(detailRun);
        }
        Control end = isOpen ? SwitcherOpenMark() : SwitcherScanAgain(scan);
        Grid.SetColumn(end, 1);
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { nameText, end } };

        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        body.Children.Add(top);
        string? alarm = scan.Total > 0 ? FullnessAlarm(Math.Clamp(scan.Fraction, 0, 1)) : null;
        if (scan.Total > 0)
        {
            Grid bar = CapacityBar(Math.Clamp(scan.Fraction, 0, 1), 5, alarm);
            bar.Margin = new Thickness(0, 3, 0, 4);
            body.Children.Add(bar);
        }
        // A scan that is open in another tab is one click from the screen, with its zoom and filter as they were left.
        ScanTab? inTab = isOpen ? null : TabFor(scan.Info.RootPath);
        body.Children.Add(SwitcherFacts(scan, isOpen, inTab is not null, alarm));

        var edge = new Border { Width = SwitcherEdge, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Stretch };
        if (isOpen)
        {
            edge.Bind(Border.BackgroundProperty, this.GetResourceObservable("Accent"));
        }
        Grid tile = ScanTile(scan, SwitcherTile);
        Grid.SetColumn(tile, 1);
        Grid.SetColumn(body, 2);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"), ColumnSpacing = 10, Children = { edge, tile, body } };

        string tip = scan.Info.RootPath + "\n" + Strings.Format("Switch_ScannedAgo", Ago(scan.Info.ScannedUtc)) + " · " + SizeFormatter.Format(scan.Info.Bytes);
        if (scan.DriftSince is { } drift)
        {
            tip += "\n" + DriftText(drift);
        }
        ToolTip.SetTip(grid, tip);

        var row = new Button { Classes = { "drive" }, Content = grid, Padding = new Thickness(4, 8, 8, 8) };
        if (isOpen)
        {
            row.Bind(Button.BackgroundProperty, this.GetResourceObservable("Control"));
        }
        row.Click += (_, _) =>
        {
            if (isOpen)
            {
                if (_root is { } root)
                {
                    Treemap.FocusOn(root);
                }
                return;
            }
            OpenSavedScan(scan, inTab);
        };
        return row;
    }

    /// <summary>Brings a saved scan to the screen without taking the open one away: the tab that has it already, or a new tab.</summary>
    /// <param name="scan">The entry.</param>
    /// <param name="inTab">The other tab that has this scan open, or null.</param>
    private void OpenSavedScan(RecentScan scan, ScanTab? inTab)
    {
        if (inTab is not null)
        {
            SwitchToTab(inTab);
            return;
        }
        if (!NewTab())
        {
            // The most tabs are open, or something is running; the status bar says which.
            return;
        }
        _ = OpenRecentAsync(scan.Info);
    }

    /// <summary>Scans a place beside the scan on screen: in the tab that has that place open, or in a new tab.</summary>
    /// <param name="rootPath">The drive or folder to scan.</param>
    /// <param name="likeSignature">The signature of the saved scan to repeat, or null to scan by the settings.</param>
    /// <param name="openChanges">True opens the Changes view once the scan has been compared with the one before it.</param>
    private void ScanInOwnTab(string rootPath, string? likeSignature, bool openChanges)
    {
        if (TabFor(rootPath) is { } inTab)
        {
            SwitchToTab(inTab);
        }
        else if (!NewTab())
        {
            return;
        }
        _ = ScanAsync(rootPath, likeSignature, openChanges);
    }

    /// <summary>The line under a saved scan's bar: "On screen", "Open in a tab" or when it was scanned, and the drive's free space or the scan's size.</summary>
    /// <param name="scan">The entry.</param>
    /// <param name="isOpen">True for the scan on screen.</param>
    /// <param name="inOtherTab">True for a scan that is open in another tab.</param>
    /// <param name="alarm">The warning brush for a nearly full drive, which the free figure takes; null for none.</param>
    /// <returns>A two-column line whose left text wraps in a narrow panel.</returns>
    private Grid SwitcherFacts(RecentScan scan, bool isOpen, bool inOtherTab, string? alarm)
    {
        string state = Strings.Format("Switch_ScannedAgo", Ago(scan.Info.ScannedUtc));
        if (isOpen)
        {
            state = Strings.Get("Switch_Showing");
        }
        else if (inOtherTab)
        {
            state = Strings.Get("Switch_InTab");
        }
        var when = new TextBlock
        {
            Text = state,
            FontSize = FontSizes.Caption,
            TextWrapping = TextWrapping.Wrap,
            Classes = { isOpen ? "accent" : "dim" }
        };
        var figure = new TextBlock
        {
            Text = scan.Total > 0 ? Strings.Format("Drive_Free", SizeFormatter.Format(scan.Free)) : SizeFormatter.Format(scan.Info.Bytes),
            FontSize = FontSizes.Caption,
            VerticalAlignment = VerticalAlignment.Top
        };
        if (alarm is not null)
        {
            // In the words too, not only in the bar's color.
            figure.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(alarm));
            figure.FontWeight = FontWeight.SemiBold;
        }
        else
        {
            figure.Classes.Add("dim");
        }
        Grid.SetColumn(figure, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Children = { when, figure } };
    }

    /// <summary>The check that marks the scan on screen, in the place the other rows have their button.</summary>
    private static Control SwitcherOpenMark()
    {
        Icon check = Icons.Make("Check", 15, "Accent");
        check.HorizontalAlignment = HorizontalAlignment.Center;
        check.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Width = 26, Height = 26, Child = check };
    }

    /// <summary>The small button that scans a saved place again, the way its scan was made, and opens what changed.</summary>
    /// <param name="scan">The entry to scan again.</param>
    private Button SwitcherScanAgain(RecentScan scan)
    {
        var button = new Button { Classes = { "tool" }, Width = 26, Height = 26, MinWidth = 26, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center, Content = Icons.Make("Refresh", 13, "TextDim") };
        string tip = Strings.Get("Start_ScanAgainCompare");
        ToolTip.SetTip(button, tip);
        AutomationProperties.SetName(button, tip);
        button.Click += (_, e) =>
        {
            // Inside a row that is itself a button: the click is this button's alone.
            e.Handled = true;
            ScanInOwnTab(scan.Info.RootPath, scan.Info.Method, openChanges: true);
        };
        return button;
    }

    /// <summary>A drive that has no saved scan: clicking it starts one, and the row says so.</summary>
    /// <param name="drive">The drive.</param>
    private Button SwitcherDriveRow(ReadyDrive drive)
    {
        double fraction = (double)(drive.Total - drive.Free) / drive.Total;
        Control tile = DriveTile(DriveKinds.TintColor(drive.Kind), fraction, FullnessAlarm(fraction), SwitcherTile);
        // Left of the tile, the space the saved scans give their edge.
        tile.Margin = new Thickness(SwitcherEdge + 10, 0, 0, 0);

        string label = string.IsNullOrWhiteSpace(drive.Label) ? Strings.Get("Drive_NoLabel") : drive.Label;
        var nameText = new TextBlock { FontSize = FontSizes.Large, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        nameText.Inlines!.Add(new Run(drive.Name + " ") { FontWeight = FontWeight.Bold });
        nameText.Inlines.Add(new Run(label));
        string kind = DriveKinds.Label(drive.Kind) is { } kindLabel ? $"{kindLabel} · {drive.Format}" : drive.Format;
        var facts = new TextBlock { Text = SizeFormatter.Format(drive.Total) + " · " + kind, FontSize = FontSizes.Caption, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0), Classes = { "dim" } };
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { nameText, facts } };
        Grid.SetColumn(body, 1);

        var scanNow = new TextBlock { Text = Strings.Get("Switch_ScanNow"), FontSize = FontSizes.Small, FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center, Classes = { "accent" } };
        Grid.SetColumn(scanNow, 2);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10, Children = { tile, body, scanNow } };
        ToolTip.SetTip(grid, drive.Root);
        var row = new Button { Classes = { "drive" }, Content = grid, Padding = new Thickness(4, 8, 8, 8) };
        row.Click += (_, _) => ScanInOwnTab(drive.Root, likeSignature: null, openChanges: false);
        return row;
    }
}
