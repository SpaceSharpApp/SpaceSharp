using System.Globalization;

namespace SpaceSharp.Layout;

/// <summary>The columns of the Tree view's table.</summary>
public enum TreeColumn
{
    /// <summary>The item's name, with its indent, chevron and icon.</summary>
    Name,
    /// <summary>The item's share of the folder it is in, as a bar and a percentage.</summary>
    Share,
    /// <summary>The item's size.</summary>
    Size,
    /// <summary>How many files a folder holds.</summary>
    Files,
    /// <summary>How many folders a folder holds.</summary>
    Folders,
    /// <summary>When the item last changed.</summary>
    Modified
}

/// <summary>
/// The order and the widths of the Tree view's columns, as the user left them. Every column has a width of its own
/// except the share column, which takes the room the others leave, so its bar grows with the window.
/// </summary>
public sealed class TreeColumns
{
    /// <summary>The gap between two columns, in device-independent pixels.</summary>
    public const double Spacing = 12;
    /// <summary>How far to either side of the middle of a gap a press still takes hold of the edge.</summary>
    public const double GripReach = 6;
    /// <summary>The column that takes the room left over.</summary>
    public const TreeColumn Fill = TreeColumn.Share;
    /// <summary>The narrowest the fill column gets: a bar worth reading and its percentage.</summary>
    public const double FillMin = 180;

    private static readonly TreeColumn[] DefaultOrder =
    {
        TreeColumn.Name, TreeColumn.Share, TreeColumn.Size, TreeColumn.Files, TreeColumn.Folders, TreeColumn.Modified
    };

    private readonly List<TreeColumn> _order = new(DefaultOrder);
    private readonly double[] _widths = new double[DefaultOrder.Length];

    /// <summary>The columns in their default order, at their default widths.</summary>
    public TreeColumns()
    {
        foreach (TreeColumn column in DefaultOrder)
        {
            _widths[(int)column] = DefaultWidth(column);
        }
    }

    /// <summary>How many columns the table has.</summary>
    public static int Count => DefaultOrder.Length;

    /// <summary>The columns from left to right.</summary>
    public IReadOnlyList<TreeColumn> Order => _order;

    /// <summary>The width a column starts with.</summary>
    /// <param name="column">Any column.</param>
    /// <returns>The width in device-independent pixels; for the fill column, its narrowest.</returns>
    public static double DefaultWidth(TreeColumn column) => column switch
    {
        TreeColumn.Name => 380,
        TreeColumn.Share => FillMin,
        TreeColumn.Size => 100,
        TreeColumn.Modified => 110,
        _ => 80
    };

    /// <summary>The narrowest a column can be dragged.</summary>
    /// <param name="column">Any column.</param>
    /// <returns>The width in device-independent pixels.</returns>
    public static double MinWidth(TreeColumn column) => column switch
    {
        TreeColumn.Name => 160,
        TreeColumn.Share => FillMin,
        TreeColumn.Modified => 80,
        _ => 60
    };

    /// <summary>The widest a column can be dragged.</summary>
    /// <param name="column">Any column.</param>
    /// <returns>The width in device-independent pixels.</returns>
    public static double MaxWidth(TreeColumn column) => column == TreeColumn.Name ? 1600 : 400;

    /// <summary>The width the user gave a column.</summary>
    /// <param name="column">Any column.</param>
    /// <returns>The width in device-independent pixels; for the fill column, its narrowest.</returns>
    public double Width(TreeColumn column) => _widths[(int)column];

    /// <summary>Where a column stands, counted from the left.</summary>
    /// <param name="column">Any column.</param>
    /// <returns>The position, from zero.</returns>
    public int PositionOf(TreeColumn column) => _order.IndexOf(column);

    /// <summary>True when nothing has been moved or resized.</summary>
    public bool IsDefault => _order.SequenceEqual(DefaultOrder) && DefaultOrder.All(column => _widths[(int)column] == DefaultWidth(column));

