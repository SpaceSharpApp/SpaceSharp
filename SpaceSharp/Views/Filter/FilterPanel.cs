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

namespace SpaceSharp.Views;

/// <summary>
/// The filter's drawer. It is not a control of its own, because its parts sit in different places of the window:
/// the button in the scan row, the drawer over the map. It builds into the containers it is given.
/// </summary>
/// <remarks>The hidden box's text is the single source of truth; the drawer reads it as a <see cref="FilterSpec"/> and writes back with <see cref="FilterSpec.ToText"/>.</remarks>
internal sealed partial class FilterPanel
{
    private readonly IFilterHost _host;
    private readonly TextBox _box;
    private readonly Button _toggle;
    private readonly Border _drawer;
    private readonly StackPanel _drawerContent;
    private readonly DockPanel _drawerFooter;
    private readonly Button _drawerClear;

    /// <summary>Connects the panel to the window and the controls it fills; nothing is built until <see cref="ApplyLayout"/>.</summary>
    /// <param name="host">The window.</param>
    /// <param name="parts">The window's controls the panel works with.</param>
    public FilterPanel(IFilterHost host, FilterPanelParts parts)
    {
        _host = host;
        _box = parts.Box;
        _toggle = parts.Toggle;
        _drawer = parts.Drawer;
        _drawerContent = parts.DrawerContent;
        _drawerFooter = parts.DrawerFooter;
        _drawerClear = parts.DrawerClear;
    }

    /// <summary>The window the panel works for.</summary>
    private IFilterHost Host => _host;

    /// <summary>What the filter matched the last time it was applied; null when no filter is set.</summary>
    private FilterResult? Result => _host.FilterResult;

    /// <summary>The words under the age chart, one per edge of <see cref="FileSpreads.AgeEdges"/>.</summary>
    private static readonly string[] AgeLabels =
    {
        Strings.Get("Filter_1MonthShort"), Strings.Get("Filter_3MonthsShort"), Strings.Get("Filter_6MonthsShort"),
        Strings.Get("Filter_1YearShort"), Strings.Get("Filter_2YearsShort"), Strings.Get("Filter_5YearsShort")
    };

    /// <summary>The quick filters: a label and the filter text it replaces the box with.</summary>
    private static readonly (string Label, string Filter)[] Presets =
    {
        (Strings.Get("Preset_LargeFiles"), ">1GB is:file"),
        (Strings.Get("Preset_BigVideos"), "type:video >500MB"),
        (Strings.Get("Preset_InstallersArchives"), "type:archives,programs >100MB"),
        (Strings.Get("Preset_Untouched2Years"), "older than 2 years is:file"),
        (Strings.Get("Preset_BigAndOld"), ">500MB older than 1 year is:file"),
        (Strings.Get("Preset_RecentlyChanged"), "newer than 1 week is:file")
    };

    /// <summary>True while <see cref="Sync"/> sets controls, so their change handlers do not write the spec back.</summary>
    private bool _syncingFilterUi;
    private TextBox? _typedBox;    // the name box last typed in, and what its text said then: see NameBoxChanged
    private FilterSpec? _typed;
    /// <summary>True while the drawer was open on the map and is put away because another view is showing; it comes back with the map.</summary>
    private bool _drawerParked;

    private TextBox? _drawerName;
    private RangeBars? _sizeBars, _ageBars;
    private TextBlock? _sizeValue, _ageValue;
    private readonly Dictionary<FileCategory, (CheckBox Row, Border Bar, TextBlock Size)> _drawerTypes = new();
    private StackPanel? _typeList;
    private Button? _typesMore;
    /// <summary>True while the type list shows every type, not only the largest few.</summary>
    private bool _typesExpanded;
    /// <summary>The scan's bytes by file size and age for the two charts, and the scan and measure they were added up for.</summary>
    private FileSpread? _spread;
    private (FsNode Root, SizeMeasure Measure)? _spreadFor;
    private CancellationTokenSource? _spreadCts;
    private readonly List<ToggleButton> _drawerKinds = new();
    private TextBlock? _drawerInfo;
    private Button? _drawerSelect;

    /// <summary>The filter text parsed afresh on every read; an empty box gives an empty spec.</summary>
    private FilterSpec CurrentSpec => FilterSpec.Parse(_box.Text ?? string.Empty);
}
