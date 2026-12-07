using System.Globalization;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>One scan in a drive's history: when it was made and how full the drive was.</summary>
/// <param name="ScannedUtc">When the scan finished.</param>
/// <param name="UsedBytes">The bytes the scan found, free space left out.</param>
/// <param name="FreeBytes">The free bytes then; 0 for a folder.</param>
/// <param name="Files">How many files the scan found.</param>
public readonly record struct ScanPoint(DateTime ScannedUtc, long UsedBytes, long FreeBytes, int Files);

/// <summary>How full a drive or folder was at each scan, kept as one small text file next to its automatic save. A full scan is
/// only kept for the last two scans; this keeps the one number per scan that a timeline needs, for as long as the saves are kept.</summary>
public static class ScanHistory
{
    /// <summary>The most scans a history keeps; the oldest are dropped first.</summary>
    public const int MostPoints = 500;
    /// <summary>The file extension of a history file.</summary>
    public const string Extension = ".history";

    /// <summary>Where the history of a drive or folder is kept.</summary>
    /// <param name="rootPath">The scanned drive root or folder.</param>
    /// <returns>The path next to the automatic save; the file may not exist yet.</returns>
    public static string PathFor(string rootPath) => Path.ChangeExtension(ScanFile.AutoPathFor(rootPath), Extension);

    /// <summary>Writes one scan as a line of text.</summary>
    /// <param name="point">The scan.</param>
    /// <returns>Four numbers separated by tabs: the time in ticks, the used bytes, the free bytes and the files.</returns>
    public static string Line(ScanPoint point) => string.Join(
        '\t',
        point.ScannedUtc.Ticks.ToString(CultureInfo.InvariantCulture),
        point.UsedBytes.ToString(CultureInfo.InvariantCulture),
        point.FreeBytes.ToString(CultureInfo.InvariantCulture),
        point.Files.ToString(CultureInfo.InvariantCulture));

    /// <summary>Reads a history from its lines; a line that cannot be read is skipped.</summary>
    /// <param name="lines">The file's lines.</param>
    /// <returns>The scans, oldest first, one per moment.</returns>
    public static List<ScanPoint> Parse(IEnumerable<string> lines)
    {
        var points = new List<ScanPoint>();
        foreach (string line in lines)
        {
            string[] parts = line.Split('\t');
            if (parts.Length >= 4
                && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks)
                && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks
                && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long used)
                && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long free)
                && int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out int files))
            {
                points = Merge(points, new ScanPoint(new DateTime(ticks, DateTimeKind.Utc), used, free, files));
            }
        }

        return points;
    }

    /// <summary>Adds a scan to a history: in its place by time, in place of a scan from the same second, with the oldest dropped
    /// when the history is full.</summary>
    /// <param name="points">The history, oldest first.</param>
    /// <param name="point">The scan to add.</param>
    /// <returns>A new list, oldest first.</returns>
    public static List<ScanPoint> Merge(IReadOnlyList<ScanPoint> points, ScanPoint point)
    {
        var merged = points
            .Where(existing => Math.Abs((existing.ScannedUtc - point.ScannedUtc).TotalSeconds) >= 1)
            .Append(point)
            .OrderBy(existing => existing.ScannedUtc)
            .ToList();
        if (merged.Count > MostPoints)
        {
            merged.RemoveRange(0, merged.Count - MostPoints);
        }

        return merged;
    }

    /// <summary>Reads a history file.</summary>
    /// <param name="path">The file, as <see cref="PathFor"/> names it.</param>
    /// <returns>The scans, oldest first; empty when there is no history or it cannot be read.</returns>
    public static List<ScanPoint> Load(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadLines(path)) : new List<ScanPoint>();
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            return new List<ScanPoint>();
        }
    }

    /// <summary>Adds scans to a history file and writes it back. A history that cannot be written is left as it was: it is a
    /// convenience, and never a reason for a scan to fail.</summary>
    /// <param name="path">The file, as <see cref="PathFor"/> names it.</param>
    /// <param name="points">The scans to add.</param>
    public static void Add(string path, params ScanPoint[] points)
    {
        try
        {
            List<ScanPoint> history = Load(path);
            foreach (ScanPoint point in points)
            {
                history = Merge(history, point);
            }
            if (Path.GetDirectoryName(path) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }
            File.WriteAllLines(path, history.Select(Line));
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // Left as it was.
        }
    }

    /// <summary>The lowest and highest used bytes of a history, widened a little so a line drawn between them does not touch the
    /// edges, and so a history that never changed still has a range.</summary>
    /// <param name="points">The history.</param>
    /// <returns>The range in bytes; 0 to 1 for an empty history.</returns>
    public static (long Low, long High) Range(IReadOnlyList<ScanPoint> points)
    {
        if (points.Count == 0)
        {
            return (0, 1);
        }
        long low = points.Min(point => point.UsedBytes);
        long high = points.Max(point => point.UsedBytes);
        long margin = Math.Max((high - low) / 8, Math.Max(1, high / 400));

        return (Math.Max(0, low - margin), high + margin);
    }

    /// <summary>Where each scan goes in a chart: across by time, up by how full the drive was.</summary>
    /// <param name="points">The history, oldest first.</param>
    /// <param name="width">The chart's width.</param>
    /// <param name="height">The chart's height.</param>
    /// <returns>One point per scan, in the chart's own coordinates with the top at 0; a single scan sits in the middle.</returns>
    public static List<(double X, double Y)> Plot(IReadOnlyList<ScanPoint> points, double width, double height)
    {
        var plotted = new List<(double X, double Y)>(points.Count);
        if (points.Count == 0)
        {
            return plotted;
        }
        (long low, long high) = Range(points);
        double span = (points[^1].ScannedUtc - points[0].ScannedUtc).TotalSeconds;
        foreach (ScanPoint point in points)
        {
            double across = span <= 0 ? 0.5 : (point.ScannedUtc - points[0].ScannedUtc).TotalSeconds / span;
            double up = (point.UsedBytes - low) / (double)(high - low);
            plotted.Add((across * width, (1 - up) * height));
        }

        return plotted;
    }

    /// <summary>How many days it takes to fill the free space at the pace the history shows.</summary>
    /// <param name="points">The history, oldest first.</param>
    /// <param name="freeBytes">The free space now.</param>
    /// <returns>The days, rounded up; null when the history covers less than a day, the drive did not grow, or nothing is free.</returns>
    public static int? DaysUntilFull(IReadOnlyList<ScanPoint> points, long freeBytes)
    {
        if (points.Count < 2 || freeBytes <= 0)
        {
            return null;
        }
        double days = (points[^1].ScannedUtc - points[0].ScannedUtc).TotalDays;
        long grown = points[^1].UsedBytes - points[0].UsedBytes;
        if (days < 1 || grown <= 0)
        {
            return null;
        }
        double left = freeBytes / (grown / days);

        return left > 36500 ? null : (int)Math.Ceiling(left);
    }
}
