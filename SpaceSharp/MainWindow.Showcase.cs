using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>Posed screenshot scenes on the <see cref="MockSystem"/>, driven by <c>--scene</c> and <c>--shot</c>.</summary>
public partial class MainWindow
{
    /// <summary>The README's scenes, each a screen or dialog posed on the pretend PC; <c>--scene &lt;name&gt;</c> shows one, <c>--shot &lt;file&gt;</c> also captures it.</summary>
    public static readonly string[] Scenes = { "none", "drawer", "insights", "changes", "inspect", "settings", "menu", "start", "about", "update", "light", "duplicates", "tabs", "basket" };

    /// <summary>The docs site's pictures (tools/screenshots_docs.ps1): one screen or state each, on top of the README scenes.</summary>
    public static readonly string[] WikiScenes =
    {
        "wiki-colorby-top", "wiki-colorby-type", "wiki-shading-sheen", "wiki-shading-edges", "wiki-shading-pillow", "wiki-shading-layers",
        "wiki-shading-sidelight", "wiki-shading-off", "wiki-zoomed", "wiki-free-space", "wiki-physical", "wiki-classic", "wiki-rail", "wiki-filtered", "wiki-palette-picker",
        "wiki-shortcuts", "wiki-changes-everything", "wiki-inspect-selection", "wiki-palettes", "wiki-palette-editor",
        "wiki-settings-general", "wiki-settings-behavior", "wiki-settings-appearance", "wiki-settings-text", "wiki-settings-map", "wiki-settings-scanning", "wiki-rtl",
        "wiki-achievements", "wiki-achievement-toast", "wiki-empty-folders", "wiki-duplicates", "wiki-export", "statistics", "tree",
        "wiki-inspect-file", "wiki-settings-accessibility", "wiki-color-vision", "wiki-supporter", "wiki-hover", "wiki-tabs-folder"
    };

