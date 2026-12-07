using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

public class ScanArchiveTests
{
    private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    private static string NewFolder() => Path.Combine(Path.GetTempPath(), "spacesharp-older-" + Guid.NewGuid().ToString("N"));

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Puts an empty file where an older scan of a save would be kept.</summary>
    private static void Plant(string autoSavePath, DateTime scannedUtc)
    {
        Directory.CreateDirectory(ScanArchive.FolderFor(autoSavePath));
        File.WriteAllBytes(ScanArchive.PathFor(autoSavePath, scannedUtc), new byte[10]);
    }

    [Fact]
    public void AnOlderScanIsNamedAfterItsSaveAndItsTime()
    {
        string save = Path.Combine("scans", "C" + ScanFile.Extension);
        var time = new DateTime(2026, 12, 6, 8, 3, 0, DateTimeKind.Utc);
        string path = ScanArchive.PathFor(save, time);

        Assert.Equal("C.20261206T080300Z" + ScanFile.Extension, Path.GetFileName(path));
        Assert.Equal(ScanArchive.FolderName, Path.GetFileName(Path.GetDirectoryName(path)));
        Assert.Equal(time, ScanArchive.TimeOf(path, save));
    }

    [Fact]
    public void AFileOfAnotherSaveOrWithoutATimeIsNotAnOlderScan()
    {
        string save = Path.Combine("scans", "C" + ScanFile.Extension);
        Assert.Null(ScanArchive.TimeOf(ScanArchive.PathFor(Path.Combine("scans", "D" + ScanFile.Extension), Now), save));
        Assert.Null(ScanArchive.TimeOf(Path.Combine("scans", "older", "C.notatime" + ScanFile.Extension), save));
        Assert.Null(ScanArchive.TimeOf(Path.Combine("scans", "older", "C.20261206T080300Z.txt"), save));
    }

    [Fact]
    public void ARecentDayKeepsItsLastTwoScans()
    {
        DateTime[] today = { Now.AddHours(-1), Now.AddHours(-2), Now.AddHours(-3), Now.AddHours(-4) };
        HashSet<DateTime> keep = ScanArchive.Choose(today, Now);
        Assert.Equal(new[] { Now.AddHours(-2), Now.AddHours(-1) }, keep.OrderBy(time => time));
    }

    [Fact]
    public void AfterAWeekEachWeekKeepsItsNewestScan()
    {
        // Days 8, 9 and 10 back share the first week after the recent days; day 15 is in the next.
        DateTime[] times = { Now.AddDays(-8), Now.AddDays(-9), Now.AddDays(-10), Now.AddDays(-15) };
        HashSet<DateTime> keep = ScanArchive.Choose(times, Now);
        Assert.Equal(new[] { Now.AddDays(-15), Now.AddDays(-8) }, keep.OrderBy(time => time));
    }

    [Fact]
    public void NothingIsKeptPastTheLastWeek()
    {
        int last = ScanArchive.RecentDays + ScanArchive.Weeks * 7;
        HashSet<DateTime> keep = ScanArchive.Choose(new[] { Now.AddDays(-(last - 1)), Now.AddDays(-last), Now.AddDays(-400) }, Now);
        Assert.Equal(new[] { Now.AddDays(-(last - 1)) }, keep);
    }

    [Fact]
    public void ADriveScannedManyTimesADayNeverKeepsMoreThanItsLimit()
    {
        var times = new List<DateTime>();
        for (int hour = 0; hour < 24 * 120; hour += 3)
        {
            times.Add(Now.AddHours(-hour));
        }
        Assert.True(ScanArchive.Choose(times, Now).Count <= ScanArchive.RecentDays * ScanArchive.PerRecentDay + ScanArchive.Weeks);
    }

