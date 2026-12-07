using System.Globalization;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>An older scan that is still kept whole, so the scan on screen can be compared with it.</summary>
/// <param name="ScannedUtc">When the scan was made.</param>
/// <param name="Path">The scan file.</param>
public sealed record KeptScan(DateTime ScannedUtc, string Path);

/// <summary>The scans older than the last two, kept in a folder of their own beside the automatic saves. Each new scan pushes the
/// one before the previous into here, and the folder is thinned as it fills: the last two scans of each day for a week, then one
/// scan a week for eight weeks. A file is named after the save it came from and the time of its scan.</summary>
public static class ScanArchive
{
    /// <summary>The folder under the scans folder that holds the older scans.</summary>
    public const string FolderName = "older";
    /// <summary>For this many days every day keeps its last scans.</summary>
    public const int RecentDays = 7;
    /// <summary>How many scans a day keeps while it is recent.</summary>
    public const int PerRecentDay = 2;
    /// <summary>After the recent days, this many weeks keep one scan each.</summary>
    public const int Weeks = 8;

    private const string TimeFormat = "yyyyMMdd'T'HHmmss'Z'";

    /// <summary>The folder the older scans of a save are kept in.</summary>
    /// <param name="autoSavePath">The automatic save, as <see cref="ScanFile.AutoPathFor"/> names it.</param>
    /// <returns>The folder; it may not exist yet.</returns>
    public static string FolderFor(string autoSavePath) => Path.Combine(Path.GetDirectoryName(autoSavePath) ?? string.Empty, FolderName);

    /// <summary>Where an older scan of a save is kept.</summary>
    /// <param name="autoSavePath">The automatic save it was a copy of.</param>
    /// <param name="scannedUtc">When it was scanned.</param>
    /// <returns>The path, such as "older\C.20261206T080300Z.sharpmap" under the scans folder.</returns>
    public static string PathFor(string autoSavePath, DateTime scannedUtc) => Path.Combine(
        FolderFor(autoSavePath),
        Path.GetFileNameWithoutExtension(autoSavePath) + "." + scannedUtc.ToUniversalTime().ToString(TimeFormat, CultureInfo.InvariantCulture) + ScanFile.Extension);

