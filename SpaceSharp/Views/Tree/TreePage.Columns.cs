using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Layout;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Views;

/// <summary>The Tree view: the columns, which the header row lets the user resize and reorder.</summary>
public sealed partial class TreePage
{
    /// <summary>How far a pressed header moves before the press counts as a drag and not a click.</summary>
    private const double DragStart = 6;

    /// <summary>What the pointer is doing with the header row.</summary>
    private enum HeaderDrag
    {
        None,
        Pressed,    // down on a header, not yet moved: a release sorts
        Moving,     // dragging a header to another place
        Resizing    // dragging the edge of a column
    }

    private readonly Cursor _handCursor = new(StandardCursorType.Hand);
    private readonly Cursor _resizeCursor = new(StandardCursorType.SizeWestEast);
    private readonly HashSet<Grid> _liveRows = new();                          // the rows on screen, kept in step with the header
    private readonly Control[] _headerCells = new Control[TreeColumns.Count];   // by column, not by position
    private TreeColumns _columns = new();
    private Grid _headerGrid = null!;
    private Border _dropMark = null!;
    private readonly Border[] _edgeLines = new Border[TreeColumns.Count - 1];    // the line in each gap, by gap from the left
    private readonly Border[] _edgeGlows = new Border[TreeColumns.Count - 1];    // the same line in the accent color, shown under the pointer
    private double[] _shownWidths = Array.Empty<double>();
    private HeaderDrag _drag;
    private TreeColumn _dragColumn;
    private int _dragDirection;       // 1 when dragging right widens the column, -1 when it narrows it
    private double _dragFromX;
    private double _dragFromWidth;

    /// <summary>The sort key a click on a column's header applies; the share column sorts by size, which is what it shows.</summary>
    /// <param name="column">Any column.</param>
    /// <returns>The sort key.</returns>
    private static TreeSort SortOf(TreeColumn column) => column switch
    {
        TreeColumn.Name => TreeSort.Name,
        TreeColumn.Files => TreeSort.Files,
        TreeColumn.Folders => TreeSort.Folders,
        TreeColumn.Modified => TreeSort.Modified,
        _ => TreeSort.Size
    };

    /// <summary>Six column definitions for the header row or a data row, at the widths the columns have now.</summary>
    /// <returns>The definitions, from left to right.</returns>
    private ColumnDefinitions NewColumnDefinitions()
    {
        var definitions = new ColumnDefinitions();
        for (int i = 0; i < TreeColumns.Count; i++)
        {
            definitions.Add(new ColumnDefinition());
        }
        SetWidths(definitions, _columns.Fit(_headerGrid.Bounds.Width));

        return definitions;
    }

    /// <summary>Gives column definitions their widths: the fill column takes the room left over, the others the width they were given.</summary>
    /// <param name="definitions">The six definitions of a row.</param>
    /// <param name="widths">The widths from left to right, as <see cref="TreeColumns.Fit"/> gives them.</param>
    private void SetWidths(ColumnDefinitions definitions, double[] widths)
    {
        for (int i = 0; i < definitions.Count && i < widths.Length; i++)
        {
            bool fills = _columns.Order[i] == TreeColumns.Fill;
            definitions[i].MinWidth = fills ? TreeColumns.FillMin : 0;
            definitions[i].Width = fills ? new GridLength(1, GridUnitType.Star) : new GridLength(widths[i], GridUnitType.Pixel);
        }
    }

    /// <summary>Puts the cells of a row in the order the columns are in. A row's cells are its children in the order of
    /// <see cref="TreeColumn"/>; a "more" line has one cell across the table and is left as it is.</summary>
    /// <param name="row">A data row.</param>
    private void PlaceCells(Grid row)
    {
        if (row.Children.Count != TreeColumns.Count)
        {
            return;
        }
        for (int i = 0; i < TreeColumns.Count; i++)
        {
            Grid.SetColumn(row.Children[i], _columns.PositionOf((TreeColumn)i));
        }
    }

    /// <summary>Keeps a data row in step with the header for as long as it is on screen.</summary>
    /// <param name="row">A row the table's template just built.</param>
    private void TrackRow(Grid row)
    {
        row.AttachedToVisualTree += (_, _) =>
        {
            _liveRows.Add(row);
            // The columns may have changed between the row being built and being shown.
            SetWidths(row.ColumnDefinitions, _columns.Fit(_headerGrid.Bounds.Width));
            PlaceCells(row);
        };
        row.DetachedFromVisualTree += (_, _) => _liveRows.Remove(row);
    }

