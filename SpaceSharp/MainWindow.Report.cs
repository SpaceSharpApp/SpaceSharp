using System.IO;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>The drive report: what it is built from in the open scan, and opening its window.</summary>
public partial class MainWindow
{
    /// <summary>Opens the Drive report window on the open scan. The report is about the whole scan, whatever folder the map is zoomed in on.</summary>
    /// <returns>A task that ends when the window has closed; at once without a scan or while one is running.</returns>
    private async Task OpenReportAsync()
    {
        // Not during a scan: the report reads the whole tree, which is still being built.
        if (_root is null || _scanCts is not null)
        {
            return;
        }

        FsNode root = _root;
        string rootPath = root.FullPath;
        (long Total, long Free, string Format)? space = DriveSpace(rootPath);
        ReportDrive? drive = space is null ? null : new ReportDrive(VolumeLabel(rootPath), space.Value.Total, space.Value.Free, space.Value.Format);
        var source = new ReportSource(
            root,
            Treemap.SizeMode,
            _scanTimeUtc == default ? DateTime.UtcNow : _scanTimeUtc,
            DateTime.UtcNow,
            CurrentSignature(),
            drive,
            _comparison,
            _baselineInfo?.ScannedUtc,
            Notes.Under(rootPath));
        await new ReportWindow(this, source, DisplayName(rootPath)).ShowModal(this);
    }

    /// <summary>The volume label of the drive a path is on. The pretend PC answers in mock mode.</summary>
    /// <param name="path">Any path; only its root is used.</param>
    /// <returns>The label; null when the drive has none or cannot be read.</returns>
    private string? VolumeLabel(string path)
    {
        string drivePath = Path.GetPathRoot(path) ?? path;
        if (_mock)
        {
            return MockSystem.Drives.FirstOrDefault(drive => string.Equals(drive.Root, drivePath, StringComparison.OrdinalIgnoreCase))?.Label;
        }

        try
        {
            var drive = new DriveInfo(drivePath);
            return drive.IsReady && !string.IsNullOrWhiteSpace(drive.VolumeLabel) ? drive.VolumeLabel : null;
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is ArgumentException)
        {
            // A drive that cannot be read is simply named by its letter.
            return null;
        }
    }
}