    /// <summary>Puts every column back where it started.</summary>
    public void Reset()
    {
        _order.Clear();
        _order.AddRange(DefaultOrder);
        foreach (TreeColumn column in DefaultOrder)
        {
            _widths[(int)column] = DefaultWidth(column);
        }
    }

    /// <summary>Reads the columns from the text <see cref="ToString"/> writes. Anything that cannot be read is left out: an unknown
    /// name is skipped, a width out of range is brought into range, a column named twice counts once, and a column that is missing
    /// is added at the end, so a file from another version still gives a whole table.</summary>
    /// <param name="text">The saved text; null or empty gives the default columns.</param>
    /// <returns>The columns.</returns>
    public static TreeColumns Parse(string? text)
    {
        var columns = new TreeColumns();
        if (string.IsNullOrWhiteSpace(text))
        {
            return columns;
        }

        var order = new List<TreeColumn>();
        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] pieces = part.Split(':', 2);
            if (!Enum.TryParse(pieces[0], ignoreCase: true, out TreeColumn column) || !Enum.IsDefined(column) || order.Contains(column))
            {
                continue;
            }
            order.Add(column);
            if (pieces.Length == 2 && column != Fill
                && double.TryParse(pieces[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double width) && double.IsFinite(width))
            {
                columns._widths[(int)column] = Math.Clamp(Math.Round(width), MinWidth(column), MaxWidth(column));
            }
        }
        order.AddRange(DefaultOrder.Where(column => !order.Contains(column)));
        columns._order.Clear();
        columns._order.AddRange(order);