    /// <summary>Lays the header row and every row on screen out again, after a column was moved or resized or the table changed width.</summary>
    /// <param name="always">False skips the work when the widths came out the same as last time.</param>
    private void ApplyColumns(bool always = true)
    {
        double[] widths = _columns.Fit(_headerGrid.Bounds.Width);
        if (!always && widths.AsSpan().SequenceEqual(_shownWidths))
        {
            return;
        }
        _shownWidths = widths;

        SetWidths(_headerGrid.ColumnDefinitions, widths);
        foreach (TreeColumn column in _columns.Order)
        {
            Grid.SetColumn(_headerCells[(int)column], _columns.PositionOf(column));
        }
        foreach (Grid row in _liveRows)
        {
            SetWidths(row.ColumnDefinitions, widths);
            PlaceCells(row);
        }
    }

    /// <summary>Remembers the columns in the settings; the default columns are stored as nothing.</summary>
    private void SaveColumns() => Host.Columns = _columns.IsDefault ? string.Empty : _columns.ToString();

    /// <summary>Puts every column back in its place at its first width.</summary>
    private void ResetColumns()
    {
        _columns.Reset();
        ApplyColumns();
        SaveColumns();
    }

    /// <summary>The widths the header's columns are drawn at right now, the fill column included.</summary>
    /// <returns>The widths from left to right.</returns>
    private double[] DrawnWidths() => _headerGrid.ColumnDefinitions.Select(definition => definition.ActualWidth).ToArray();

