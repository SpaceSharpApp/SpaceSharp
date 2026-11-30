namespace SpaceSharp.Services;

/// <summary>What the scan switcher in the path row needs to know about places: which saved scan is the open one, and which drives have none.</summary>
public static class ScanSwitch
{
    /// <summary>Whether two paths name the same scanned place, whatever their trailing separators.</summary>
    /// <param name="first">A root path, for example <c>C:\</c> or <c>C:\Projects</c>.</param>
    /// <param name="second">The path to compare it with.</param>
    /// <param name="ignoreCase">True where file names ignore case; null takes the answer from the operating system (true on Windows and macOS).</param>
    /// <returns>True when both name the same place.</returns>
    public static bool SamePlace(string first, string second, bool? ignoreCase = null)
    {
        bool fold = ignoreCase ?? !OperatingSystem.IsLinux();
        return string.Equals(Trimmed(first), Trimmed(second), fold ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    /// <summary>The drives that have no saved scan, in the order given.</summary>
    /// <param name="driveRoots">The roots of the drives that are ready now.</param>
    /// <param name="scannedRoots">The roots of the saved scans, drives and folders alike.</param>
    /// <param name="ignoreCase">As for <see cref="SamePlace"/>.</param>
    /// <returns>Every drive root that no saved scan was made of; a scan of a folder on a drive does not count as a scan of the drive.</returns>
    public static List<string> NotScanned(IEnumerable<string> driveRoots, IEnumerable<string> scannedRoots, bool? ignoreCase = null)
    {
        var scanned = scannedRoots.ToList();
        return driveRoots.Where(drive => !scanned.Any(root => SamePlace(drive, root, ignoreCase))).ToList();
    }

    /// <summary>A path without trailing separators; a bare root such as <c>/</c> stays as it is.</summary>
    private static string Trimmed(string path)
    {
        string trimmed = path.TrimEnd('\\', '/');
        return trimmed.Length == 0 ? path : trimmed;
    }
}