        return columns;
    }

    /// <summary>The columns as one line of text for the settings file, such as "Name:380,Share,Size:100".</summary>
    /// <returns>The columns from left to right, each with its width; the fill column has none.</returns>
    public override string ToString() => string.Join(",", _order.Select(column => column == Fill
        ? column.ToString()
        : column + ":" + _widths[(int)column].ToString("0", CultureInfo.InvariantCulture)));

    /// <summary>The width each column gets in a table of a given width. The fill column takes what the others leave; when that is
    /// less than it needs, the name column gives way, down to its narrowest.</summary>
    /// <param name="available">The table's width between its margins; zero or less, before the first layout, counts as wide enough.</param>
    /// <returns>The widths from left to right.</returns>
    public double[] Fit(double available)
    {
        double[] widths = new double[_order.Count];
        double others = 0;
        for (int i = 0; i < _order.Count; i++)
        {
            widths[i] = _order[i] == Fill ? FillMin : _widths[(int)_order[i]];
            if (_order[i] != Fill)
            {
                others += widths[i];
            }
        }
        if (available <= 0)
        {
            return widths;
        }

        double left = available - Spacing * (_order.Count - 1) - others;
        int fillAt = PositionOf(Fill);
        if (left >= FillMin)
        {
            widths[fillAt] = left;
            return widths;
        }

        int nameAt = PositionOf(TreeColumn.Name);
        widths[nameAt] = Math.Max(MinWidth(TreeColumn.Name), widths[nameAt] - (FillMin - left));
        return widths;
    }

    /// <summary>The column a press takes hold of to resize, when it lands on the gap between two columns. Columns left of the fill
    /// column are dragged by their right edge and columns right of it by their left edge, so the edge under the pointer is the one
    /// that moves.</summary>
    /// <param name="x">The press, measured from the left edge of the first column.</param>
    /// <param name="widths">The widths the columns are drawn at, from left to right.</param>
    /// <returns>The column, and 1 when dragging right widens it or -1 when dragging right narrows it; null away from every gap.</returns>
    public (TreeColumn Column, int Direction)? GripAt(double x, IReadOnlyList<double> widths)
    {
        int fillAt = PositionOf(Fill);
        double edge = 0;
        for (int i = 0; i < _order.Count - 1; i++)
        {
            edge += widths[i];
            double middle = edge + Spacing / 2;
            if (Math.Abs(x - middle) <= GripReach)
            {
                return i < fillAt ? (_order[i], 1) : (_order[i + 1], -1);
            }
            edge += Spacing;
        }

        return null;
    }

    /// <summary>The column under a point of the header row; a point in a gap belongs to the column before it.</summary>
    /// <param name="x">The point, measured from the left edge of the first column.</param>
    /// <param name="widths">The widths the columns are drawn at, from left to right.</param>
    /// <returns>The column; the first one left of the table and the last one right of it.</returns>
    public TreeColumn ColumnAt(double x, IReadOnlyList<double> widths)
    {
        double edge = 0;
        for (int i = 0; i < _order.Count; i++)
        {
            edge += widths[i] + Spacing;
            if (x < edge)
            {
                return _order[i];
            }
        }

        return _order[^1];
    }

    /// <summary>Where a dragged column would land: before the first column whose middle is right of the pointer.</summary>
    /// <param name="x">The pointer, measured from the left edge of the first column.</param>
    /// <param name="widths">The widths the columns are drawn at, from left to right.</param>
    /// <returns>The gap, from 0 (before the first column) to <see cref="Count"/> (after the last).</returns>
    public int GapAt(double x, IReadOnlyList<double> widths)
    {
        double left = 0;
        for (int i = 0; i < _order.Count; i++)
        {
            if (x < left + widths[i] / 2)
            {
                return i;
            }
            left += widths[i] + Spacing;
        }

        return _order.Count;
    }

    /// <summary>Where a gap is drawn in the header row: the middle of the space between two columns, or the table's edge.</summary>
    /// <param name="gap">A gap, as <see cref="GapAt"/> gives it.</param>
    /// <param name="widths">The widths the columns are drawn at, from left to right.</param>
    /// <returns>The distance from the left edge of the first column.</returns>
    public double GapOffset(int gap, IReadOnlyList<double> widths)
    {
        gap = Math.Clamp(gap, 0, _order.Count);
        double offset = 0;
        for (int i = 0; i < gap; i++)
        {
            offset += widths[i] + Spacing;
        }
        if (gap == 0)
        {
            return 0;
        }

        return gap == _order.Count ? offset - Spacing : offset - Spacing / 2;
    }

    /// <summary>Moves a column into a gap.</summary>
    /// <param name="column">The column to move.</param>
    /// <param name="gap">The gap to drop it in, as <see cref="GapAt"/> gives it; the gaps on either side of the column leave it where it is.</param>
    /// <returns>True when the order changed.</returns>
    public bool Move(TreeColumn column, int gap)
    {
        int from = PositionOf(column);
        gap = Math.Clamp(gap, 0, _order.Count);
        int to = gap > from ? gap - 1 : gap;
        if (to == from)
        {
            return false;
        }
        _order.RemoveAt(from);
        _order.Insert(to, column);

        return true;
    }

    /// <summary>Gives a column a new width, kept between its narrowest and its widest and no wider than the table has room for.</summary>
    /// <param name="column">The column; the fill column has no width of its own and is left alone.</param>
    /// <param name="width">The width asked for.</param>
    /// <param name="available">The table's width between its margins; zero or less puts no limit on the room.</param>
    /// <returns>True when the width changed.</returns>
    public bool Resize(TreeColumn column, double width, double available)
    {
        if (column == Fill)
        {
            return false;
        }

        double widest = MaxWidth(column);
        if (available > 0)
        {
            double others = _order.Where(other => other != Fill && other != column).Sum(other => _widths[(int)other]);
            double room = available - Spacing * (_order.Count - 1) - others - FillMin;
            widest = Math.Min(widest, room);
        }
        double narrowest = MinWidth(column);
        double wanted = Math.Round(Math.Max(narrowest, Math.Min(width, widest)));
        if (wanted == _widths[(int)column])
        {
            return false;
        }
        _widths[(int)column] = wanted;

        return true;
    }
}