    /// <summary>Draws a line in every gap of the header row, so the edges that can be dragged are seen. Each line belongs to the
    /// position left of its gap and hangs off that cell's right side, so it follows the columns however they are laid out.</summary>
    private void AddEdgeLines()
    {
        double half = TreeColumns.Spacing / 2;
        for (int gap = 0; gap < _edgeLines.Length; gap++)
        {
            var line = new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 7, -half - 0.5, 7), Opacity = 0.55, IsHitTestVisible = false };
            line.Bind(Border.BackgroundProperty, this.GetResourceObservable("TextDim"));
            var glow = new Border { Width = 3, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, -half - 1.5, 4), CornerRadius = new CornerRadius(1), IsVisible = false, IsHitTestVisible = false };
            glow.Bind(Border.BackgroundProperty, this.GetResourceObservable("Accent"));
            Grid.SetColumn(line, gap);
            Grid.SetColumn(glow, gap);
            _edgeLines[gap] = line;
            _edgeGlows[gap] = glow;
            _headerGrid.Children.Add(line);
            _headerGrid.Children.Add(glow);
        }
    }

    /// <summary>Lights the line of the edge a press would take hold of, and puts the others out.</summary>
    /// <param name="grip">The column and direction <see cref="TreeColumns.GripAt"/> gave; null lights none.</param>
    private void LightEdge((TreeColumn Column, int Direction)? grip)
    {
        int lit = -1;
        if (grip is { } held)
        {
            // A column left of the fill column is held by the gap after it, one right of it by the gap before it.
            lit = held.Direction > 0 ? _columns.PositionOf(held.Column) : _columns.PositionOf(held.Column) - 1;
        }
        for (int gap = 0; gap < _edgeGlows.Length; gap++)
        {
            _edgeGlows[gap].IsVisible = gap == lit;
        }
    }

    /// <summary>Makes the header row answer the pointer: a click sorts, a drag moves a column, a drag on an edge resizes one, and a
    /// right-click offers to put the columns back.</summary>
    private void WireHeader()
    {
        _headerGrid.PointerPressed += Header_PointerPressed;
        _headerGrid.PointerMoved += Header_PointerMoved;
        _headerGrid.PointerReleased += Header_PointerReleased;
        _headerGrid.PointerCaptureLost += (_, _) => EndDrag();
        _headerGrid.PointerExited += (_, _) =>
        {
            if (_drag == HeaderDrag.None)
            {
                LightEdge(null);
            }
        };
        _headerGrid.SizeChanged += (_, _) => ApplyColumns(always: false);

        var reset = new MenuItem { Header = Strings.Get("Tree_ResetColumns"), Icon = Icons.Make("Refresh", 14, "TextDim") };
        reset.Click += (_, _) => ResetColumns();
        var menu = new ContextMenu();
        menu.Items.Add(reset);
        _headerGrid.ContextMenu = menu;
    }

    /// <summary>A left press takes hold of a column's edge when it lands on one, and of the column otherwise.</summary>
    /// <param name="sender">The header row.</param>
    /// <param name="e">The press.</param>
    private void Header_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_headerGrid).Properties.IsLeftButtonPressed)
        {
            return;
        }

        double x = e.GetPosition(_headerGrid).X;
        double[] widths = DrawnWidths();
        if (_columns.GripAt(x, widths) is { } grip)
        {
            _drag = HeaderDrag.Resizing;
            _dragColumn = grip.Column;
            _dragDirection = grip.Direction;
            _dragFromWidth = widths[_columns.PositionOf(grip.Column)];
            LightEdge(grip);
        }
        else
        {
            _drag = HeaderDrag.Pressed;
            _dragColumn = _columns.ColumnAt(x, widths);
        }
        _dragFromX = x;
        e.Pointer.Capture(_headerGrid);
        e.Handled = true;
    }

    /// <summary>Shows the resize cursor over an edge, and carries a drag on: an edge follows the pointer, a moved column shows where it would land.</summary>
    /// <param name="sender">The header row.</param>
    /// <param name="e">The move.</param>
    private void Header_PointerMoved(object? sender, PointerEventArgs e)
    {
        double x = e.GetPosition(_headerGrid).X;
        switch (_drag)
        {
            case HeaderDrag.None:
                (TreeColumn Column, int Direction)? grip = _columns.GripAt(x, DrawnWidths());
                _headerGrid.Cursor = grip is null ? _handCursor : _resizeCursor;
                LightEdge(grip);
                break;
            case HeaderDrag.Pressed when Math.Abs(x - _dragFromX) > DragStart:
                _drag = HeaderDrag.Moving;
                _headerCells[(int)_dragColumn].Opacity = 0.45;
                ShowDropMark(x);
                break;
            case HeaderDrag.Moving:
                ShowDropMark(x);
                break;
            case HeaderDrag.Resizing:
                double wanted = _dragFromWidth + _dragDirection * (x - _dragFromX);
                if (_columns.Resize(_dragColumn, wanted, _headerGrid.Bounds.Width))
                {
                    ApplyColumns();
                }
                break;
        }
    }

    /// <summary>Ends what the press began: a click sorts, a moved column lands, and a new width or order is remembered.</summary>
    /// <param name="sender">The header row.</param>
    /// <param name="e">The release.</param>
    private void Header_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        HeaderDrag ended = _drag;
        TreeColumn column = _dragColumn;
        double x = e.GetPosition(_headerGrid).X;
        double[] widths = DrawnWidths();
        EndDrag();
        e.Pointer.Capture(null);

        switch (ended)
        {
            case HeaderDrag.Pressed:
                SortBy(SortOf(column));
                break;
            case HeaderDrag.Moving:
                if (_columns.Move(column, _columns.GapAt(x, widths)))
                {
                    ApplyColumns();
                    SaveColumns();
                }
                break;
            case HeaderDrag.Resizing:
                SaveColumns();
                break;
        }
    }

    /// <summary>Puts the header row back to rest: no drag, no mark, every header at full strength.</summary>
    private void EndDrag()
    {
        _drag = HeaderDrag.None;
        _dropMark.IsVisible = false;
        LightEdge(null);
        foreach (Control cell in _headerCells)
        {
            cell.Opacity = 1;
        }
    }

    /// <summary>Draws the line that shows where a dragged column would land.</summary>
    /// <param name="x">The pointer, measured from the left edge of the first column.</param>
    private void ShowDropMark(double x)
    {
        double[] widths = DrawnWidths();
        double offset = _columns.GapOffset(_columns.GapAt(x, widths), widths);
        double left = Math.Clamp(offset - 1, 0, Math.Max(0, _headerGrid.Bounds.Width - 2));
        _dropMark.Margin = new Thickness(left, 5, 0, 5);
        _dropMark.IsVisible = true;
    }
}
