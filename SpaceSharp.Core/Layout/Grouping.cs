using SpaceSharp.Models;

namespace SpaceSharp.Layout;

/// <summary>Decides where a folder's child list is cut between own boxes and one group box.</summary>
public static class Grouping
{
    /// <summary>Index of the first child (sorted largest first) that would get fewer than <paramref name="belowArea"/> pixels.</summary>
    /// <param name="children">A folder's children sorted largest first by <paramref name="measure"/>; the scan stops at the first one under the limit.</param>
    /// <param name="measure">Which size of a child decides its on-screen area.</param>
    /// <param name="pixelsPerByte">The scale the parent is drawn at; zero, negative, NaN or infinite means nothing is drawable and the cutoff is 0.</param>
    /// <param name="belowArea">The smallest box area, in square pixels, still worth drawing on its own.</param>
    /// <returns>The count of children that keep their own box; 0 groups them all, <c>children.Count</c> groups none.</returns>
    public static int Cutoff(IReadOnlyList<FsNode> children, SizeMeasure measure, double pixelsPerByte, double belowArea)
    {
        if (pixelsPerByte <= 0 || double.IsNaN(pixelsPerByte) || double.IsInfinity(pixelsPerByte))
        {
            return 0;
        }

        for (int i = 0; i < children.Count; i++)
        {
            if (children[i].SizeFor(measure) * pixelsPerByte < belowArea)
            {
                return i;
            }
        }

        return children.Count;
    }

    /// <summary>The cutoff judged against the container's on-screen area.</summary>
    /// <remarks>The area is rounded down to a power of two so a zoom re-cuts only when the area doubles.</remarks>
    /// <param name="children">A folder's children sorted largest first by <paramref name="measure"/>.</param>
    /// <param name="measure">Which size of a child decides its on-screen area.</param>
    /// <param name="containerSize">The folder's own size in bytes by the same measure; zero or less means the cutoff is 0.</param>
    /// <param name="contentWidth">The width the folder's children are drawn into, in pixels; zero or less means the cutoff is 0.</param>
    /// <param name="contentHeight">The height the folder's children are drawn into, in pixels; zero or less means the cutoff is 0.</param>
    /// <param name="belowArea">The smallest box area, in square pixels, still worth drawing on its own.</param>
    /// <returns>The count of children that keep their own box, as for <see cref="Cutoff"/>.</returns>
    public static int CutoffOnScreen(IReadOnlyList<FsNode> children, SizeMeasure measure, long containerSize, double contentWidth, double contentHeight, double belowArea)
    {
        if (containerSize <= 0 || contentWidth <= 0 || contentHeight <= 0)
        {
            return 0;
        }

        double roundedArea = Math.Pow(2, Math.Floor(Math.Log2(contentWidth * contentHeight)));
        return Cutoff(children, measure, roundedArea / containerSize, belowArea);
    }

    /// <summary>How many times longer than wide a leftover strip is before it is folded.</summary>
    private const double StripRatio = 5;

    /// <summary>How many times longer than wide the strip's first box is before the strip counts as slivers; a strip of squarish boxes is left alone.</summary>
    private const double SliverRatio = 2;

    /// <summary>The largest share of the folder a leftover strip may hold; more than this is a real part of the folder, not leftovers.</summary>
    private const double StripShare = 0.2;

    /// <summary>Finds the leftovers a layout squeezed into one thin strip: the smallest children, stacked along an edge beside something
    /// far larger, each drawn as a sliver.</summary>
    /// <remarks>Only shapes are compared, never pixel sizes, so the answer is the same at every zoom.</remarks>
    /// <param name="rects">The boxes of a folder's children in layout order, largest first; an empty rectangle is a child that got no box.</param>
    /// <returns>The index of the first child in the strip, when the children from there on fill one rectangle at least five times
    /// longer than wide, hold a fifth of the folder or less, and start with a box that is itself a sliver; -1 when there is no such
    /// strip or it would hold fewer than two boxes.</returns>
    public static int ThinTail(IReadOnlyList<LayoutRect> rects)
    {
        int count = rects.Count;
        if (count < 3)
        {
            return -1;
        }

        // Walking back from the smallest child: the box around everything from each index on, its filled area and its box count.
        var around = new LayoutRect[count];
        double[] filled = new double[count];
        int[] boxes = new int[count];
        double left = 0;
        double top = 0;
        double right = 0;
        double bottom = 0;
        double area = 0;
        int placed = 0;
        for (int i = count - 1; i >= 0; i--)
        {
            LayoutRect rect = rects[i];
            if (!rect.IsEmpty)
            {
                left = placed == 0 ? rect.Left : Math.Min(left, rect.Left);
                top = placed == 0 ? rect.Top : Math.Min(top, rect.Top);
                right = placed == 0 ? rect.Right : Math.Max(right, rect.Right);
                bottom = placed == 0 ? rect.Bottom : Math.Max(bottom, rect.Bottom);
                area += rect.Area;
                placed++;
            }
            around[i] = new LayoutRect(left, top, right - left, bottom - top);
            filled[i] = area;
            boxes[i] = placed;
        }

        double whole = filled[0];
        if (whole <= 0)
        {
            return -1;
        }

        // The first index that qualifies gives the longest strip.
        for (int i = 1; i < count - 1; i++)
        {
            LayoutRect strip = around[i];
            LayoutRect first = rects[i];
            if (boxes[i] < 2 || first.IsEmpty || strip.IsEmpty || filled[i] > whole * StripShare)
            {
                continue;
            }

            // The children from here on must fill their box: that is the rectangle the layout had left for them.
            if (filled[i] < strip.Area * 0.98)
            {
                continue;
            }

            double thickness = Math.Min(strip.Width, strip.Height);
            double length = Math.Max(strip.Width, strip.Height);
            if (length < thickness * StripRatio)
            {
                continue;
            }

            // The strip's first box, measured across the strip and along it: a sliver runs along it, or is narrower than it.
            bool upright = strip.Height > strip.Width;
            double across = upright ? first.Width : first.Height;
            double along = upright ? first.Height : first.Width;
            if (along >= across * SliverRatio || across < thickness * 0.75)
            {
                return i;
            }
        }

        return -1;
    }
}