    /// <summary>The scan time in an older scan's file name.</summary>
    /// <param name="path">A file in the older-scans folder.</param>
    /// <param name="autoSavePath">The automatic save it should belong to.</param>
    /// <returns>The time, to the second; null when the file belongs to another save or is not named as an older scan.</returns>
    public static DateTime? TimeOf(string path, string autoSavePath)
    {
        string name = Path.GetFileName(path);
        string start = Path.GetFileNameWithoutExtension(autoSavePath) + ".";
        if (!name.StartsWith(start, StringComparison.OrdinalIgnoreCase) || !name.EndsWith(ScanFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        string stamp = name[start.Length..^ScanFile.Extension.Length];

        return DateTime.TryParseExact(stamp, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime time)
            ? time
            : null;
    }

    /// <summary>The older scans kept for a save.</summary>
    /// <param name="autoSavePath">The automatic save.</param>
    /// <returns>The scans, newest first; empty when there are none or the folder cannot be read.</returns>
    public static List<KeptScan> For(string autoSavePath)
    {
        var kept = new List<KeptScan>();
        try
        {
            string folder = FolderFor(autoSavePath);
            if (Directory.Exists(folder))
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*" + ScanFile.Extension))
                {
                    if (TimeOf(file, autoSavePath) is { } time)
                    {
                        kept.Add(new KeptScan(time, file));
                    }
                }
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // An unreadable folder has no older scans to offer.
        }

        return kept.OrderByDescending(scan => scan.ScannedUtc).ToList();
    }

    /// <summary>Which scans to keep: the last two of each of the recent days, and after those the newest of each week for eight
    /// weeks. Days and weeks are counted back from now in whole 24-hour and 7-day steps.</summary>
    /// <param name="times">When each kept scan was made.</param>
    /// <param name="nowUtc">The moment to count back from.</param>
    /// <returns>The times to keep; every other scan can go.</returns>
    public static HashSet<DateTime> Choose(IEnumerable<DateTime> times, DateTime nowUtc)
    {
        var keep = new HashSet<DateTime>();
        var perDay = new Dictionary<int, int>();
        var weeksTaken = new HashSet<int>();
        foreach (DateTime time in times.OrderByDescending(time => time))
        {
            int day = (int)Math.Max(0, Math.Floor((nowUtc - time).TotalDays));
            if (day < RecentDays)
            {
                int taken = perDay.GetValueOrDefault(day);
                if (taken < PerRecentDay)
                {
                    perDay[day] = taken + 1;
                    keep.Add(time);
                }
                continue;
            }
            int week = (day - RecentDays) / 7;
            if (week < Weeks && weeksTaken.Add(week))
            {
                keep.Add(time);
            }
        }

        return keep;
    }

    /// <summary>Moves a scan file into the older scans of a save, then thins them. A file that cannot be moved is left where it
    /// was: keeping older scans is a convenience, and never a reason for a scan to fail.</summary>
    /// <param name="scanPath">The scan file to keep, usually the ".prev" copy that is about to be replaced.</param>
    /// <param name="autoSavePath">The automatic save it belongs to.</param>
    /// <param name="scannedUtc">When the scan in the file was made.</param>
    /// <param name="nowUtc">The moment to thin against.</param>
    public static void Keep(string scanPath, string autoSavePath, DateTime scannedUtc, DateTime nowUtc)
    {
        try
        {
            Directory.CreateDirectory(FolderFor(autoSavePath));
            File.Move(scanPath, PathFor(autoSavePath, scannedUtc), overwrite: true);
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // Left where it was.
        }
        Thin(autoSavePath, nowUtc);
    }

    /// <summary>Deletes the older scans of a save that <see cref="Choose"/> does not keep.</summary>
    /// <param name="autoSavePath">The automatic save.</param>
    /// <param name="nowUtc">The moment to count back from.</param>
    /// <returns>How many files were deleted.</returns>
    public static int Thin(string autoSavePath, DateTime nowUtc)
    {
        List<KeptScan> all = For(autoSavePath);
        HashSet<DateTime> keep = Choose(all.Select(scan => scan.ScannedUtc), nowUtc);

        return DeleteWhere(all, scan => !keep.Contains(scan.ScannedUtc)).Files;
    }

    /// <summary>Deletes every older scan of a save.</summary>
    /// <param name="autoSavePath">The automatic save.</param>
    /// <returns>How many files were deleted and how many bytes they took.</returns>
    public static (int Files, long Bytes) DeleteFor(string autoSavePath) => DeleteWhere(For(autoSavePath), _ => true);

    /// <summary>What the older scans of a save take on disk.</summary>
    /// <param name="autoSavePath">The automatic save.</param>
    /// <returns>The bytes together; 0 when there are none.</returns>
    public static long BytesFor(string autoSavePath) => For(autoSavePath).Sum(scan => Length(scan.Path));

    /// <summary>Deletes every older scan made before a moment, whichever save it belongs to, and those whose save is gone.</summary>
    /// <param name="scansFolder">The scans folder, which holds the automatic saves and the older-scans folder.</param>
    /// <param name="cutoffUtc">Scans made before this go; null deletes by missing save only.</param>
    /// <returns>How many files were deleted.</returns>
    public static int Prune(string scansFolder, DateTime? cutoffUtc)
    {
        int removed = 0;
        try
        {
            string folder = Path.Combine(scansFolder, FolderName);
            if (!Directory.Exists(folder))
            {
                return 0;
            }
            foreach (string file in Directory.EnumerateFiles(folder, "*" + ScanFile.Extension).ToList())
            {
                // The save's name is the file's name up to the time stamp.
                string name = Path.GetFileNameWithoutExtension(file);
                int dot = name.LastIndexOf('.');
                string autoSavePath = Path.Combine(scansFolder, (dot > 0 ? name[..dot] : name) + ScanFile.Extension);
                DateTime? time = TimeOf(file, autoSavePath);
                bool orphan = !File.Exists(autoSavePath);
                if (orphan || time is null || (cutoffUtc is { } cutoff && time < cutoff))
                {
                    File.Delete(file);
                    removed++;
                }
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // Left for the next prune.
        }

        return removed;
    }

    /// <summary>Deletes every older scan of every save.</summary>
    /// <param name="scansFolder">The scans folder.</param>
    /// <returns>How many files were deleted and how many bytes they took.</returns>
    public static (int Files, long Bytes) DeleteAll(string scansFolder)
    {
        var all = new List<KeptScan>();
        try
        {
            string folder = Path.Combine(scansFolder, FolderName);
            if (Directory.Exists(folder))
            {
                all.AddRange(Directory.EnumerateFiles(folder, "*" + ScanFile.Extension).Select(file => new KeptScan(default, file)));
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // Nothing to delete.
        }

        return DeleteWhere(all, _ => true);
    }

    /// <summary>Deletes the scans a test picks; a file in use is left and not counted.</summary>
    /// <param name="scans">The candidates.</param>
    /// <param name="goes">True for a scan to delete.</param>
    /// <returns>How many files were deleted and how many bytes they took.</returns>
    private static (int Files, long Bytes) DeleteWhere(IEnumerable<KeptScan> scans, Func<KeptScan, bool> goes)
    {
        int files = 0;
        long bytes = 0;
        foreach (KeptScan scan in scans.Where(goes).ToList())
        {
            long length = Length(scan.Path);
            try
            {
                File.Delete(scan.Path);
                files++;
                bytes += length;
            }
            catch (Exception ex) when (ex.IsFileSystemFailure())
            {
                // In use; left for the next time.
            }
        }

        return (files, bytes);
    }

    /// <summary>The size of a file, or 0 when it cannot be read.</summary>
    /// <param name="path">The file.</param>
    /// <returns>Its length in bytes.</returns>
    private static long Length(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            return 0;
        }
    }
}
