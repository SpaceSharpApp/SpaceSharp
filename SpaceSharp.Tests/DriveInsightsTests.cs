using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The Insights figures: bytes by type and by month, what is safe to clear, what clearing would free, and whether the drive has changed since the scan.</summary>
public class DriveInsightsTests
{
    private static readonly DateTime Now = new(2026, 10, 8, 12, 0, 0, DateTimeKind.Utc);
    private const long GB = 1L << 30;

    /// <summary>A small C:\ with cleanup targets.</summary>
    private static FsNode Drive()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode old = TestTree.Dir("Windows.old", root);
        TestTree.File(old, "ntoskrnl.exe", 2 * GB, modified: Now.AddMonths(-3));
        TestTree.File(root, "hiberfil.sys", 12 * GB, modified: Now);
        FsNode users = TestTree.Dir("Users", root);
        FsNode me = TestTree.Dir("adria", users);
        FsNode downloads = TestTree.Dir("Downloads", me);
        TestTree.File(downloads, "old-setup.exe", 1 * GB, modified: Now.AddYears(-2));
        TestTree.File(downloads, "fresh.zip", 1 * GB, modified: Now.AddDays(-3));
        FsNode appData = TestTree.Dir("AppData", me);
        FsNode local = TestTree.Dir("Local", appData);
        FsNode temp = TestTree.Dir("Temp", local);
        TestTree.File(temp, "junk.tmp", 500L << 20, modified: Now.AddMonths(-1));
        FsNode small = TestTree.Dir("npm-cache", local);
        TestTree.File(small, "tiny.json", 10 << 20, modified: Now); // under MinSuggestionBytes
        FsNode pics = TestTree.Dir("Pictures", me);
        TestTree.File(pics, "a.jpg", 3 * GB, modified: Now.AddYears(-4));
        TestTree.File(pics, "b.mp4", 5 * GB, modified: Now.AddMonths(-13));
        return TestTree.Finish(root);
    }

    [Fact]
    public void ByTypeSumsEachCategoryLargestFirst()
    {
        List<TypeShare> shares = DriveInsights.ByType(Drive(), SizeMeasure.FileSize);
        TypeShare system = shares[0];
        Assert.Equal(FileCategory.System, system.Category);
        Assert.Equal(12 * GB, system.Bytes);
        Assert.Equal("hiberfil.sys", system.Largest!.Name);
        TypeShare programs = shares.Single(s => s.Category == FileCategory.Programs);
        Assert.Equal(3 * GB, programs.Bytes);
        Assert.Equal(2, programs.Files);
        Assert.Equal("ntoskrnl.exe", programs.Largest!.Name);
        Assert.Equal(new[] { ".exe" }, programs.Extensions.Select(e => e.Extension));
        TypeShare video = shares.Single(s => s.Category == FileCategory.Video);
        Assert.Equal(5 * GB, video.Bytes);
        Assert.Equal("b.mp4", video.Largest!.Name);
        Assert.Equal(500L << 20, shares.Single(s => s.Category == FileCategory.Other).Bytes);
        Assert.True(shares.SequenceEqual(shares.OrderByDescending(s => s.Bytes)));
    }

    [Fact]
    public void ByTypeLeavesOutFilesOfNoBytes()
    {
        FsNode root = TestTree.Dir(@"C:\");
        TestTree.File(root, "photo.jpg", 500);
        TestTree.File(root, "empty.jpg", 0);
        TestTree.File(root, "empty.mp3", 0);
        TestTree.Finish(root);

        TypeShare images = Assert.Single(DriveInsights.ByType(root, SizeMeasure.FileSize));   // nothing for Audio: its one file is empty

        Assert.Equal(FileCategory.Images, images.Category);
        Assert.Equal(1, images.Files);
        Assert.Equal(500, images.Bytes);
    }

    [Fact]
    public void FilesOfTypeIncludesTheFoldersAboveThem()
    {
        FsNode root = Drive();
        HashSet<FsNode> set = DriveInsights.FilesOfType(root, FileCategory.Images);
        Assert.Contains(set, n => n.Name == "a.jpg");
        Assert.Contains(set, n => n.Name == "Pictures");
        Assert.Contains(root, set);
        Assert.DoesNotContain(set, n => n.Name == "b.mp4");
    }

    [Fact]
    public void ByMonthPlacesFilesAndFoldsOlderOnesIntoTheFirstBar()
    {
        List<MonthBucket> buckets = DriveInsights.ByMonth(Drive(), SizeMeasure.FileSize, Now, 36);
        Assert.Equal(36, buckets.Count);
        Assert.Equal((2023, 11), (buckets[0].Year, buckets[0].Month));
        Assert.Equal((2026, 10), (buckets[^1].Year, buckets[^1].Month));
        long Of(int year, int month) => buckets.Single(b => b.Year == year && b.Month == month).Bytes;
        Assert.Equal(13 * GB + 10L * (1 << 20), Of(2026, 10));
        Assert.Equal(500L << 20, Of(2026, 9));
        Assert.Equal(5 * GB, Of(2025, 9));
        Assert.Equal(1 * GB, Of(2024, 10));
        Assert.Equal(3 * GB, buckets[0].Bytes);                   // a.jpg, folded in
        Assert.Equal(1, buckets[0].Files);
    }

    [Fact]
    public void MonthFilterBracketsTheMonthInWholeDays()
    {
        // Now is noon on 8 October 2026, seven and a half days into the month. The bounds round outward so no file of the month is lost.
        FilterSpec thisMonth = DriveInsights.MonthFilter(Now, 36, 35);
        Assert.Equal(8, thisMonth.NewerThanDays);                           // back to 1 October, rounded up
        Assert.Null(thisMonth.OlderThanDays);                               // nothing is newer than the current month
        Assert.Equal(ItemKind.Files, thisMonth.Kind);

        FilterSpec september = DriveInsights.MonthFilter(Now, 36, 34);
        Assert.Equal(38, september.NewerThanDays);                          // back to 1 September: 37.5 days, rounded up
        Assert.Equal(7, september.OlderThanDays);                           // back to 1 October: 7.5 days, rounded down
    }

    [Fact]
    public void TheOldestMonthsFilterHasNoLowerBound()
    {
        // The first bar also holds everything older, so its filter only says "older than the bar's end", 1 December 2023.
        FilterSpec oldest = DriveInsights.MonthFilter(Now, 36, 0);

        Assert.Null(oldest.NewerThanDays);
        Assert.Equal(1042, oldest.OlderThanDays);
        Assert.Equal(ItemKind.Files, oldest.Kind);
    }

    [Theory]
    [InlineData(InspectSummary.AgeBucket.ThisMonth, 30, null)]
    [InlineData(InspectSummary.AgeBucket.ThisYear, 365, 30)]
    [InlineData(InspectSummary.AgeBucket.OneToThreeYears, 1095, 365)]
    [InlineData(InspectSummary.AgeBucket.Older, null, 1095)]
    public void BandFilterUsesTheSameDayLimitsAsTheAgeBands(InspectSummary.AgeBucket band, int? newerThanDays, int? olderThanDays)
    {
        FilterSpec spec = DriveInsights.BandFilter(band);

        Assert.Equal(newerThanDays, spec.NewerThanDays);
        Assert.Equal(olderThanDays, spec.OlderThanDays);
        Assert.Equal(ItemKind.Files, spec.Kind);
        // The limits are the ones that sort a file into the band: a file one day inside each limit lands in it.
        if (olderThanDays is { } older)
        {
            Assert.Equal(band, InspectSummary.BucketFor(Now.AddDays(-older), Now));
        }
        if (newerThanDays is { } newer)
        {
            Assert.Equal(band, InspectSummary.BucketFor(Now.AddDays(-(newer - 1)), Now));
        }
    }

    [Fact]
    public void CleanupFindsTheUsualSuspectsAndSkipsSmallOnes()
    {
        List<CleanupSuggestion> list = DriveInsights.Cleanup(Drive(), SizeMeasure.FileSize, Now);
        var keys = list.Select(s => s.Key).ToList();
        Assert.Contains("WindowsOld", keys);
        Assert.Contains("SystemFiles", keys);
        Assert.Contains("Temp", keys);
        Assert.Contains("OldDownloads", keys);
        Assert.DoesNotContain("PackageCaches", keys); // too small
        Assert.DoesNotContain("RecycleBin", keys);

        Assert.Equal(CleanupAction.Explain, list.Single(s => s.Key == "SystemFiles").Action);
        CleanupSuggestion downloads = list.Single(s => s.Key == "OldDownloads");
        Assert.Equal(CleanupAction.Review, downloads.Action);
        Assert.Single(downloads.Items);
        Assert.Equal("old-setup.exe", downloads.Items[0].Name);
        Assert.True(list.SequenceEqual(list.OrderByDescending(s => s.Bytes)));
    }

    [Fact]
    public void EndsWithMatchesSegmentsFromTheLeafAndNeverTheRoot()
    {
        FsNode root = Drive();
        FsNode temp = root.DescendantDirectories().Single(d => d.Name == "Temp");
        Assert.True(DriveInsights.EndsWith(temp, @"AppData\Local\Temp"));
        Assert.True(DriveInsights.EndsWith(temp, @"Local\Temp"));
        Assert.False(DriveInsights.EndsWith(temp, @"Roaming\Temp"));
        FsNode downloads = root.DescendantDirectories().Single(d => d.Name == "Downloads");
        Assert.True(DriveInsights.EndsWith(downloads, @"Users\*\Downloads"));
        Assert.False(DriveInsights.EndsWith(root, @"C:\"));
    }

    // ---------------------------------------------------------------- after clearing

    [Fact]
    public void ProjectionMovesTheFreedBytesFromUsedToFree()
    {
        var p = new FreeProjection(Total: 1000 * GB, FreeNow: 150 * GB, Freed: 50 * GB);
        Assert.Equal(850 * GB, p.UsedNow);
        Assert.Equal(200 * GB, p.FreeAfter);
        Assert.Equal(800 * GB, p.UsedAfter);
        Assert.Equal(0.85, p.UsedNowShare, 6);
        Assert.Equal(0.80, p.UsedAfterShare, 6);
        Assert.Equal(0.05, p.FreedShare, 6);
    }

    [Fact]
    public void ProjectionNeverFreesMoreThanTheDriveHolds()
    {
        var p = new FreeProjection(Total: 100 * GB, FreeNow: 90 * GB, Freed: 40 * GB);
        Assert.Equal(100 * GB, p.FreeAfter);
        Assert.Equal(0, p.UsedAfter);
        Assert.Equal(0.1, p.FreedShare, 6);
    }

    [Fact]
    public void ProjectionWithNothingCheckedIsTheDriveAsItIs()
    {
        var p = new FreeProjection(Total: 100 * GB, FreeNow: 30 * GB, Freed: 0);
        Assert.Equal(p.UsedNow, p.UsedAfter);
        Assert.Equal(p.FreeNow, p.FreeAfter);
        Assert.Equal(0, p.FreedShare);
    }

    [Fact]
    public void ProjectionOnAnUnknownDriveHasNoShares()
    {
        var p = new FreeProjection(Total: 0, FreeNow: 0, Freed: 5 * GB);
        Assert.Equal(0, p.UsedNow);
        Assert.Equal(0, p.UsedAfter);
        Assert.Equal(0, p.UsedNowShare);
        Assert.Equal(0, p.UsedAfterShare);
        Assert.Equal(0, p.FreedShare);
    }

    // ---------------------------------------------------------------- drive changed since the scan

    [Fact]
    public void DriftIsNotableFromOnePercentOfTheDrive()
    {
        long total = 1000 * GB;
        Assert.Equal(10 * GB, DriveInsights.NotableDrift(total));
        Assert.Equal((12 * GB, true), DriveInsights.DriftSince(freeAtScan: 100 * GB, freeNow: 88 * GB, total));
        Assert.Equal((-12 * GB, true), DriveInsights.DriftSince(freeAtScan: 88 * GB, freeNow: 100 * GB, total));
        Assert.Equal((8 * GB, false), DriveInsights.DriftSince(freeAtScan: 100 * GB, freeNow: 92 * GB, total));
        // exactly one percent counts, one byte less does not
        Assert.Equal((10 * GB, true), DriveInsights.DriftSince(freeAtScan: 100 * GB, freeNow: 90 * GB, total));
        Assert.Equal((10 * GB - 1, false), DriveInsights.DriftSince(freeAtScan: 100 * GB, freeNow: 90 * GB + 1, total));
    }

    [Fact]
    public void DriftOnASmallDriveNeedsHalfAGigabyte()
    {
        long total = 16 * GB;
        Assert.Equal(500L << 20, DriveInsights.NotableDrift(total));
        Assert.False(DriveInsights.DriftSince(freeAtScan: 4 * GB, freeNow: 4 * GB - (400L << 20), total).Notable);
        Assert.True(DriveInsights.DriftSince(freeAtScan: 4 * GB, freeNow: 4 * GB - (600L << 20), total).Notable);
    }

    [Fact]
    public void DriftIsUnknownWithoutTheNumbers()
    {
        Assert.Equal((0L, false), DriveInsights.DriftSince(freeAtScan: 0, freeNow: 50 * GB, total: 100 * GB));   // old scan files have no free space
        Assert.Equal((0L, false), DriveInsights.DriftSince(freeAtScan: 50 * GB, freeNow: 0, total: 0));          // drive not present
    }
}
