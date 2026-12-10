using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceSharp.Util;

/// <summary>User preferences, saved to %AppData%\SpaceSharp\settings.json.</summary>
internal sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceSharp", "settings.json");

    private static AppSettings? _current;

    // What Save last wrote, so a call that changes nothing costs no write.
    private string? _savedJson;

    /// <summary>The one shared instance, loaded on first use.</summary>
    public static AppSettings Current => _current ??= Load();

    /// <summary>The last palette chosen on either theme; kept for settings files from before per-theme palettes and updated by <see cref="SetPalette"/>.</summary>
    public string? Palette
    {
        get; set;
    }                            // legacy; last palette chosen
    /// <summary>The palette name for the dark theme; null means the theme's default palette.</summary>
    public string? PaletteDark
    {
        get; set;
    }
    /// <summary>The palette name for the light theme; null means the theme's default palette.</summary>
    public string? PaletteLight
    {
        get; set;
    }

    /// <summary>The palette chosen for the theme, or null for the theme default.</summary>
    /// <param name="dark">True for the dark theme's choice, false for the light theme's.</param>
    /// <returns><see cref="PaletteDark"/> or <see cref="PaletteLight"/>; null when none was chosen yet.</returns>
    public string? PaletteFor(bool dark) => dark ? PaletteDark : PaletteLight;

    /// <summary>Stores the palette for the given theme.</summary>
    /// <param name="dark">Which theme's choice to set.</param>
    /// <param name="name">The palette name as listed by the palette picker; also becomes the legacy <see cref="Palette"/> value.</param>
    public void SetPalette(bool dark, string name)
    {
        if (dark)
        {
            PaletteDark = name;
        }
        else
        {
            PaletteLight = name;
        }

        Palette = name;
    }
    /// <summary>How boxes are colored: "ByDepth", "ByFileType" or "ByBranch" (top folder); any other value reads as ByBranch.</summary>
    public string? ColorMode { get; set; } = "ByDepth";
    /// <summary>How much the window dims behind a dialog, in percent from 0 (no dim) to 90.</summary>
    public int DialogDim { get; set; } = 45;
    /// <summary>The <see cref="UiLook"/> name used on the dark theme; an unknown name falls back to the first dark look.</summary>
    public string LookDark { get; set; } = "Graphite";
    /// <summary>The <see cref="UiLook"/> name used on the light theme; an unknown name falls back to the first light look.</summary>
    public string LookLight { get; set; } = "Paper";
    /// <summary>"Light", "Dark" or null/"System" to follow Windows.</summary>
    public string? Theme
    {
        get; set;
    }
    /// <summary>True sizes boxes by allocated (on-disk) size instead of file size.</summary>
    public bool SizeOnDisk
    {
        get; set;
    }
    /// <summary>True draws a free-space box when the scan root is a drive.</summary>
    public bool ShowFreeSpace
    {
        get; set;
    }
    /// <summary>The map text size: "Smallest", "Smaller", "Normal", "Large" or "Larger"; null means Normal.</summary>
    public string? LabelSize
    {
        get; set;
    }      // Smallest, Smaller, Normal, Large, Larger
    /// <summary>True draws a thin outline behind map labels for contrast on busy colors.</summary>
    public bool LabelHalo
    {
        get; set;
    }
    /// <summary>True draws a folder that holds only one subfolder as one box with the chain in its title.</summary>
    public bool MergeChains { get; set; } = true;
    /// <summary>True animates zooming into and out of folders; false jumps.</summary>
    public bool AnimateZoom { get; set; } = true;
    /// <summary>True draws the map while a folder walk runs; file-table scans never draw live.</summary>
    public bool LiveMap { get; set; } = true;
    /// <summary>True shows moving boxes in the map's place while a file-table scan has nothing to draw; false shows a still, dotted background.</summary>
    public bool ScanAnimation { get; set; } = true;
    /// <summary>The app version whose Visual Studio Code extension was last installed from Settings; empty when it never was. A
    /// record of what was done, not a preference, so a reset leaves it.</summary>
    public string VsCodeExtensionVersion { get; set; } = string.Empty;
    /// <summary>Where the scanning card sits over the map: "BottomRight", "BottomLeft", "TopRight", "TopLeft" or "Center".</summary>
    public string ScanCardPlace { get; set; } = "BottomRight";
    /// <summary>The minimap shown while the map is zoomed in: a card in a corner ("BottomLeft", "BottomRight", "TopLeft", "TopRight"),
    /// thin markers on the map's edges ("Edges"), or nothing ("Off").</summary>
    public string MinimapPlace { get; set; } = "BottomLeft";
    /// <summary>The most levels of folders the minimap can draw.</summary>
    public const int MaxMinimapLevels = 3;
    /// <summary>How many levels of folders the minimap draws, 1 to <see cref="MaxMinimapLevels"/>; more is finer but harder to read.</summary>
    public int MinimapLevels { get; set; } = 1;
    /// <summary>True writes folder names on the minimap's blocks where they fit; false draws the blocks alone.</summary>
    public bool MinimapNames { get; set; } = true;
    /// <summary>True allows a palette made for the other theme without switching the theme.</summary>
    public bool PaletteAnyTheme
    {
        get; set;
    }        // a palette made for the other theme is used as is instead of switching the theme
    /// <summary>True scans Hidden and System files and folders.</summary>
    public bool IncludeHidden { get; set; } = true;
    /// <summary>True counts hard-linked data once per scan at the cost of opening every file; on by default so a folder walk agrees with the file-table scan.</summary>
    public bool DetectHardLinks { get; set; } = true;
    /// <summary>True reads the NTFS file table instead of walking folders when the root is an NTFS drive and the app runs as administrator.</summary>
    public bool FastNtfsScan { get; set; } = true;
    /// <summary>The Leave out patterns, one wildcard per line or separated by semicolons, parsed by <see cref="NamePatterns.Parse"/>.</summary>
    public string ExcludePatterns { get; set; } = string.Empty;
    /// <summary>The supporter key as pasted, or null. Read with SupporterKey.Read in Services; Reset to defaults leaves it alone.</summary>
    public string? SupporterKey { get; set; }
    /// <summary>How long automatic saved scans are kept, in days; 0 keeps them forever.</summary>
    public int KeepScansDays { get; set; } = 90;
    /// <summary>The UI culture name, such as "nb"; null follows the Windows display language.</summary>
    public string? Language
    {
        get; set;
    }
    /// <summary>True keeps the "Scan with SpaceSharp" entry registered in the Explorer context menu.</summary>
    public bool ExplorerMenu
    {
        get; set;
    }
    /// <summary>The <see cref="Util.KeyboardLayout"/> name for the Shortcuts window; null detects it from the Windows keyboard layout.</summary>
    public string? KeyboardLayout
    {
        get; set;
    }                     // null = detect
    // Treemap options
    /// <summary>How small a box may get before its siblings are grouped: "Sparse", "Normal", "Dense" or "Maximum".</summary>
    public string Density { get; set; } = "Dense";
    /// <summary>Only read from settings saved before 3.0, where it held the density to return to from "Everything" (no grouping);
    /// <see cref="LeaveRetiredDensity"/> uses it once and clears it.</summary>
    public string? DensityBeforeEverything
    {
        get; set;
    }
    /// <summary>The layout's orientation preference from -1 (favor horizontal strips) through 0 (plain squarify) to 1 (favor vertical strips).</summary>
    public double Bias
    {
        get; set;
    }                                // -1 horizontal, 1 vertical
    /// <summary>The gap between a folder's edge and its children, in pixels from 0 to 6.</summary>
    public int Padding { get; set; } = 2;
    // Shading
    /// <summary>How files are shaded: "Off" (flat), "Edges", "Pillow", "Sheen", "Layers" or "SideLight". Each look keeps its own
    /// settings below, so switching between them loses nothing.</summary>
    public string ShadingLook { get; set; } = "Sheen";
    /// <summary>Edges: the strength of the rim in percent, 0 to 100.</summary>
    public int EdgeStrength { get; set; } = 55;
    /// <summary>Edges: true draws the rim on folder frames too, at half strength.</summary>
    public bool EdgeFolders { get; set; } = true;
    /// <summary>Pillow: how dark the edges get, in percent from 0 to 100.</summary>
    public int PillowDepth { get; set; } = 60;
    /// <summary>Pillow: how far the shadow reaches in from the edge, in percent from 0 to 100.</summary>
    public int PillowSoftness { get; set; } = 45;
    /// <summary>Sheen: the strength of the light in percent, 0 to 100.</summary>
    public int SheenStrength { get; set; } = 45;
    /// <summary>Sheen: how far down a file the light reaches, in percent from 0 to 100.</summary>
    public int SheenSpread { get; set; } = 80;
    /// <summary>Layers: how far files stand off their folder, in percent from 0 to 100.</summary>
    public int LayerLift { get; set; } = 50;
    /// <summary>Layers: true draws each folder as a shallow tray.</summary>
    public bool LayerSinkFolders { get; set; } = true;
    /// <summary>Side light: the strength of the slope in percent, 0 to 100.</summary>
    public int SideStrength { get; set; } = 55;
    /// <summary>The tone of shaded files in percent, 0 to 100, where 50 leaves the palette color unchanged; folder colors are never affected.</summary>
    public int Brightness { get; set; } = 50;
    /// <summary>How much shading survives each nesting level, in percent from 0 to 100.</summary>
    public int ShadingScale { get; set; } = 70;
    /// <summary>The cushion switch of versions before 2.9, read once so that a map that was shaded stays shaded; never written.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CushionEnabled
    {
        get; set;
    }
    /// <summary>The horizontal position of the light for Edges and Side light, -1 (left) to 1 (right).</summary>
    public double LightX { get; set; } = -0.5;
    /// <summary>The vertical position of the light for Edges and Side light, -1 (top) to 1 (bottom).</summary>
    public double LightY { get; set; } = -0.5;
    /// <summary>True draws a line of <see cref="GridColor"/> between neighboring boxes.</summary>
    public bool ShowGrid { get; set; } = false;
    /// <summary>The grid line thickness in pixels, 1 to 3.</summary>
    public int BorderThickness { get; set; } = 1;
    /// <summary>The grid line color as "#RRGGBB".</summary>
    public string GridColor { get; set; } = "#101014";
    /// <summary>The frame color of the hovered and selected boxes as "#RRGGBB".</summary>
    public string HighlightColor { get; set; } = "#F5B82E";
    // Text and title bars
    /// <summary>The space above and below a folder's title text, in pixels from 0 to 8.</summary>
    public int TitlePadding { get; set; } = 1;
    /// <summary>How much a folder's title bar is tinted toward the folder's color, in percent from 0 (none) to 40.</summary>
    public int TitleBarTint { get; set; } = 0;
    /// <summary>The folder title color as "#RRGGBB"; empty picks black or white per box for contrast.</summary>
    public string FolderTextColor { get; set; } = "#000000";
    /// <summary>The file label color as "#RRGGBB"; empty picks black or white per box for contrast.</summary>
    public string FileTextColor { get; set; } = "#000000";
    /// <summary>The font family for map labels; an unavailable family falls back to the system default.</summary>
    public string MapFont { get; set; } = "Segoe UI Variable Text";
    /// <summary>"Classic" for square boxes and the grid, "Modern" for rounded boxes with file icons and labels that shrink with the box.</summary>
    public string MapStyle { get; set; } = "Modern";
    /// <summary>"BySize" (Physical) for the treemap, "Uniform" for folders by size but every file in a folder drawn the same.</summary>
    public string MapLayout { get; set; } = "Uniform";
    /// <summary>The Export window's last delimiter: "Comma", "Semicolon" or "Tab".</summary>
    public string ExportDelimiter { get; set; } = "Comma";
    /// <summary>The Export window's last columns, as the flags enum's names.</summary>
    public string ExportColumns { get; set; } = "Path, Name, Type, SizeBytes, Size, Modified";
    /// <summary>True keeps folders among the exported rows.</summary>
    public bool ExportFolders { get; set; } = true;
    /// <summary>True writes the column names as the first line.</summary>
    public bool ExportHeader { get; set; } = true;
    /// <summary>True groups the digits of the byte columns.</summary>
    public bool ExportSeparators { get; set; } = true;
    /// <summary>The most rows an export writes; 0 for all.</summary>
    public int ExportLimit { get; set; }
    /// <summary>The Drive report window's last sections, as the flags enum's names.</summary>
    public string ReportSections { get; set; } = "All";
    /// <summary>True puts the dark cover page first in a drive report.</summary>
    public bool ReportCover { get; set; } = true;
    /// <summary>The drive report's paper: "A4" or "Letter".</summary>
    public string ReportPaper { get; set; } = "A4";
    /// <summary>True opens a drive report in the PC's PDF viewer once it is saved.</summary>
    public bool ReportOpen { get; set; } = true;
    /// <summary>The main window's width while it is not maximized, in the app's own units; 0 until the app has closed once with a size of its own.</summary>
    public double WindowWidth { get; set; }
    /// <summary>The main window's height while it is not maximized; 0 like <see cref="WindowWidth"/>.</summary>
    public double WindowHeight { get; set; }
    /// <summary>The main window's left edge while it is not maximized, in screen pixels.</summary>
    public int WindowX { get; set; }
    /// <summary>The main window's top edge while it is not maximized, in screen pixels.</summary>
    public int WindowY { get; set; }
    /// <summary>True when the main window was maximized as the app closed.</summary>
    public bool WindowMaximized { get; set; }
    /// <summary>True draws each file's icon in the Modern map style and in Inspect; false leaves the icons out everywhere.</summary>
    public bool FileIcons { get; set; } = true;
    /// <summary>True writes sizes on the map as exact bytes ("534,312 bytes") instead of rounded units.</summary>
    public bool SizesAsBytes
    {
        get; set;
    }
    /// <summary>True centers a file's name and size in its box; false puts them in the top-left corner.</summary>
    public bool FileCenterNames { get; set; } = true;
    /// <summary>True writes the size under a file's name when the box has room.</summary>
    public bool FileShowSizes { get; set; } = true;
    /// <summary>True adds the last-changed date to Modern file labels when there is room.</summary>
    public bool FileShowDates { get; set; } = true;
    /// <summary>True centers folder titles; false left-aligns them.</summary>
    public bool FolderCenterNames
    {
        get; set;
    }
    /// <summary>True appends the size to a folder's title.</summary>
    public bool FolderShowSizes { get; set; } = true;
    /// <summary>True appends the file count to a folder's title.</summary>
    public bool FolderShowCounts { get; set; } = true;
    /// <summary>True asks before moving items to the recycle bin.</summary>
    public bool ConfirmDelete { get; set; } = true;
    /// <summary>True keeps the empty folder list to the folders that are plainly the user's own; the ones inside program, app and game folders are not even listed.</summary>
    public bool HideUnsafeEmptyFolders { get; set; } = true;
    /// <summary>True checks GitHub for a newer release at startup (installed builds only).</summary>
    public bool CheckForUpdates { get; set; } = true;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    /// <summary>True shows the side panel with the top lists next to the map.</summary>
    public bool ShowSidePanel { get; set; } = true;
    /// <summary>True opens scans in the Insights view instead of the map.</summary>
    public bool InsightsView
    {
        get; set;
    }
    /// <summary>True opens scans in the Tree view instead of the map; <see cref="InsightsView"/> is false while this is true.</summary>
    public bool TreeView
    {
        get; set;
    }
    /// <summary>True lists files beside the folders in the Tree view; false lists the folders only.</summary>
    public bool TreeListFiles { get; set; } = true;
    /// <summary>The Tree view's columns as the user left them: their order and widths, as <c>TreeColumns</c> writes them; empty for the default columns.</summary>
    public string TreeColumns { get; set; } = string.Empty;
    /// <summary>How large the interface is drawn, in percent of its normal size; 100 to 150.</summary>
    public int TextScale { get; set; } = 100;
    /// <summary>The font the interface is set in: "Default" for Inter, "Atkinson" for Atkinson Hyperlegible; anything else counts as "Default".</summary>
    public string ReadingFont { get; set; } = "Default";
    /// <summary>The icons the interface is drawn with: "SpaceSharp" for the app's own set, "Lucide" for the Lucide icons; anything else counts as "SpaceSharp".</summary>
    public string IconSet { get; set; } = FacetIcons.SetName;
    /// <summary>True leaves out movement that is only for show: the zoom between folders and the flash on a selection.</summary>
    public bool ReduceMotion
    {
        get; set;
    }
    /// <summary>True brightens the dim text and the hairlines of every look.</summary>
    public bool HighContrast
    {
        get; set;
    }
    /// <summary>The color vision deficiency every palette is adjusted for: "Off", "Protan", "Deutan" or "Tritan".</summary>
    public string ColorVision { get; set; } = "Off";
    /// <summary>The Insights row left open, by its key ("Cleanup", "Type", ...); empty when every row is closed.</summary>
    public string InsightsOpenRow { get; set; } = "Cleanup";
    /// <summary>True shows the hover tooltip over map boxes.</summary>
    public bool ShowTooltips { get; set; } = true;
    /// <summary>The Inspect window's last width in device-independent pixels; 0 or anything under its minimum uses the default.</summary>
    public double InspectWidth
    {
        get; set;
    }                        // 0 = default
    /// <summary>The Inspect window's last height in device-independent pixels; 0 uses the default.</summary>
    public double InspectHeight
    {
        get; set;
    }
    /// <summary>The side panel's width in device-independent pixels, as last dragged.</summary>
    public double SidePanelWidth { get; set; } = 360;
    /// <summary>The height of the drive list on the start screen in device-independent pixels, as last dragged.</summary>
    public double DriveListHeight { get; set; } = 320;

    /// <summary>Restores every preference to its default except the window and panel sizes.</summary>
    public void ResetToDefaults()
    {
        // Window and panel sizes are not reset.
        var defaults = new AppSettings();
        Palette = defaults.Palette;
        PaletteDark = defaults.PaletteDark;
        PaletteLight = defaults.PaletteLight;
        ColorMode = defaults.ColorMode;
        LookDark = defaults.LookDark;
        LookLight = defaults.LookLight;
        Theme = defaults.Theme;
        DialogDim = defaults.DialogDim;
        SizeOnDisk = defaults.SizeOnDisk;
        ShowFreeSpace = defaults.ShowFreeSpace;
        LabelSize = defaults.LabelSize;
        LabelHalo = defaults.LabelHalo;
        MergeChains = defaults.MergeChains;
        AnimateZoom = defaults.AnimateZoom;
        LiveMap = defaults.LiveMap;
        ScanAnimation = defaults.ScanAnimation;
        ScanCardPlace = defaults.ScanCardPlace;
        MinimapPlace = defaults.MinimapPlace;
        MinimapLevels = defaults.MinimapLevels;
        MinimapNames = defaults.MinimapNames;
        PaletteAnyTheme = defaults.PaletteAnyTheme;
        IncludeHidden = defaults.IncludeHidden;
        FastNtfsScan = defaults.FastNtfsScan;
        ExcludePatterns = defaults.ExcludePatterns;
        KeepScansDays = defaults.KeepScansDays;
        Language = defaults.Language;
        ExplorerMenu = defaults.ExplorerMenu;
        KeyboardLayout = defaults.KeyboardLayout;
        Density = defaults.Density;
        DensityBeforeEverything = defaults.DensityBeforeEverything;
        Bias = defaults.Bias;
        Padding = defaults.Padding;
        BorderThickness = defaults.BorderThickness;
        MapFont = defaults.MapFont;
        ResetShading();
        MapStyle = defaults.MapStyle;
        MapLayout = defaults.MapLayout;
        FileIcons = defaults.FileIcons;
        SizesAsBytes = defaults.SizesAsBytes;
        FileCenterNames = defaults.FileCenterNames;
        FileShowSizes = defaults.FileShowSizes;
        FileShowDates = defaults.FileShowDates;
        FolderCenterNames = defaults.FolderCenterNames;
        FolderShowSizes = defaults.FolderShowSizes;
        FolderShowCounts = defaults.FolderShowCounts;
        DetectHardLinks = defaults.DetectHardLinks;
        ConfirmDelete = defaults.ConfirmDelete;
        HideUnsafeEmptyFolders = defaults.HideUnsafeEmptyFolders;
        CheckForUpdates = defaults.CheckForUpdates;
        ShowSidePanel = defaults.ShowSidePanel;
        InsightsView = defaults.InsightsView;
        TreeView = defaults.TreeView;
        TreeListFiles = defaults.TreeListFiles;
        TreeColumns = defaults.TreeColumns;
        InsightsOpenRow = defaults.InsightsOpenRow;
        TextScale = defaults.TextScale;
        ReadingFont = defaults.ReadingFont;
        IconSet = defaults.IconSet;
        ReduceMotion = defaults.ReduceMotion;
        HighContrast = defaults.HighContrast;
        ColorVision = defaults.ColorVision;
        ShowTooltips = defaults.ShowTooltips;
    }

    /// <summary>Restores the default shading settings.</summary>
    public void ResetShading()
    {
        var defaults = new AppSettings();
        ShadingLook = defaults.ShadingLook;
        EdgeStrength = defaults.EdgeStrength;
        EdgeFolders = defaults.EdgeFolders;
        PillowDepth = defaults.PillowDepth;
        PillowSoftness = defaults.PillowSoftness;
        SheenStrength = defaults.SheenStrength;
        SheenSpread = defaults.SheenSpread;
        LayerLift = defaults.LayerLift;
        LayerSinkFolders = defaults.LayerSinkFolders;
        SideStrength = defaults.SideStrength;
        Brightness = defaults.Brightness;
        ShadingScale = defaults.ShadingScale;
        LightX = defaults.LightX;
        LightY = defaults.LightY;
        ShowGrid = defaults.ShowGrid;
        BorderThickness = defaults.BorderThickness;
        GridColor = defaults.GridColor;
        HighlightColor = defaults.HighlightColor;
        TitlePadding = defaults.TitlePadding;
        TitleBarTint = defaults.TitleBarTint;
        FolderTextColor = defaults.FolderTextColor;
        FileTextColor = defaults.FileTextColor;
    }

    /// <summary>Moves settings off the "Everything" density, which 3.0 removed: back to the density used before it, or to Maximum.</summary>
    public void LeaveRetiredDensity()
    {
        if (string.Equals(Density, "Everything", StringComparison.OrdinalIgnoreCase))
        {
            bool usable = DensityBeforeEverything is "Sparse" or "Normal" or "Dense" or "Maximum";
            Density = usable ? DensityBeforeEverything! : "Maximum";
        }
        DensityBeforeEverything = null;
    }

    /// <summary>Moves settings off the two Color-blind safe palettes, which 2.11 replaced with a color vision setting that adjusts every
    /// palette: the theme goes back to its default palette, and the setting is turned on for the most common deficiency unless one is
    /// already chosen.</summary>
    public void LeaveRetiredPalettes()
    {
        bool hadOne = false;
        if (IsRetiredPalette(PaletteDark))
        {
            PaletteDark = null;
            hadOne = true;
        }
        if (IsRetiredPalette(PaletteLight))
        {
            PaletteLight = null;
            hadOne = true;
        }
        if (IsRetiredPalette(Palette))
        {
            Palette = null;
        }
        if (hadOne && string.Equals(ColorVision, "Off", StringComparison.OrdinalIgnoreCase))
        {
            ColorVision = "Deutan";
        }
    }

    /// <summary>Whether a palette name is one of the two retired Color-blind safe palettes.</summary>
    /// <param name="name">A palette name from settings, or null.</param>
    /// <returns>True for "Color-blind safe" and "Color-blind safe (light)", ignoring case.</returns>
    private static bool IsRetiredPalette(string? name) =>
        name is not null && name.StartsWith("Color-blind safe", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads settings.json, migrating values from older versions.</summary>
    /// <returns>The saved settings, or the defaults when the file is missing, unreadable or corrupt.</returns>
    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                AppSettings loaded = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                if (loaded.ColorMode == "ByChange")
                {
                    loaded.ColorMode = "ByBranch";   // the change color mode became the Changes view in 2.5
                }
                if (!json.Contains("\"ShadingLook\"", StringComparison.Ordinal))
                {
                    // Settings from before 2.9, when cushion shading became five looks: the map keeps what it had, flat or shaded
                    // (Side light is the look nearest the cushion). Only a first run gets the new default look.
                    loaded.ShadingLook = loaded.CushionEnabled ? "SideLight" : "Off";
                }
                loaded.CushionEnabled = false;
                loaded.LeaveRetiredPalettes();
                loaded.LeaveRetiredDensity();

                return loaded;
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is JsonException)
        {
            // An unreadable or corrupt settings file is replaced by the defaults on the next save.
        }

        return new AppSettings();
    }

    /// <summary>True while screenshot scenes are posed; blocks saving.</summary>
    public static bool Frozen
    {
        get; set;
    }

    /// <summary>
    /// Writes the settings to settings.json when they differ from what was last written, creating the folder;
    /// failures are swallowed and <see cref="Frozen"/> skips the write.
    /// </summary>
    /// <remarks>
    /// The app calls this on a timer and at exit, so setting a property is all a change needs. Call it directly
    /// only where the file must be on disk before something else reads it, such as a restart.
    /// </remarks>
    public void Save()
    {
        if (Frozen)
        {
            return;
        }

        string json = JsonSerializer.Serialize(this, JsonOptions);
        if (json == _savedJson)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, json);
            _savedJson = json;
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // Settings that cannot be written are kept for this session only; failing here would not help the user.
        }
    }
}
