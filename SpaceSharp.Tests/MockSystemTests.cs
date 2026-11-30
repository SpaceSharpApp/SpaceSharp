using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The pretend PC behind <c>--mock</c>: its sample drive, its drives, recent scans and achievements, and the neutral settings it runs with.</summary>
public class MockSystemTests
{
    [Fact]
    public void TheSampleDriveIsTheSameEveryTime()
    {
        static List<(string Path, long Size, long? Then)> Listing() =>
            MockSystem.Build().Root.DescendantFiles().Select(file => (file.FullPath, file.Size, file.BaselineSize)).OrderBy(file => file.FullPath, StringComparer.Ordinal).ToList();

        List<(string Path, long Size, long? Then)> first = Listing();

        Assert.Equal(first, Listing());   // every file, its size and its size yesterday; the dates follow the clock and are left out
        Assert.True(first.Count > 2000, $"only {first.Count} files");
    }

    [Fact]
    public void TheSampleDriveLooksLikeAWindowsSystemDrive()
    {
        FsNode root = MockSystem.Build().Root;

        Assert.Contains(root.Children, child => child.Name == "Windows" && child.IsDirectory);
        Assert.Contains(root.Children, child => child.Name == "Users" && child.IsDirectory);
        Assert.Contains(root.Children, child => child.Name == "pagefile.sys" && child.Size == 16L * 1024 * 1024 * 1024);
    }

