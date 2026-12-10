namespace SpaceSharp.Services;

/// <summary>The report's tables: a head, rows of text and bars, and a thin rule under each row.</summary>
public sealed partial class DriveReportLayout
{
    /// <summary>The clear space between one column's content and the next column.</summary>
    private const double Gutter = 10;
    private const double RowPadding = 5.25;
    private const double TableHeadHeight = 19;
    /// <summary>The line height of the dim second lines under a cell's text.</summary>
    private const double UnderLineHeight = 12;
    private const double BarHeight = 7.5;
    /// <summary>The height of a row with one line of text.</summary>
    private const double PlainRowHeight = 2 * RowPadding + LineHeight;

    /// <summary>One column of a table.</summary>
    /// <param name="Header">The column's heading.</param>
    /// <param name="Width">The column's full width, the gutter to the next column included.</param>
    /// <param name="AlignRight">True sets the heading and the cells against the column's right edge, for numbers.</param>
    private readonly record struct Column(string Header, double Width, bool AlignRight = false)
    {
        /// <summary>The widest a line of text may be in the column.</summary>
        public double TextWidth => AlignRight ? Width : Width - Gutter;
    }

    /// <summary>One cell of a table row: lines of text, optionally with dimmer lines under them, or a bar.</summary>
    /// <param name="Lines">The cell's lines; empty for a bar or an empty cell.</param>
    /// <param name="Font">The typeface of the lines.</param>
    /// <param name="Color">The color of the lines as 0xRRGGBB.</param>
    /// <param name="Under">Smaller, dimmer lines set under the others; null for none.</param>
    /// <param name="Share">The filled part of a bar, 0 to 1; negative for a cell without a bar.</param>
    private readonly record struct Cell(IReadOnlyList<string> Lines, ReportFont Font, uint Color, IReadOnlyList<string>? Under = null, double Share = -1)
    {
        /// <summary>The height of the cell's content, without the row's padding.</summary>
        public double Height => Math.Max(LineHeight, Lines.Count * LineHeight + (Under?.Count ?? 0) * UnderLineHeight);
    }

    /// <summary>A cell with one line, shortened in its middle when it is too wide.</summary>
    /// <param name="text">The text.</param>
    /// <param name="column">The column the cell is in, for the width.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <returns>The cell.</returns>
    private Cell One(string text, Column column, ReportFont font = ReportFont.Regular, uint color = Ink) =>
        new(new[] { Fit(text, font, BodySize, column.TextWidth) }, font, color);

    /// <summary>A cell whose text wraps onto as many lines as it needs.</summary>
    /// <param name="text">The text.</param>
    /// <param name="column">The column the cell is in, for the width.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <returns>The cell.</returns>
    private Cell Wrapped(string text, Column column, ReportFont font = ReportFont.Regular, uint color = Ink) =>
        new(Wrap(text, font, BodySize, column.TextWidth), font, color);

    /// <summary>A cell that shows a share as a bar.</summary>
    /// <param name="share">The filled part, 0 to 1.</param>
    /// <returns>The cell.</returns>
    private static Cell BarCell(double share) => new(Array.Empty<string>(), ReportFont.Regular, Ink, null, Math.Clamp(share, 0, 1));

    /// <summary>An empty cell.</summary>
    private static Cell Blank => new(Array.Empty<string>(), ReportFont.Regular, Ink);

    /// <summary>The height a row takes.</summary>
    /// <param name="cells">The row's cells.</param>
    /// <returns>The tallest cell plus the padding above and below.</returns>
    private static double RowHeight(IReadOnlyList<Cell> cells) => 2 * RowPadding + cells.Max(cell => cell.Height);

    /// <summary>Draws a table's head: the column names with a rule under them.</summary>
    /// <param name="x">The table's left edge.</param>
    /// <param name="y">The head's top.</param>
    /// <param name="columns">The columns.</param>
    private void HeadAt(double x, double y, IReadOnlyList<Column> columns)
    {
        double left = x;
        double baseline = y + 11;
        foreach (Column column in columns)
        {
            if (column.AlignRight)
            {
                LabelRight(left + column.Width, baseline, column.Header, ReportFont.SemiBold, SmallSize, Dim);
            }
            else
            {
                Label(left, baseline, column.Header, ReportFont.SemiBold, SmallSize, Dim);
            }

            left += column.Width;
        }

        _page.Add(new ReportBox(x, y + TableHeadHeight - 0.75, columns.Sum(column => column.Width), 0.75, Ink));
    }

