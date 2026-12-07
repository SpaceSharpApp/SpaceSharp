using SpaceSharp.Models;

namespace SpaceSharp.Services;

/// <summary>How a scan's bytes are spread over file sizes and over file ages: the two small charts in the filter drawer, which
/// show where the data sits before anything is filtered.</summary>
/// <param name="BySize">The bytes in files of each size class, smallest class first; one more entry than <see cref="FileSpreads.SizeEdges"/>.</param>
/// <param name="ByAge">The bytes in files of each age class, most recently changed first; one more entry than <see cref="FileSpreads.AgeEdges"/>.</param>
public sealed record FileSpread(long[] BySize, long[] ByAge);

/// <summary>Works out a <see cref="FileSpread"/>, and translates between the filter's bounds and the places of the two handles
/// under each chart.</summary>
/// <remarks>A chart has one bar per class and one edge between two neighbors. A handle stands on a place: 0 is the chart's left
/// end, 1 the first edge, and so on to the right end. The low handle at 0 and the high handle at the right end mean no bound.</remarks>
public static class FileSpreads
{
    /// <summary>How many files are looked at between two checks for a cancel.</summary>
    private const int CheckEvery = 4096;

    /// <summary>The sizes, in bytes, where one size class ends and the next begins: 1 KB to 100 GB in steps of ten.</summary>
    public static IReadOnlyList<long> SizeEdges { get; } = new long[]
    {
        1L << 10, 10L << 10, 100L << 10, 1L << 20, 10L << 20, 100L << 20, 1L << 30, 10L << 30, 100L << 30
    };

    /// <summary>The ages, in days, where one age class ends and the next begins: one, three and six months, then one, two and five years.</summary>
    public static IReadOnlyList<int> AgeEdges { get; } = new[] { 30, 90, 180, 365, 730, 1825 };

    /// <summary>Adds up a scan's files by size class and by age class.</summary>
    /// <param name="root">The scan's root.</param>
    /// <param name="measure">The size a file is classed and counted by.</param>
    /// <param name="nowUtc">The moment ages are counted back from.</param>
    /// <param name="cancel">Stops the walk; the result is then null.</param>
    /// <returns>The spread; null when the walk was stopped. A file with no known date is left out of the ages.</returns>
    public static FileSpread? Compute(FsNode root, SizeMeasure measure, DateTime nowUtc, CancellationToken cancel = default)
    {
        long[] bySize = new long[SizeEdges.Count + 1];
        long[] byAge = new long[AgeEdges.Count + 1];
        int seen = 0;
        var stack = new Stack<FsNode>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            FsNode node = stack.Pop();
            if (node.IsDirectory)
            {
                foreach (FsNode child in node.Children)
                {
                    stack.Push(child);
                }
                continue;
            }
            if (!node.IsReal)
            {
                continue;
            }
            if (++seen % CheckEvery == 0 && cancel.IsCancellationRequested)
            {
                return null;
            }

            long bytes = node.SizeFor(measure);
            bySize[Class(SizeEdges, bytes)] += bytes;
            if (node.LastWriteUtc != default)
            {
                double days = Math.Max(0, (nowUtc - node.LastWriteUtc).TotalDays);
                byAge[Class(AgeEdges, days)] += bytes;
            }
        }

        return new FileSpread(bySize, byAge);
    }

    /// <summary>The class a value falls in: the number of edges at or below it.</summary>
    /// <typeparam name="T">The edges' type.</typeparam>
    /// <param name="edges">The edges, rising.</param>
    /// <param name="value">The value, as a number.</param>
    /// <returns>0 for a value below the first edge, up to the edge count for one at or above the last.</returns>
    public static int Class<T>(IReadOnlyList<T> edges, double value)
        where T : IConvertible
    {
        int index = 0;
        while (index < edges.Count && value >= edges[index].ToDouble(null))
        {
            index++;
        }

        return index;
    }

    /// <summary>Where the two handles stand for a pair of bounds.</summary>
    /// <typeparam name="T">The edges' type.</typeparam>
    /// <param name="edges">The edges, rising.</param>
    /// <param name="atLeast">The lower bound; null for none.</param>
    /// <param name="below">The upper bound; null for none.</param>
    /// <returns>The low and high handle's places. A bound that is not on an edge puts its handle on the edge that keeps the
    /// whole class the bound falls in, and the high handle is always at least one class right of the low one.</returns>
    public static (int Low, int High) Places<T>(IReadOnlyList<T> edges, double? atLeast, double? below)
        where T : IConvertible
    {
        int low = atLeast is { } least ? Class(edges, least) : 0;
        int high = edges.Count + 1;
        if (below is { } most)
        {
            // The first edge at or above the bound: on an edge the selection ends there, inside a class it keeps that class.
            high = 1;
            while (high <= edges.Count && edges[high - 1].ToDouble(null) < most)
            {
                high++;
            }
        }
        low = Math.Clamp(low, 0, edges.Count);
        high = Math.Clamp(high, low + 1, edges.Count + 1);

        return (low, high);
    }

    /// <summary>The bounds a pair of handle places stands for.</summary>
    /// <typeparam name="T">The edges' type.</typeparam>
    /// <param name="edges">The edges, rising.</param>
    /// <param name="low">The low handle's place.</param>
    /// <param name="high">The high handle's place.</param>
    /// <returns>The edge under each handle; null for the low handle at the left end and for the high handle at the right end.</returns>
    public static (T? AtLeast, T? Below) Bounds<T>(IReadOnlyList<T> edges, int low, int high)
        where T : struct, IConvertible
    {
        T? atLeast = low >= 1 && low <= edges.Count ? edges[low - 1] : null;
        T? below = high >= 1 && high <= edges.Count ? edges[high - 1] : null;

        return (atLeast, below);
    }
}