    [Fact]
    public void KeepingAScanMovesItInAndThinsTheRest()
    {
        string folder = NewFolder();
        try
        {
            string save = Path.Combine(folder, "C" + ScanFile.Extension);
            Directory.CreateDirectory(folder);
            Plant(save, Now.AddHours(-2));
            Plant(save, Now.AddHours(-3));
            Plant(save, Now.AddDays(-200));
            string previous = Path.Combine(folder, "C.prev" + ScanFile.Extension);
            File.WriteAllBytes(previous, new byte[10]);

            ScanArchive.Keep(previous, save, Now.AddHours(-1), Now);

            Assert.False(File.Exists(previous));
            Assert.Equal(new[] { Now.AddHours(-1), Now.AddHours(-2) }, ScanArchive.For(save).Select(scan => scan.ScannedUtc));
            Assert.Equal(20, ScanArchive.BytesFor(save));
        }
        finally
        {
            Remove(folder);
        }
    }

    [Fact]
    public void OlderScansGoWithTheirSaveOrPastTheCutoff()
    {
        string folder = NewFolder();
        try
        {
            Directory.CreateDirectory(folder);
            string kept = Path.Combine(folder, "C" + ScanFile.Extension);
            string gone = Path.Combine(folder, "D" + ScanFile.Extension);
            File.WriteAllBytes(kept, new byte[10]);
            Plant(kept, Now.AddDays(-1));
            Plant(kept, Now.AddDays(-40));
            Plant(gone, Now.AddDays(-1));

            Assert.Equal(2, ScanArchive.Prune(folder, Now.AddDays(-30)));
            Assert.Equal(new[] { Now.AddDays(-1) }, ScanArchive.For(kept).Select(scan => scan.ScannedUtc));
            Assert.Empty(ScanArchive.For(gone));
        }
        finally
        {
            Remove(folder);
        }
    }

    [Fact]
    public void DeletingEverythingCountsWhatWent()
    {
        string folder = NewFolder();
        try
        {
            string save = Path.Combine(folder, "C" + ScanFile.Extension);
            Plant(save, Now.AddDays(-1));
            Plant(save, Now.AddDays(-2));

            Assert.Equal((2, 20L), ScanArchive.DeleteAll(folder));
            Assert.Empty(ScanArchive.For(save));
            Assert.Equal((0, 0L), ScanArchive.DeleteFor(save));
        }
        finally
        {
            Remove(folder);
        }
    }

    /// <summary>A scan file in memory with one folder of small files, enough of them to pass a progress report.</summary>
    private static MemoryStream ScanOf(int files)
    {
        var root = new FsNode(@"X:\", NodeKind.Directory, null);
        for (int i = 0; i < files; i++)
        {
            root.Children.Add(new FsNode("file_" + i, NodeKind.File, root) { Size = 10, Allocated = 4096, FileCount = 1 });
        }
        root.FinishDirectory();
        var stream = new MemoryStream();
        ScanFile.Write(root, stream, Now, "folder walk");
        stream.Position = 0;

        return stream;
    }

    [Fact]
    public void ReadingAScanSaysHowFarItIsAndEndsOnTheWholeCount()
    {
        using MemoryStream stream = ScanOf(10000);
        var reports = new List<int>();
        (FsNode read, ScanFileInfo info) = ScanFile.Read(stream, "memory", onFiles: reports.Add);

        Assert.Equal(new[] { 4096, 8192, 10000 }, reports);
        Assert.Equal(10000, read.FileCount);
        Assert.Equal(10000, info.FileCount);
    }

    [Fact]
    public void ACancelledReadStopsAtTheNextReport()
    {
        using MemoryStream stream = ScanOf(10000);
        using var cancel = new CancellationTokenSource();
        var reports = new List<int>();
        cancel.Cancel();

        Assert.Throws<OperationCanceledException>(() => ScanFile.Read(stream, "memory", onFiles: reports.Add, cancel: cancel.Token));
        Assert.Empty(reports);
    }

    [Fact]
    public void AScanTooSmallToReportStillReadsWithACancelledToken()
    {
        using MemoryStream stream = ScanOf(100);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        (FsNode read, ScanFileInfo _) = ScanFile.Read(stream, "memory", cancel: cancel.Token);
        Assert.Equal(100, read.FileCount);
    }
}