    /// <summary>Runs one <c>--scene</c>: sizes the window, poses the scene, and with <c>--shot</c> captures it to a PNG and exits.</summary>
    /// <param name="scene">A name from <see cref="Scenes"/> or <see cref="WikiScenes"/>; unknown names pose the plain map.</param>
    private async Task PoseAsync(string scene)
    {
        AppSettings.Frozen = true;
        PoseDefaults();
        if (App.Args.Size is { } size)
        {
            // The asked size exactly, centered: the fit-to-screen on opening may have shrunk the default window, and must not shrink this.
            Width = size.Width;
            Height = size.Height;
            if (Screens.ScreenFromWindow(this) is { } screen)
            {
                Position = new PixelPoint(
                    screen.WorkingArea.X + (int)((screen.WorkingArea.Width - size.Width * RenderScaling) / 2),
                    screen.WorkingArea.Y + (int)((screen.WorkingArea.Height - size.Height * RenderScaling) / 2));
            }
        }
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // The mirrored window, as Arabic has it; the docs script also starts this scene with --lang ar, so the text is Arabic too.
        if (scene == "wiki-rtl")
        {
            AppLanguages.IsRightToLeft = true;
            FlowDirection = FlowDirection.RightToLeft;
        }

        Window? dialog = await PoseSceneAsync(scene);
        if (dialog is null && scene == "wiki-palettes")
        {
            return;   // wrote its own file and is shutting down
        }

        if (App.Args.Shot is not { } shotFile)
        {
            return;
        }
        await Settle(900);
        await FrameDialogAsync(dialog);
        try
        {
            await CaptureAsync(shotFile, dialog);
            Console.WriteLine($"  {shotFile}");
        }
        catch (Exception ex)
        {
            // The screenshot run reports and still exits cleanly, so a batch of shots goes on.
            Console.Error.WriteLine($"Screenshot failed: {ex.Message}");
        }
        (Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    /// <summary>Puts the settings that would make one person's pictures differ from another's back to their defaults for the pose: the
    /// Accessibility settings and the supporter key. Nothing is saved, since settings are frozen while a scene is posed.</summary>
    private void PoseDefaults()
    {
        MockSystem.UseNeutralSettings(_settings);
        Palette.Reload();
        App.ApplyTheme();
        Accessibility.Refresh();
        ApplySettings();
    }

    /// <summary>Grows the main window around a dialog taller than it, such as Inspect, so the shot shows the dialog on the app and not on the
    /// desktop; both stay centered on the screen. A screen shorter than the dialog still cuts it: pose on a tall enough screen.</summary>
    /// <param name="dialog">The scene's dialog, or null for none.</param>
    private async Task FrameDialogAsync(Window? dialog)
    {
        if (dialog is null || Screens.ScreenFromWindow(this) is not { } screen)
        {
            return;
        }
        double wantedHeight = dialog.Bounds.Height + 80;
        double wantedWidth = dialog.Bounds.Width + 160;
        double maxHeight = screen.WorkingArea.Height / RenderScaling - 16;
        double maxWidth = screen.WorkingArea.Width / RenderScaling - 16;
        double height = Math.Min(Math.Max(Bounds.Height, wantedHeight), maxHeight);
        double width = Math.Min(Math.Max(Bounds.Width, wantedWidth), maxWidth);
        if (Math.Abs(height - Bounds.Height) < 1 && Math.Abs(width - Bounds.Width) < 1)
        {
            return;
        }
        Width = width;
        Height = height;
        Position = new PixelPoint(
            screen.WorkingArea.X + (int)((screen.WorkingArea.Width - width * RenderScaling) / 2),
            screen.WorkingArea.Y + (int)((screen.WorkingArea.Height - height * RenderScaling) / 2));
        await Settle();
        dialog.Position = new PixelPoint(
            Position.X + (int)((Bounds.Width - dialog.Bounds.Width) * RenderScaling / 2),
            Position.Y + (int)((Bounds.Height - dialog.Bounds.Height) * RenderScaling / 2));
        await Settle();
    }

    /// <summary>Puts the window in a scene's state on the pretend PC and returns the dialog it opened, if any.</summary>
    /// <param name="scene">A name from <see cref="Scenes"/> or <see cref="WikiScenes"/>; "start" leaves the start screen, anything unknown shows the plain map.</param>
    /// <returns>
    /// The dialog or window the scene opened over the main window, so the capture can include it and the caller can close it; null when
    /// the scene opened none, or for "wiki-palettes", which writes its own file.
    /// </returns>
    private async Task<Window?> PoseSceneAsync(string scene)
    {
        EnterMock();
        if (scene != "start")
        {
            LoadMock(MockSystem.Drives[0].Root);
        }
        // After the load: before a scan is in, only the map can be picked. The remembered view must not leak into a pose.
        ShowView(insights: scene is "insights" or "duplicates" or "wiki-empty-folders" or "wiki-duplicates");
        await Settle();

        Window? dialog = null;
        switch (scene)
        {
            case "drawer":
                _settings.FilterLayout = "Drawer";
                FilterBox.Text = "over 1GB";
                ShowFilterFace();
                break;
            case "insights":
                break;
            case "statistics":
                ShowView(MainView.Statistics);
                break;
            case "tree":
                ShowView(MainView.Tree);
                await Settle();
                // Two folders open under the root, so the table shows how the levels nest.
                FolderTreeView.OpenFirstFolders(2);
                break;
            case "changes":
                ShowView(MainView.Changes);
                await Settle();
                // The biggest mover open, so the table shows a folder's inside too.
                ChangesView.OpenFirstFolders(1);
                break;
            case "light":
                _settings.Theme = "Light";
                _settings.SetPalette(dark: false, Palette.DefaultLightName);
                _settings.ColorMode = "ByFileType";
                App.ApplyTheme();
                ApplySettings();
                ColorCombo.SelectedIndex = 2;
                break;
            case "inspect":
                if (_root?.Children.FirstOrDefault(child => child.Name == "Windows") is { } windowsFolder)
                {
                    Treemap.SelectedNode = windowsFolder;
                    ShowInspect();
                    dialog = LastOwned();
                }
                break;
            case "menu":
                if (_root is not null)
                {
                    await PoseContextMenuAsync(_root);
                }
                break;
            case "settings":
                var settings = new SettingsWindow(this);
                settings.ShowSection("Treemap", Strings.Get("Settings_Style"));   // the top of the page: the preview, Style and Colors, nothing cut off
                _ = settings.ShowModal(this);
                dialog = settings;
                break;
            case "about":
                dialog = new AboutWindow();
                _ = dialog.ShowModal(this);
                break;
            case "update":
                _ = UpdateWindow.ShowPreview(this);
                await Settle();
                dialog = LastOwned();
                break;
            // ---- the docs site's scenes
            case "wiki-colorby-top":
                ColorCombo.SelectedIndex = 0;
                break;
            case "wiki-colorby-type":
                ColorCombo.SelectedIndex = 2;
                break;
            // One picture per shading look, each at the settings it ships with; Sheen is the look a first run has.
            case "wiki-shading-sheen":
            case "wiki-shading-edges":
            case "wiki-shading-pillow":
            case "wiki-shading-layers":
            case "wiki-shading-sidelight":
            case "wiki-shading-off":
                _settings.ShadingLook = scene switch
                {
                    "wiki-shading-edges" => "Edges",
                    "wiki-shading-pillow" => "Pillow",
                    "wiki-shading-layers" => "Layers",
                    "wiki-shading-sidelight" => "SideLight",
                    "wiki-shading-off" => "Off",
                    _ => "Sheen"
                };
                ApplySettings();
                break;
            case "wiki-free-space":
                _settings.ShowFreeSpace = true;
                ApplySettings();
                break;
            case "wiki-physical":   // the non-default layout, Uniform being the default
                _settings.MapLayout = "BySize";
                ApplySettings();
                break;
            case "wiki-classic":
                _settings.MapStyle = "Classic";
                ApplySettings();
                break;
            case "wiki-zoomed":
                // Three levels down, so the path row has crumbs to show and the boxes are big.
                if (_root?.FindDescendant(System.IO.Path.Combine(_root.FullPath, "Games Library", "common", "Game Three", "Data")) is { } dataFolder)
                {
                    Treemap.FocusOn(dataFolder, animate: false);
                }
                break;
            case "wiki-rail":
                _settings.FilterLayout = "Rail";
                ApplyFilterLayout();
                FilterBox.Text = "videos over 500MB";
                break;
            case "wiki-filtered":
                FilterBox.Text = "older than 2 years is:file";
                FilterDrawer.IsVisible = false;
                break;
            case "wiki-palette-picker":
                PaletteButton.Flyout?.ShowAt(PaletteButton);
                break;
            case "wiki-shortcuts":
                dialog = new ShortcutsWindow();
                _ = dialog.ShowDialog(this);
                break;
            case "wiki-achievements":
                // The mock store: four mild ones unlocked, the rest locked, nothing from the real file.
                dialog = new AchievementsWindow();
                _ = dialog.ShowDialog(this);
                break;
            case "wiki-achievement-toast":
                QueueToast(Achievement.Speedrun);
                break;
            case "wiki-empty-folders":
                dialog = new EmptyFoldersWindow(this, _root!);
                _ = dialog.ShowDialog(this);
                break;
            case "wiki-export":
                if (_root is not null)
                {
                    FsNode? programFiles = _root.Children.FirstOrDefault(child => child.IsDirectory && child.Name.StartsWith("Program Files", StringComparison.Ordinal)) ?? _root;
                    _ = OpenExportAsync(programFiles);
                    dialog = LastOwned();
                }
                break;
            case "duplicates":
            case "wiki-duplicates":
                // A canned result: the pretend files have no bytes to hash. Keep the first of each, as a user would.
                var duplicates = new DuplicatesWindow(this, _root!, MockSystem.Duplicates(_root!));
                duplicates.PoseKeepFirst();
                dialog = duplicates;
                _ = dialog.ShowDialog(this);
                break;
            case "wiki-changes-everything":
                // Unlike the README's scene: every row, unchanged ones included, sorted by size now, two folders open.
                ShowView(MainView.Changes);
                await Settle();
                ChangesView.ShowEverythingBySize();
                ChangesView.OpenFirstFolders(2);
                break;
            case "wiki-inspect-selection":
                if (_root?.FindDescendant(System.IO.Path.Combine(_root.FullPath, "Users", "User", "Videos", "Recordings")) is { } recordings)
                {
                    Treemap.FocusOn(recordings, animate: false);
                    await Settle();
                    Treemap.SelectMany(recordings.Children.Where(child => child.IsReal && !child.IsDirectory).Take(4));
                    ShowInspect();
                    dialog = LastOwned();
                }
                break;
            case "wiki-inspect-file":
                // One file, which has a layout of its own: the largest recording.
                if (_root?.FindDescendant(System.IO.Path.Combine(_root.FullPath, "Users", "User", "Videos", "Recordings")) is { } recordingsFolder
                    && recordingsFolder.Children.Where(child => child.IsReal && !child.IsDirectory).MaxBy(child => child.Size) is { } largestRecording)
                {
                    Treemap.FocusOn(recordingsFolder, animate: false);
                    await Settle();
                    Treemap.SelectedNode = largestRecording;
                    ShowInspect();
                    dialog = LastOwned();
                }
                break;
            case "wiki-color-vision":
                // The default palette adjusted for the most common deficiency, colored by type so the kinds' colors show too.
                _settings.ColorVision = "Deutan";
                _settings.ColorMode = "ByFileType";
                Palette.Reload();
                ApplySettings();
                ColorCombo.SelectedIndex = 2;
                break;
            case "tabs":
                // Three scans open at once, each drive with a map of its own; the middle one is on screen, so the strip shows a tab on
                // either side of the open one.
                await PoseTabsAsync(MockSystem.Drives[2].Root, MockSystem.Drives[3].Root);
                if (_tabs.Count > 1)
                {
                    SwitchToTab(_tabs[1]);
                }
                break;
            case "wiki-tabs-folder":
                // A drive and a folder scan side by side: the folder's tab has a folder icon and no label, and is the one on screen.
                await PoseTabsAsync(MockSystem.Drives[2].Root, MockSystem.ProjectsFolder);
                break;
            case "basket":
                if (_root is { } basketRoot)
                {
                    // What a clean-up collects: two disk images, a recording and the old Windows folder. The page file is offered too
                    // and refused, so the popup shows the line about what the system keeps.
                    var wanted = new List<FsNode?>
                    {
                        PoseNode(basketRoot, "os_installer.iso", "Users", "User", "Downloads"),
                        PoseNode(basketRoot, "linux_image.iso", "Users", "User", "Downloads"),
                        PoseNode(basketRoot, "recording_02.mp4", "Users", "User", "Videos", "Recordings"),
                        PoseNode(basketRoot, "Windows.old"),
                        PoseNode(basketRoot, "pagefile.sys")
                    };
                    AddToBasket(wanted.OfType<FsNode>().ToList());
                    await Settle();
                    _basketFlyout?.ShowAt(BasketButton);
                }
                break;
            case "wiki-hover":
                // The hover card over the largest file of a game's folder, which has every line a card can have.
                if (_root is { } hoverRoot && PoseNode(hoverRoot, "streaming.pak", "Games Library", "common", "Game Three", "Data") is { } hovered)
                {
                    await Settle();
                    PoseTooltip(hovered);
                }
                break;
            case "wiki-supporter":
                dialog = new SupporterWindow();
                _ = dialog.ShowModal(this);
                break;
            case "wiki-palettes":
                await RenderPaletteSheetAsync();
                return null;
            case "wiki-palette-editor":
                var harborDraft = new PaletteDraft
                {
                    Name = "Harbor",
                    Theme = PaletteTheme.Dark,
                    Folders = PaletteDraft.Generate(Color.FromRgb(0x4F, 0x7C, 0xAC), PaletteSpread.Rainbow)
                };
                dialog = new PaletteEditorWindow(this, harborDraft);
                _ = dialog.ShowDialog(this);
                break;
            case "wiki-settings-general":
                dialog = OpenSettings("General", Strings.Get("Settings_Language"));
                break;
            case "wiki-settings-behavior":
                dialog = OpenSettings("Behavior", Strings.Get("Settings_Startup"));
                break;
            case "wiki-settings-appearance":
                dialog = OpenSettings("Appearance", Strings.Get("Settings_Appearance"));
                break;
            case "wiki-settings-accessibility":
                dialog = OpenSettings("Accessibility", Strings.Get("SettingsTab_Accessibility"));
                break;
            case "wiki-settings-text":
                dialog = OpenSettings("Treemap", Strings.Get("Settings_Text"));
                break;
            case "wiki-settings-map":
                dialog = OpenSettings("Map", Strings.Get("Settings_Map"));
                break;
            case "wiki-settings-scanning":
                dialog = OpenSettings("Scanning", Strings.Get("Settings_Scanning"));
                break;
            case "start":
            case "none":
            default:
                break;
        }
        return dialog;
    }

    /// <summary>Opens more pretend places beside the one on screen, each in a tab of its own, the way a click on a saved scan does.</summary>
    /// <param name="roots">Drive roots from <see cref="MockSystem.Drives"/>, or <see cref="MockSystem.ProjectsFolder"/>, in tab order; the last one is left on screen.</param>
    private async Task PoseTabsAsync(params string[] roots)
    {
        foreach (string root in roots)
        {
            if (!NewTab())
            {
                return;
            }
            LoadMock(root);
            await Settle();
        }
    }

    /// <summary>Finds an item of the pretend drive by its name and the folders above it.</summary>
    /// <param name="root">The scan's root.</param>
    /// <param name="name">The file's or folder's name.</param>
    /// <param name="folders">The folders from the root down to the one holding it; none for an item at the top.</param>
    /// <returns>The node, or null when the pretend drive has no such item.</returns>
    private static FsNode? PoseNode(FsNode root, string name, params string[] folders)
    {
        FsNode? folder = folders.Length == 0 ? root : root.FindDescendant(System.IO.Path.Combine(folders.Prepend(root.FullPath).ToArray()));
        return folder?.Children.FirstOrDefault(child => child.IsReal && string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Undoes what a scene did, so the next one starts clean: dialogs, flyouts, the basket, extra tabs, the filter, the view, the theme.</summary>
    /// <param name="dialog">The window <see cref="PoseSceneAsync"/> returned, closed first; null when the scene opened none. Every other owned window is closed too.</param>
    private async Task UnposeSceneAsync(Window? dialog)
    {
        dialog?.Close();
        foreach (Window owned in OwnedWindows.ToList())
        {
            owned.Close();
        }
        PaletteButton.Flyout?.Hide();
        _basketFlyout?.Hide();
        _basket.Clear();
        HideTooltip();
        // A scene that opened more tabs leaves the first one for the next scene; nothing closes while something runs.
        for (int extra = _tabs.Count - 1; extra > 0 && !TabsBusy; extra--)
        {
            CloseTab(_tabs[extra]);
        }
        Treemap.ContextMenu?.Close();
        _toastQueue.Clear();
        DismissToast();
        FilterBox.Text = string.Empty;
        FilterDrawer.IsVisible = false;
        _settings.FilterLayout = "Drawer";
        ApplyFilterLayout();
        if (_settings.Theme != "Dark")
        {
            _settings.Theme = "Dark";
            _settings.SetPalette(dark: true, Palette.DefaultDarkName);
            App.ApplyTheme();
        }
        _settings.ColorMode = "ByDepth";
        // The screenshots show the map as a first run has it: every look at the settings it ships with, Sheen chosen. The grid and
        // highlight settings, which ResetShading would also put back, are left as the scene's machine has them.
        var shadingDefaults = new AppSettings();
        _settings.ShadingLook = shadingDefaults.ShadingLook;
        _settings.EdgeStrength = shadingDefaults.EdgeStrength;
        _settings.EdgeFolders = shadingDefaults.EdgeFolders;
        _settings.PillowDepth = shadingDefaults.PillowDepth;
        _settings.PillowSoftness = shadingDefaults.PillowSoftness;
        _settings.SheenStrength = shadingDefaults.SheenStrength;
        _settings.SheenSpread = shadingDefaults.SheenSpread;
        _settings.LayerLift = shadingDefaults.LayerLift;
        _settings.LayerSinkFolders = shadingDefaults.LayerSinkFolders;
        _settings.SideStrength = shadingDefaults.SideStrength;
        _settings.ShadingScale = shadingDefaults.ShadingScale;
        _settings.Brightness = shadingDefaults.Brightness;
        _settings.LightX = shadingDefaults.LightX;
        _settings.LightY = shadingDefaults.LightY;
        _listKind = TopListKind.Files;
        MarkListKind();
        ApplySettings();
        ShowView(MainView.Map);
        Treemap.ClearSelection();
        await Settle(150);
    }

    /// <summary>Opens the right-click menu on the largest file that has room for the menu and its More submenu inside the window, then
    /// opens More so the picture shows both.</summary>
    /// <param name="root">The scan root whose descendant files are candidates; nothing happens when no file's box is at least 120 by 60 px with room for the menu below and the submenu to the right.</param>
    private async Task PoseContextMenuAsync(FsNode root)
    {
        Size mapSize = Treemap.Bounds.Size;
        FsNode? target = root.DescendantFiles()
            .OrderByDescending(file => file.Size)
            .FirstOrDefault(file => Treemap.BoundsOf(file) is { Width: > 120, Height: > 60 } box
                && box.Center.X + 700 < mapSize.Width
                && box.Center.Y + 600 < mapSize.Height);
        if (target is null || Treemap.BoundsOf(target) is not { } targetBox)
        {
            return;
        }

        var clickPoint = new Point(targetBox.X + targetBox.Width * 0.45, targetBox.Y + targetBox.Height * 0.4);
        if (OperatingSystem.IsWindows())
        {
            // A real click, so the screen capture includes the menu.
            PixelPoint screenPoint = Treemap.PointToScreen(clickPoint);
            await Settle(100);
            ScreenCapture.RightClick(screenPoint.X, screenPoint.Y);
        }
        else if (Treemap.ContextMenu is { } menu)
        {
            Treemap.SelectedNode = target;
            menu.PlacementTarget = Treemap;
            menu.Placement = PlacementMode.AnchorAndGravity;
            menu.PlacementAnchor = Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.TopLeft;
            menu.PlacementGravity = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.BottomRight;
            menu.PlacementRect = new Rect(clickPoint, new Size(1, 1));
            menu.Open(Treemap);
        }

        // More opens once the menu is up, so the long tail is in the picture too.
        await Settle(350);
        if (Treemap.ContextMenu is { IsOpen: true })
        {
            _menuMore.IsSubMenuOpen = true;
        }
    }

    /// <summary>The most recently opened owned window.</summary>
    /// <returns>The last entry of <see cref="Window.OwnedWindows"/>, or null when no dialog is open.</returns>
    private Window? LastOwned() => OwnedWindows.Count > 0 ? OwnedWindows[^1] : null;

    /// <summary>Opens Settings modally on a tab, scrolled to a section.</summary>
    /// <param name="tab">The tab's internal name as <see cref="SettingsWindow.ShowSection"/> takes it ("General", "Treemap", ...), not its localized title.</param>
    /// <param name="section">The localized section heading to scroll to, as shown on the page.</param>
    /// <returns>The open window, so the scene can hand it to the capture.</returns>
    private SettingsWindow OpenSettings(string tab, string section)
    {
        var settings = new SettingsWindow(this);
        settings.ShowSection(tab, section);
        _ = settings.ShowModal(this);
        return settings;
    }

    /// <summary>The wiki's palette sheet: every built-in palette as its strip, name and line, in two columns, written straight to the PNG.</summary>
    private async Task RenderPaletteSheetAsync()
    {
        if (App.Args.Shot is not { } shotFile)
        {
            return;
        }
        var sheet = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 40, Margin = new Thickness(28, 22) };
        sheet.Bind(Panel.BackgroundProperty, this.GetResourceObservable("Window"));

        void Column(int column, bool dark)
        {
            var stack = new StackPanel { Spacing = 10 };
            stack.Children.Add(new TextBlock
            {
                Text = Strings.Get(dark ? "Palette_GroupDark" : "Palette_GroupLight"),
                FontSize = FontSizes.Subheading,
                FontWeight = Avalonia.Media.FontWeight.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            IEnumerable<ColorScheme> builtIn = Palette.Schemes
                .Where(candidate => !candidate.IsCustom && candidate.Suits(dark) && (candidate.Theme != PaletteTheme.Any || dark));
            foreach (ColorScheme scheme in builtIn)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("168,*"), ColumnSpacing = 14 };
                row.Children.Add(PaletteStrip(scheme, 168, 18));
                var text = new TextBlock { TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
                text.Inlines!.Add(new Avalonia.Controls.Documents.Run(scheme.Name) { FontWeight = Avalonia.Media.FontWeight.SemiBold });
                var about = new Avalonia.Controls.Documents.Run("  " + scheme.About);
                about.Bind(Avalonia.Controls.Documents.TextElement.ForegroundProperty, this.GetResourceObservable("TextDim"));
                text.Inlines.Add(about);
                Grid.SetColumn(text, 1);
                row.Children.Add(text);
                stack.Children.Add(row);
            }
            Grid.SetColumn(stack, column);
            sheet.Children.Add(stack);
        }
        Column(0, dark: true);
        Column(1, dark: false);

        // Laid out inside the window so the theme brushes resolve, then rendered on its own.
        MapHost.Children.Add(sheet);
        await Settle();
        double scale = 2;
        var size = new Size(1100, Math.Ceiling(sheet.DesiredSize.Height));
        sheet.Measure(size);
        sheet.Arrange(new Rect(size));
        var pixels = new PixelSize((int)(size.Width * scale), (int)(size.Height * scale));
        using (var target = new RenderTargetBitmap(pixels, new Vector(96 * scale, 96 * scale)))
        {
            target.Render(sheet);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(shotFile)) ?? ".");
            SavePng(target, shotFile);
        }
        MapHost.Children.Remove(sheet);
        Console.WriteLine($"  {shotFile}");
        (Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    /// <summary>Waits for layout and animations to finish.</summary>
    /// <param name="milliseconds">How long to wait before draining the dispatcher at background priority; 400 covers the zoom animation.</param>
    private static async Task Settle(int milliseconds = 400)
    {
        // The audit measures layout, not pictures, so it does not wait for animations.
        await Task.Delay(_auditing ? AuditPlan.SettleMilliseconds(milliseconds, App.Args.AuditThorough) : milliseconds);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    // ------------------------------------------------------------------ capture

    /// <summary>Writes the window to a PNG.</summary>
    /// <remarks>On Windows the screen is captured, including dialogs and menus; elsewhere only the visual tree is rendered.</remarks>
    /// <param name="shotFile">The PNG to write, relative to the working directory or absolute; missing folders are created.</param>
    /// <param name="dialog">A dialog open over the window, so the captured area grows to include it; null for the window alone. Ignored off Windows.</param>
    private async Task CaptureAsync(string shotFile, Window? dialog)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(shotFile)) ?? ".");
        if (OperatingSystem.IsWindows() && TryGetPlatformHandle()?.Handle is { } hwnd && hwnd != IntPtr.Zero)
        {
            ScreenCapture.RECT area = ScreenCapture.FrameOf(hwnd);
            if (dialog?.TryGetPlatformHandle()?.Handle is { } dialogHwnd && dialogHwnd != IntPtr.Zero)
            {
                area = ScreenCapture.Union(area, ScreenCapture.FrameOf(dialogHwnd));
            }
            using WriteableBitmap bitmap = ScreenCapture.Grab(area);
            SavePng(bitmap, shotFile);
            return;
        }

        double scale = RenderScaling;
        var pixels = new PixelSize((int)Math.Round(Bounds.Width * scale), (int)Math.Round(Bounds.Height * scale));
        using var target = new RenderTargetBitmap(pixels, new Vector(96 * scale, 96 * scale));
        await Dispatcher.UIThread.InvokeAsync(() => target.Render(this));
        SavePng(target, shotFile);
    }

    /// <summary>Writes a bitmap as PNG, the only format Avalonia's plain Save produces.</summary>
    /// <param name="bitmap">The rendered or captured image.</param>
    /// <param name="pngFile">The file to write; its folder must already exist.</param>
    private static void SavePng(Bitmap bitmap, string pngFile)
    {
#pragma warning disable CS0618 // plain Save writes a PNG
        bitmap.Save(pngFile);
#pragma warning restore CS0618
    }

    /// <summary>GDI screen capture of a window frame.</summary>
    [SupportedOSPlatform("windows")]
    private static class ScreenCapture
    {
        /// <summary>A Win32 rectangle: left, top, right and bottom edges in screen pixels, right and bottom exclusive.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int Size, Width, Height; public short Planes, BitCount; public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
        }

        private const int DwmaExtendedFrameBounds = 9;
        private const uint SrcCopy = 0x00CC0020, CaptureBlt = 0x40000000;

        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT rect, int size);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER info, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dest, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern uint SendInput(uint count, INPUT[] inputs, int size);

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int Dx, Dy; public uint MouseData, Flags, Time; public IntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint Type; public MOUSEINPUT Mouse;
        }

