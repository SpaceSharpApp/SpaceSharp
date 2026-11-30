namespace SpaceSharp.Services;

/// <summary>Tells the small partitions the system keeps for itself (System Reserved, EFI, Recovery) from drives a person stores files on.</summary>
/// <remarks>Such a partition sometimes has a drive letter. It holds boot or recovery files that must stay as they are, so it is not
/// offered for scanning; a folder scan can still be pointed at it by hand.</remarks>
public static class SystemVolumes
{
    private const long Gigabyte = 1024L * 1024 * 1024;
    /// <summary>A fixed drive smaller than this is a system partition whatever it is called; no one stores files on a 500 MB disk.</summary>
    private const long AlwaysReservedBelow = Gigabyte;
    /// <summary>Recovery partitions grow past a gigabyte, so a telling label counts up to this size.</summary>
    private const long ReservedByLabelBelow = 4 * Gigabyte;

    /// <summary>The labels Windows and PC makers give these partitions, compared without case.</summary>
    private static readonly string[] ReservedLabels =
    [
        "System Reserved", "Recovery", "EFI", "ESP", "SYSTEM", "EFI System Partition", "WinRE", "WINRE_DRV", "Windows RE tools", "DIAGS"
    ];

    /// <summary>Whether a drive is a partition the system keeps for itself.</summary>
    /// <param name="label">The volume label, possibly null or blank.</param>
    /// <param name="totalBytes">The drive's size in bytes.</param>
    /// <param name="isFixed">True for an internal disk; a removable or network drive is never reserved, however small.</param>
    /// <returns>True for a fixed drive under 1 GB, and for a fixed drive under 4 GB whose label is one of the known ones.</returns>
    public static bool IsReserved(string? label, long totalBytes, bool isFixed)
    {
        if (!isFixed)
        {
            return false;
        }
        if (totalBytes < AlwaysReservedBelow)
        {
            return true;
        }
        string trimmed = label?.Trim() ?? string.Empty;
        return totalBytes < ReservedByLabelBelow && ReservedLabels.Any(known => string.Equals(known, trimmed, StringComparison.OrdinalIgnoreCase));
    }
}