    [Fact]
    public void RootHasFreeSpaceAndTheInfoDescribesIt()
    {
        (FsNode? root, ScanFileInfo? info, ScanFileInfo? baseline, ScanComparison _) = MockSystem.Build(@"C:\");
        Assert.NotNull(root.FreeSpaceNode);
        Assert.Equal(root.FreeBytes, info.FreeBytes);
        Assert.Equal(@"C:\", info.RootPath);
        Assert.Equal(root.FileCount, info.FileCount);
        Assert.True(baseline.ScannedUtc < info.ScannedUtc);
    }

    [Fact]
    public void EveryNodeIsMarkedAgainstYesterday()
    {
        (FsNode? root, ScanFileInfo _, ScanFileInfo _, ScanComparison? comparison) = MockSystem.Build();
        var files = root.DescendantFiles().ToList();
        Assert.All(files, f => Assert.True(f.HasBaseline));
        Assert.Contains(files, f => f.BaselineSize is null);                    // new
        Assert.Contains(files, f => f.BaselineSize is { } b && b < f.Size);     // grew
        Assert.Contains(files, f => f.BaselineSize is { } b && b > f.Size);     // shrank
        Assert.Contains(files, f => f.BaselineSize == f.Size);                  // unchanged
        Assert.True(comparison.GoneFiles > 0);                                  // gone
        // a folder's baseline is its files then plus what has gone from it since
        FsNode windows = root.Children.First(c => c.Name == "Windows");
        long goneInside = windows.DescendantDirectories().Sum(d => comparison.GoneIn(d).Sum(g => g.Size));
        Assert.True(goneInside > 0);
        Assert.Equal(windows.DescendantFiles().Sum(f => f.BaselineSize ?? 0) + goneInside, windows.BaselineSize);
    }

    [Fact]
    public void ChildrenAreSortedLargestFirst()
    {
        FsNode root = MockSystem.Build().Root;
        List<long> sizes = root.Children.Where(child => child.IsReal).Select(child => child.Size).ToList();

        Assert.True(sizes.Count > 5, $"only {sizes.Count} items at the top");
        Assert.Equal(sizes.OrderByDescending(size => size), sizes);
    }

    [Fact]
    public void EveryFileIsDatedWithinTheLastFiveYears()
    {
        DateTime now = DateTime.UtcNow;
        List<FsNode> files = MockSystem.Build().Root.DescendantFiles().ToList();

        Assert.NotEmpty(files);
        Assert.All(files, file => Assert.True(file.LastWriteUtc > now.AddYears(-5) && file.LastWriteUtc <= now.AddMinutes(1), $"{file.FullPath} is dated {file.LastWriteUtc:u}"));
    }

    private const long Gigabyte = 1024L * 1024 * 1024;

    /// <summary>Every place the pretend PC can show a map of: its five drives and the one folder it has a saved scan of.</summary>
    public static TheoryData<string> Places()
    {
        var places = new TheoryData<string>();
        foreach (MockSystem.Drive drive in MockSystem.Drives)
        {
            places.Add(drive.Root);
        }
        places.Add(MockSystem.ProjectsFolder);
        return places;
    }

    [Fact]
    public void EveryDriveHasAMapOfItsOwn()
    {
        // Two tabs showing the same folders would give the pretend PC away, so no two places share their top level.
        var topLevels = MockSystem.Drives.Select(drive => drive.Root).Append(MockSystem.ProjectsFolder)
            .Select(place => string.Join("|", MockSystem.Build(place).Root.Children.Where(child => child.IsReal).Select(child => child.Name).OrderBy(name => name, StringComparer.Ordinal)))
            .ToList();

        Assert.Equal(6, topLevels.Count);
        Assert.Equal(topLevels.Count, topLevels.Distinct().Count());
    }

    [Theory]
    [InlineData(@"D:\", "Media")]
    [InlineData(@"E:\", "Library")]
    [InlineData(@"F:\", "System Images")]
    [InlineData(@"G:\", "Install Media")]
    [InlineData(MockSystem.ProjectsFolder, "Datasets")]
    public void EachPlaceHoldsWhatItsNamePromises(string place, string folder)
    {
        FsNode root = MockSystem.Build(place).Root;

        Assert.Equal(place, root.FullPath);
        Assert.Contains(root.Children, child => child.IsDirectory && child.Name == folder && child.Size > 0);
        Assert.DoesNotContain(root.Children, child => child.Name == "Windows");   // only the system drive has one
    }

    [Fact]
    public void ADrivesMapComesToWhatTheDriveListSaysIsInUse()
    {
        // The side panel shows the drive's figures and the map sums the tree; they must not disagree by more than a rounding.
        Assert.All(MockSystem.Drives, drive =>
        {
            ScanFileInfo info = MockSystem.Build(drive.Root).Info;

            Assert.InRange(info.Bytes, drive.Used - Gigabyte / 100, drive.Used + Gigabyte / 100);
            Assert.Equal(drive.Total - info.Bytes, info.FreeBytes);
        });
    }

    [Fact]
    public void TheFolderScanHasNoFreeSpaceAndComesToItsSavedSize()
    {
        (FsNode root, ScanFileInfo info, ScanFileInfo _, ScanComparison _) = MockSystem.Build(MockSystem.ProjectsFolder);
        MockSystem.RecentScan saved = MockSystem.RecentScans().Single(scan => !scan.IsDrive);

        Assert.Null(root.FreeSpaceNode);
        Assert.Equal(0, info.FreeBytes);
        Assert.Equal(MockSystem.ProjectsFolder, saved.Info.RootPath);
        Assert.InRange(info.Bytes, saved.Info.Bytes - Gigabyte / 100, saved.Info.Bytes + Gigabyte / 100);
    }

    [Theory]
    [InlineData(@"C:\", "MFT, links once")]
    [InlineData(@"D:\", "MFT, links once")]
    [InlineData(@"E:\", "MFT, links once")]
    [InlineData(@"F:\", "folder walk, links once")]          // exFAT has no file table
    [InlineData(@"G:\", "folder walk, links once")]          // nor has FAT32
    [InlineData(MockSystem.ProjectsFolder, "folder walk, links once")]   // a folder is always walked
    public void OnlyAnNtfsDriveWasReadFromItsFileTable(string place, string method)
    {
        Assert.Equal(method, MockSystem.Build(place).Info.Method);
    }

    [Fact]
    public void NoFileOnTheFat32StickReachesFourGigabytes()
    {
        MockSystem.Drive stick = MockSystem.Drives.Single(drive => drive.Format == "FAT32");
        long largest = MockSystem.Build(stick.Root).Root.DescendantFiles().Max(file => file.Size);

        Assert.InRange(largest, Gigabyte, 4 * Gigabyte - 1);   // big enough to be seen on the map, small enough to exist on FAT32
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void EveryPlaceHasEveryKindOfChangeSinceYesterday(string place)
    {
        (FsNode root, ScanFileInfo _, ScanFileInfo _, ScanComparison comparison) = MockSystem.Build(place);
        var files = root.DescendantFiles().ToList();

        Assert.True(files.Count > 300, $"only {files.Count} files");
        Assert.All(files, file => Assert.True(file.HasBaseline));
        Assert.Contains(files, file => file.BaselineSize is null);
        Assert.Contains(files, file => file.BaselineSize is { } before && before < file.Size);
        Assert.Contains(files, file => file.BaselineSize is { } before && before > file.Size);
        Assert.Contains(files, file => file.BaselineSize == file.Size);
        Assert.True(comparison.GoneFiles > 0, "nothing is gone");
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void EveryPlaceIsTheSameEveryTime(string place)
    {
        List<(string, long)> Listing() => MockSystem.Build(place).Root.DescendantFiles().Select(file => (file.FullPath, file.Size)).OrderBy(file => file.FullPath, StringComparer.Ordinal).ToList();

        Assert.Equal(Listing(), Listing());
    }

    [Fact]
    public void ASavedScanSaysTheFileCountItsMapWillShow()
    {
        Assert.All(MockSystem.RecentScans(), scan => Assert.Equal(MockSystem.Build(scan.Info.RootPath).Root.FileCount, scan.Info.FileCount));
    }

    [Fact]
    public void TwoDrivesHaveNoSavedScan()
    {
        // The scan switcher lists these under "Not scanned yet"; with a saved scan for every drive that heading would never be seen.
        var saved = MockSystem.RecentScans().Select(scan => scan.Info.RootPath).ToList();

        Assert.Equal(new[] { @"D:\", @"G:\" }, MockSystem.Drives.Select(drive => drive.Root).Where(root => !saved.Contains(root)));
    }

    [Fact]
    public void TheDrivesAreTheMockupsFive()
    {
        Assert.Equal(5, MockSystem.Drives.Count);
        Assert.Equal(@"C:\", MockSystem.Drives[0].Root);
        Assert.All(MockSystem.Drives, d => Assert.True(d.Used < d.Total));
    }

    [Fact]
    public void RecentScansAreNewestFirstWithADriveAndAFolder()
    {
        IReadOnlyList<MockSystem.RecentScan> recent = MockSystem.RecentScans();
        List<DateTime> scanned = recent.Select(scan => scan.Info.ScannedUtc).ToList();

        Assert.True(recent.Count > 1, $"only {recent.Count} recent scans");
        Assert.Equal(scanned.OrderByDescending(when => when), scanned);
        Assert.Equal(scanned.Count, scanned.Distinct().Count());
        Assert.True(recent[0].IsDrive);
        Assert.Contains(recent, scan => !scan.IsDrive && scan.Info.FileCount > 0);
        Assert.All(recent.Where(scan => scan.IsDrive), scan => Assert.True(scan.Total > scan.Free));
    }

    [Fact]
    public void TheMockAchievementsShowAFewUnlocksAndNoneOfTheRareOnes()
    {
        Achievements store = MockSystem.Achievements();

        Assert.Equal(4, store.UnlockedAt.Count);
        Assert.True(store.IsUnlocked(Achievement.Speedrun));
        Assert.False(store.IsUnlocked(Achievement.Collector));
        Assert.False(store.IsUnlocked(Achievement.MirrorMirror));
    }

    [Fact]
    public void UnlockingInTheMockStoreLeavesTheRealFileAlone()
    {
        // The real store is %LocalAppData%\SpaceSharp\achievements.json; a run with --mock must never write it.
        string real = Achievements.DefaultPath;
        (bool Exists, DateTime Written) before = (File.Exists(real), File.Exists(real) ? File.GetLastWriteTimeUtc(real) : default);
        Achievements store = MockSystem.Achievements();
        var raised = new List<Achievement>();
        store.Unlocked += raised.Add;

        store.Unlock(Achievement.Whale);
        store.Bump("scans:C:\\");

        Assert.Equal(new[] { Achievement.Whale }, raised);
        Assert.True(store.IsUnlocked(Achievement.Whale));
        Assert.Equal(before, (File.Exists(real), File.Exists(real) ? File.GetLastWriteTimeUtc(real) : default));
    }

    [Fact]
    public void ThePretendPcHasNoSettingsOfItsOwner()
    {
        var settings = new AppSettings { TextScale = 150, ReadingFont = "Atkinson", ReduceMotion = true, HighContrast = true, ColorVision = "Tritan", SupporterKey = "SSUP1.x.y" };

        MockSystem.UseNeutralSettings(settings);

        Assert.Equal(100, settings.TextScale);
        Assert.Equal("Default", settings.ReadingFont);
        Assert.False(settings.ReduceMotion);
        Assert.False(settings.HighContrast);
        Assert.Equal("Off", settings.ColorVision);
        Assert.Null(settings.SupporterKey);
    }
}