        private const uint InputMouse = 0, RightDown = 0x0008, RightUp = 0x0010;

        /// <summary>Moves the cursor to a screen point and right-clicks.</summary>
        /// <param name="x">Horizontal screen position in physical pixels, from the left edge of the primary monitor.</param>
        /// <param name="y">Vertical screen position in physical pixels, from the top edge of the primary monitor.</param>
        public static void RightClick(int x, int y)
        {
            SetCursorPos(x, y);
            INPUT[] inputs = new[]
            {
                new INPUT { Type = InputMouse, Mouse = new MOUSEINPUT { Flags = RightDown } },
                new INPUT { Type = InputMouse, Mouse = new MOUSEINPUT { Flags = RightUp } }
            };
            _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        }

        /// <summary>The window's visible frame in screen pixels, without the invisible resize border.</summary>
        /// <param name="hwnd">The native window handle, as <c>TryGetPlatformHandle()</c> gives it.</param>
        /// <returns>The DWM extended frame bounds, or the plain window rectangle (border included) when DWM declines.</returns>
        public static RECT FrameOf(IntPtr hwnd)
        {
            if (DwmGetWindowAttribute(hwnd, DwmaExtendedFrameBounds, out RECT rect, Marshal.SizeOf<RECT>()) != 0)
            {
                GetWindowRect(hwnd, out rect);
            }
            return rect;
        }