    /// <summary>Draws one row with a thin rule under it.</summary>
    /// <param name="x">The table's left edge.</param>
    /// <param name="y">The row's top.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="cells">One cell per column.</param>
    /// <returns>The row's height.</returns>
    private double RowAt(double x, double y, IReadOnlyList<Column> columns, IReadOnlyList<Cell> cells)
    {
        double height = RowHeight(cells);
        double left = x;
        for (int index = 0; index < columns.Count && index < cells.Count; index++)
        {
            Column column = columns[index];
            Cell cell = cells[index];
            double top = y + RowPadding;
            if (cell.Share >= 0)
            {
                Bar(left, top + (LineHeight - BarHeight) / 2, column.Width - Gutter, BarHeight, cell.Share, Amber);
            }

            foreach (string line in cell.Lines)
            {
                PlaceInColumn(left, top + (LineHeight + BodySize * CapHeight) / 2, line, column, cell.Font, BodySize, cell.Color);
                top += LineHeight;
            }

            foreach (string line in cell.Under ?? Array.Empty<string>())
            {
                PlaceInColumn(left, top + (UnderLineHeight + SmallSize * CapHeight) / 2, line, column, ReportFont.Regular, SmallSize, Dim);
                top += UnderLineHeight;
            }

            left += column.Width;
        }

        _page.Add(new ReportBox(x, y + height - 0.75, columns.Sum(column => column.Width), 0.75, RowRule));
        return height;
    }

    /// <summary>Sets a line of text in a column, on the side the column aligns to.</summary>
    /// <param name="left">The column's left edge.</param>
    /// <param name="baseline">The baseline.</param>
    /// <param name="text">The text.</param>
    /// <param name="column">The column.</param>
    /// <param name="font">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="color">The color as 0xRRGGBB.</param>
    private void PlaceInColumn(double left, double baseline, string text, Column column, ReportFont font, double size, uint color)
    {
        if (column.AlignRight)
        {
            LabelRight(left + column.Width, baseline, text, font, size, color);
        }
        else
        {
            Label(left, baseline, text, font, size, color);
        }
    }

    /// <summary>Draws a whole table at a fixed place, without page breaks; for two tables side by side.</summary>
    /// <param name="x">The table's left edge.</param>
    /// <param name="y">The table's top.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows, one cell per column each.</param>
    /// <returns>The y just below the last row.</returns>
    private double TableAt(double x, double y, IReadOnlyList<Column> columns, IReadOnlyList<IReadOnlyList<Cell>> rows)
    {
        HeadAt(x, y, columns);
        double top = y + TableHeadHeight;
        foreach (IReadOnlyList<Cell> row in rows)
        {
            top += RowAt(x, top, columns, row);
        }

        return top;
    }

    /// <summary>Draws a table at the cursor, across the content width, and moves the cursor below it. A row that does not fit goes
    /// to a new page, under a repeated head, and takes the row before it along when it is the last one.</summary>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows, one cell per column each.</param>
    private void Table(IReadOnlyList<Column> columns, IReadOnlyList<IReadOnlyList<Cell>> rows)
    {
        HeadAt(Left, _y, columns);
        _y += TableHeadHeight;
        for (int index = 0; index < rows.Count; index++)
        {
            // The last row is never left alone on a new page: the one before it goes along when the two do not both fit.
            bool beforeLast = index == rows.Count - 2 && rows.Count > 2;
            double height = RowHeight(rows[index]) + (beforeLast ? RowHeight(rows[index + 1]) : 0);
            if (Need(height))
            {
                HeadAt(Left, _y, columns);
                _y += TableHeadHeight;
            }

            _y += RowAt(Left, _y, columns, rows[index]);
        }
    }

    /// <summary>The bar cell for one line of a breakdown, scaled so the largest line fills its track.</summary>
    /// <param name="row">The line.</param>
    /// <param name="rows">All the lines of the breakdown.</param>
    /// <returns>The cell.</returns>
    private static Cell ScaledBar(ReportRow row, IReadOnlyList<ReportRow> rows)
    {
        long most = rows.Max(other => other.Bytes);
        return BarCell(most <= 0 ? 0 : (double)row.Bytes / most);
    }
}
