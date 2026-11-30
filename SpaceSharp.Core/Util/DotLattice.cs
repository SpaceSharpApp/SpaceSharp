namespace SpaceSharp.Util;

/// <summary>A lattice of dots for a quiet background: rows of evenly spaced dots, every second row shifted half a step, so the
/// dots line up along the diagonals.</summary>
public static class DotLattice
{
    /// <summary>The centers of the dots that cover an area.</summary>
    /// <param name="width">The area's width.</param>
    /// <param name="height">The area's height.</param>
    /// <param name="spacing">The distance between two dots in a row; the rows are half of it apart. Must be above 0.</param>
    /// <returns>The dot centers, row by row, all inside the area with half a row's distance to its edges; empty when the area has no size.</returns>
    public static IEnumerable<(double X, double Y)> Centers(double width, double height, double spacing)
    {
        if (width <= 0 || height <= 0 || spacing <= 0)
        {
            yield break;
        }
        double rowStep = spacing / 2;
        int row = 0;
        for (double y = rowStep / 2; y <= height - rowStep / 2; y += rowStep)
        {
            // Odd rows start half a step in, which makes the diagonals.
            double start = row % 2 == 0 ? rowStep / 2 : rowStep / 2 + spacing / 2;
            for (double x = start; x <= width - rowStep / 2; x += spacing)
            {
                yield return (x, y);
            }
            row++;
        }
    }
}