        /// <summary>The smallest rectangle holding both.</summary>
        /// <param name="first">One screen rectangle.</param>
        /// <param name="second">The other; order does not matter.</param>
        /// <returns>The bounding rectangle of the two.</returns>
        public static RECT Union(RECT first, RECT second) => new()
        {
            Left = Math.Min(first.Left, second.Left),
            Top = Math.Min(first.Top, second.Top),
            Right = Math.Max(first.Right, second.Right),
            Bottom = Math.Max(first.Bottom, second.Bottom)
        };

        /// <summary>Copies a screen area into a bitmap through GDI, layered windows included.</summary>
        /// <param name="area">Screen rectangle in physical pixels; a zero or negative size is captured as one pixel.</param>
        /// <returns>An opaque BGRA bitmap at 96 dpi that the caller disposes.</returns>
        /// <exception cref="InvalidOperationException">The screen copy failed.</exception>
        public static WriteableBitmap Grab(RECT area)
        {
            int width = Math.Max(1, area.Right - area.Left);
            int height = Math.Max(1, area.Bottom - area.Top);
            nint screen = GetDC(IntPtr.Zero);
            nint memory = CreateCompatibleDC(screen);
            // A negative height makes the DIB top-down, the same row order as the bitmap's framebuffer.
            var header = new BITMAPINFOHEADER { Size = Marshal.SizeOf<BITMAPINFOHEADER>(), Width = width, Height = -height, Planes = 1, BitCount = 32 };
            nint section = CreateDIBSection(memory, ref header, 0, out nint bits, IntPtr.Zero, 0);
            nint previous = SelectObject(memory, section);
            try
            {
                if (!BitBlt(memory, 0, 0, width, height, screen, area.Left, area.Top, SrcCopy | CaptureBlt))
                {
                    throw new InvalidOperationException("BitBlt failed.");
                }

                var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
                using (ILockedFramebuffer buffer = bitmap.Lock())
                {
                    int rowBytes = width * 4;
                    byte[] row = new byte[rowBytes];
                    for (int y = 0; y < height; y++)
                    {
                        Marshal.Copy(bits + y * rowBytes, row, 0, rowBytes);
                        Marshal.Copy(row, 0, buffer.Address + y * buffer.RowBytes, rowBytes);
                    }
                }
                return bitmap;
            }
            finally
            {
                SelectObject(memory, previous);
                DeleteObject(section);
                DeleteDC(memory);
                _ = ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }
}
