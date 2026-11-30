using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>The achievement store, and the judging of a scan, a duplicate search and a comparison. Each rule has its own test, on both sides of its limit.</summary>
public class AchievementsTests
{
    private const long Megabyte = 1L << 20;
    private const long Gigabyte = 1L << 30;
    private const long Terabyte = 1L << 40;

    /// <summary>The facts of an unremarkable scan: a 500 GB drive with 200 GB free, read from the file table in 30 seconds at two in the afternoon.</summary>
    /// <param name="isDrive">Whether the scan root is a drive.</param>
    /// <param name="readFileTable">Whether the file table was read.</param>
    /// <param name="fileTableAvailable">Whether the file table could have been read.</param>
    /// <param name="seconds">How long the scan took.</param>
    /// <param name="hour">The local hour the scan started at.</param>
    /// <param name="minute">The minute of that hour.</param>
    /// <param name="total">The drive's size in bytes.</param>
    /// <param name="free">The drive's free bytes.</param>
    /// <returns>The facts.</returns>
    private static ScanFacts Facts(bool isDrive = true, bool readFileTable = true, bool fileTableAvailable = true, double seconds = 30, int hour = 14, int minute = 0, long total = 500 * Gigabyte, long free = 200 * Gigabyte) =>
        new(isDrive, total, free, readFileTable, fileTableAvailable, TimeSpan.FromSeconds(seconds), new DateTime(2026, 6, 1, hour, minute, 0));

    /// <summary>A drive with nothing on it, which earns nothing by itself.</summary>
    /// <returns>The finished root.</returns>
    private static FsNode EmptyDrive() => TestTree.Finish(TestTree.Dir(@"C:\"));

    /// <summary>A drive holding one file of a given size.</summary>
    /// <param name="bytes">The file's size.</param>
    /// <returns>The finished root.</returns>
    private static FsNode DriveWithFile(long bytes)
    {
        FsNode root = TestTree.Dir(@"C:\");
        TestTree.File(root, "file.bin", bytes);
        return TestTree.Finish(root);
    }

    // ---------------------------------------------------------------- the store

    [Fact]
    public void UnlockingIsOnceAndRaisesTheEvent()
    {
        var store = new Achievements();
        var raised = new List<Achievement>();
        store.Unlocked += raised.Add;

        Assert.True(store.Unlock(Achievement.Whale));
        Assert.False(store.Unlock(Achievement.Whale));
        Assert.True(store.IsUnlocked(Achievement.Whale));
        Assert.Equal(new[] { Achievement.Whale }, raised);
    }

    [Fact]
    public void CollectorUnlocksWithTheLastOtherOneAndNotBefore()
    {
        var store = new Achievements();
        List<Achievement> others = Enum.GetValues<Achievement>().Where(achievement => achievement != Achievement.Collector).ToList();

        store.UnlockAll(others.Take(others.Count - 1));
        Assert.False(store.IsUnlocked(Achievement.Collector));

        store.Unlock(others[^1]);
        Assert.True(store.IsUnlocked(Achievement.Collector));
        Assert.Equal(Enum.GetValues<Achievement>().Length, store.UnlockedAt.Count);
    }

    [Fact]
    public void TheStoreRoundTripsThroughItsFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "spacesharp-tests", Guid.NewGuid().ToString("N"), "achievements.json");
        try
        {
            var store = Achievements.Load(path);
            store.Unlock(Achievement.NightShift);
            Assert.Equal(1, store.Bump("scans:C:\\"));
            Assert.Equal(2, store.Bump("scans:c:\\"));   // counters ignore case

            var reloaded = Achievements.Load(path);
            Assert.True(reloaded.IsUnlocked(Achievement.NightShift));
            Assert.False(reloaded.IsUnlocked(Achievement.Whale));
            Assert.Equal(3, reloaded.Bump("scans:C:\\"));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path) ?? path, recursive: true);
        }
    }

    [Fact]
    public void ADamagedFileStartsOverAndIsWrittenAfresh()
    {
        string path = Path.Combine(Path.GetTempPath(), "spacesharp-tests", Guid.NewGuid().ToString("N"), "achievements.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? path);
        try
        {
            File.WriteAllText(path, "{ not json");

            var store = Achievements.Load(path);
            Assert.Empty(store.UnlockedAt);

            // The store still works and replaces the damaged file with a good one.
            store.Unlock(Achievement.Whale);
            Assert.True(Achievements.Load(path).IsUnlocked(Achievement.Whale));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path) ?? path, recursive: true);
        }
    }

    // ---------------------------------------------------------------- a scan

    [Fact]
    public void AnUnremarkableScanEarnsNothing()
    {
        Assert.Empty(Achievements.ForScan(DriveWithFile(Gigabyte), Facts()));
    }

    [Theory]
    [InlineData(4.9, true)]
    [InlineData(5.0, false)]
    public void SpeedrunIsAFileTableScanOfADriveInUnderFiveSeconds(double seconds, bool earned)
    {
        Assert.Equal(earned, Achievements.ForScan(EmptyDrive(), Facts(seconds: seconds)).Contains(Achievement.Speedrun));
    }

    [Fact]
    public void SpeedrunNeedsADriveAndTheFileTable()
    {
        Assert.DoesNotContain(Achievement.Speedrun, Achievements.ForScan(EmptyDrive(), Facts(isDrive: false, seconds: 1)));
        Assert.DoesNotContain(Achievement.Speedrun, Achievements.ForScan(EmptyDrive(), Facts(readFileTable: false, seconds: 1)));
    }

    [Fact]
    public void LongWayRoundIsWalkingADriveWhoseFileTableCouldHaveBeenRead()
    {
        Assert.Contains(Achievement.LongWayRound, Achievements.ForScan(EmptyDrive(), Facts(readFileTable: false)));

        Assert.DoesNotContain(Achievement.LongWayRound, Achievements.ForScan(EmptyDrive(), Facts(readFileTable: true)));
        Assert.DoesNotContain(Achievement.LongWayRound, Achievements.ForScan(EmptyDrive(), Facts(readFileTable: false, fileTableAvailable: false)));
        Assert.DoesNotContain(Achievement.LongWayRound, Achievements.ForScan(EmptyDrive(), Facts(isDrive: false, readFileTable: false)));
    }

    [Theory]
    [InlineData(1, 59, false)]
    [InlineData(2, 0, true)]
    [InlineData(3, 15, true)]
    [InlineData(4, 59, true)]
    [InlineData(5, 0, false)]
    public void NightShiftIsAScanStartedFromTwoToFiveInTheMorning(int hour, int minute, bool earned)
    {
        Assert.Equal(earned, Achievements.ForScan(EmptyDrive(), Facts(hour: hour, minute: minute)).Contains(Achievement.NightShift));
    }

    [Theory]
    [InlineData(1_000_000, false)]
    [InlineData(1_000_001, true)]
    public void EncyclopediaIsMoreThanAMillionFiles(int files, bool earned)
    {
        FsNode root = EmptyDrive();
        root.FileCount = files;   // the judging reads the root's count; a million real nodes would only slow the test

        Assert.Equal(earned, Achievements.ForScan(root, Facts()).Contains(Achievement.Encyclopedia));
    }

    [Theory]
    [InlineData(Terabyte - 1, false)]
    [InlineData(Terabyte, true)]
    public void TerabyteClubIsADriveOfATerabyteOrMore(long total, bool earned)
    {
        Assert.Equal(earned, Achievements.ForScan(EmptyDrive(), Facts(total: total, free: total / 2)).Contains(Achievement.TerabyteClub));
    }

    [Fact]
    public void TerabyteClubIsNotForAFolder()
    {
        Assert.DoesNotContain(Achievement.TerabyteClub, Achievements.ForScan(EmptyDrive(), Facts(isDrive: false, total: 2 * Terabyte)));
    }

    [Theory]
    [InlineData(5 * Gigabyte, true)]         // exactly 1% of 500 GB free
    [InlineData(5 * Gigabyte + 1, false)]
    public void FullHouseIsADriveWithOnePercentOrLessFree(long free, bool earned)
    {
        Assert.Equal(earned, Achievements.ForScan(EmptyDrive(), Facts(total: 500 * Gigabyte, free: free)).Contains(Achievement.FullHouse));
    }

    [Fact]
    public void FullHouseNeedsAKnownDrive()
    {
        Assert.DoesNotContain(Achievement.FullHouse, Achievements.ForScan(EmptyDrive(), Facts(total: 0, free: 0)));
        Assert.DoesNotContain(Achievement.FullHouse, Achievements.ForScan(EmptyDrive(), Facts(isDrive: false, total: 500 * Gigabyte, free: 0)));
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(21, true)]
    public void DeepDiveIsAFolderMoreThanTwentyLevelsDown(int levels, bool earned)
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode deepest = root;
        for (int level = 1; level <= levels; level++)
        {
            deepest = TestTree.Dir("level" + level, deepest);
        }
        TestTree.Finish(root);

        Assert.Equal(earned, Achievements.ForScan(root, Facts()).Contains(Achievement.DeepDive));
    }

    [Theory]
    [InlineData(10_000, false)]
    [InlineData(10_001, true)]
    public void HoarderIsMoreThanTenThousandFilesInOneFolder(int files, bool earned)
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode crowded = TestTree.Dir("crowded", root);
        for (int index = 0; index < files; index++)
        {
            TestTree.File(crowded, "f" + index, 1);
        }
        TestTree.Dir("beside", crowded);   // a folder does not count as a file
        TestTree.Finish(root);

        Assert.Equal(earned, Achievements.ForScan(root, Facts()).Contains(Achievement.Hoarder));
    }

    [Theory]
    [InlineData(100 * Gigabyte, false)]
    [InlineData(100 * Gigabyte + 1, true)]
    public void WhaleIsOneFileOverAHundredGigabytes(long bytes, bool earned)
    {
        Assert.Equal(earned, Achievements.ForScan(DriveWithFile(bytes), Facts()).Contains(Achievement.Whale));
    }

    [Theory]
    [InlineData(10 * Gigabyte, false)]
    [InlineData(10 * Gigabyte + 2, true)]
    public void HallOfMirrorsIsHardLinksSavingMoreThanTenGigabytes(long saved, bool earned)
    {
        FsNode root = TestTree.Dir(@"C:\");
        TestTree.File(root, "primary.bin", saved);
        foreach (string name in new[] { "link-one.bin", "link-two.bin" })
        {
            FsNode link = TestTree.File(root, name, 0);
            link.IsHardLinkDuplicate = true;
            link.LinkedSize = saved / 2;   // the two extra names save the total between them
        }
        TestTree.Finish(root);

        Assert.Equal(earned, Achievements.ForScan(root, Facts()).Contains(Achievement.HallOfMirrors));
    }

    [Fact]
    public void DustIsAFileUntouchedForOverTenYears()
    {
        static FsNode DriveWithFileFrom(DateTime written)
        {
            FsNode root = TestTree.Dir(@"C:\");
            TestTree.File(root, "old.txt", 10, modified: written);
            return TestTree.Finish(root);
        }

        // The judging uses the clock, so the dates here are measured from now too.
        Assert.Contains(Achievement.Dust, Achievements.ForScan(DriveWithFileFrom(DateTime.UtcNow.AddYears(-10).AddDays(-1)), Facts()));
        Assert.DoesNotContain(Achievement.Dust, Achievements.ForScan(DriveWithFileFrom(DateTime.UtcNow.AddYears(-10).AddDays(1)), Facts()));
    }

    [Fact]
    public void DustIgnoresDatesThatAreNotRealDates()
    {
        // 1980 and earlier is what a file with a zeroed or FAT-epoch timestamp reports; no date at all is the default.
        foreach (DateTime written in new[] { new DateTime(1980, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc), default })
        {
            FsNode root = TestTree.Dir(@"C:\");
            FsNode file = TestTree.File(root, "odd.txt", 10);
            file.LastWriteUtc = written;
            TestTree.Finish(root);

            Assert.DoesNotContain(Achievement.Dust, Achievements.ForScan(root, Facts()));
        }
    }

    // ---------------------------------------------------------------- a duplicate search

    [Theory]
    [InlineData(Gigabyte, false)]       // two copies of 1 GB: exactly 1 GB extra
    [InlineData(Gigabyte + 1, true)]
    public void TwinsIsMoreThanAGigabyteOfExtraCopies(long fileBytes, bool earned)
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode first = TestTree.File(root, "a.bin", fileBytes);
        FsNode second = TestTree.File(root, "b.bin", fileBytes);
        var result = new DuplicateResult(new[] { new DuplicateGroup(fileBytes, new[] { first, second }, "hash") }, Candidates: 2, BytesRead: 0);

        Assert.Equal(earned, Achievements.ForDuplicates(result).Contains(Achievement.Twins));
    }

    // ---------------------------------------------------------------- a comparison

    /// <summary>A drive with two top folders, compared with an earlier scan of it.</summary>
    /// <param name="gamesNow">The Games folder's size now.</param>
    /// <param name="gamesThen">The Games folder's size at the earlier scan.</param>
    /// <param name="usersNow">The Users folder's size now.</param>
    /// <param name="usersThen">The Users folder's size at the earlier scan.</param>
    /// <returns>The root, with the earlier sizes set as <see cref="ScanCompare.Apply"/> would set them.</returns>
    private static FsNode Compared(long gamesNow, long gamesThen, long usersNow, long usersThen)
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode games = TestTree.Dir("Games", root);
        TestTree.File(games, "game.pak", gamesNow);
        FsNode users = TestTree.Dir("Users", root);
        TestTree.File(users, "video.mp4", usersNow);
        TestTree.Finish(root);
        games.BaselineSize = gamesThen;
        users.BaselineSize = usersThen;
        root.BaselineSize = gamesThen + usersThen;
        return root;
    }

    /// <summary>The header of an earlier scan of C:\.</summary>
    /// <param name="daysAgo">How long ago it was made.</param>
    /// <param name="freeBytes">The drive's free bytes at that time.</param>
    /// <returns>The header.</returns>
    private static ScanFileInfo Earlier(double daysAgo, long freeBytes = 0) =>
        new(@"C:\", DateTime.UtcNow.AddDays(-daysAgo), "MFT", freeBytes, 2, 0, "earlier.sharpmap");

    [Theory]
    [InlineData(50 * Gigabyte, false)]
    [InlineData(50 * Gigabyte + 1, true)]
    public void SpringCleaningIsMoreThanFiftyGigabytesFreed(long freed, bool earned)
    {
        FsNode root = Compared(gamesNow: 10 * Gigabyte, gamesThen: 10 * Gigabyte + freed, usersNow: Gigabyte, usersThen: Gigabyte);

        Assert.Equal(earned, Achievements.ForComparison(root, Earlier(daysAgo: 1), goneBytes: 0, driveTotal: 0, driveFree: 0).Contains(Achievement.SpringCleaning));
    }

    [Theory]
    [InlineData(99, 251, true)]      // under 10% free then, over 25% free now
    [InlineData(100, 251, false)]    // exactly 10% then is not "under"
    [InlineData(99, 250, false)]     // exactly 25% now is not "over"
    public void BreathingRoomIsGoingFromUnderTenPercentFreeToOverTwentyFive(long freeThenGigabytes, long freeNowGigabytes, bool earned)
    {
        FsNode root = Compared(Gigabyte, Gigabyte, Gigabyte, Gigabyte);
        ScanFileInfo earlier = Earlier(daysAgo: 1, freeBytes: freeThenGigabytes * Gigabyte);

        List<Achievement> achievements = Achievements.ForComparison(root, earlier, goneBytes: 0, driveTotal: 1000 * Gigabyte, driveFree: freeNowGigabytes * Gigabyte);

        Assert.Equal(earned, achievements.Contains(Achievement.BreathingRoom));
    }

    [Fact]
    public void BreathingRoomNeedsAKnownDrive()
    {
        FsNode root = Compared(Gigabyte, Gigabyte, Gigabyte, Gigabyte);

        Assert.DoesNotContain(Achievement.BreathingRoom, Achievements.ForComparison(root, Earlier(daysAgo: 1, freeBytes: 0), goneBytes: 0, driveTotal: 0, driveFree: 500 * Gigabyte));
    }

    [Theory]
    [InlineData(8, Megabyte - 1, 0, true)]      // a week and more apart, under a megabyte of change
    [InlineData(8, Megabyte, 0, false)]         // a megabyte is a change
    [InlineData(8, 0, Megabyte, false)]         // files that are gone count as change too
    [InlineData(6.9, 0, 0, false)]              // under a week apart
    public void NothingHappenedIsAWeekApartWithUnderAMegabyteOfChange(double daysApart, long grownBytes, long goneBytes, bool earned)
    {
        FsNode root = Compared(gamesNow: Gigabyte + grownBytes, gamesThen: Gigabyte, usersNow: Gigabyte, usersThen: Gigabyte);

        Assert.Equal(earned, Achievements.ForComparison(root, Earlier(daysApart), goneBytes, driveTotal: 0, driveFree: 0).Contains(Achievement.NothingHappened));
    }

    [Fact]
    public void PlotTwistIsADifferentBiggestTopFolderThanLastTime()
    {
        FsNode swapped = Compared(gamesNow: 10 * Gigabyte, gamesThen: 90 * Gigabyte, usersNow: 30 * Gigabyte, usersThen: 30 * Gigabyte);
        Assert.Contains(Achievement.PlotTwist, Achievements.ForComparison(swapped, Earlier(daysAgo: 1), 0, 0, 0));

        FsNode same = Compared(gamesNow: 80 * Gigabyte, gamesThen: 90 * Gigabyte, usersNow: 30 * Gigabyte, usersThen: 30 * Gigabyte);
        Assert.DoesNotContain(Achievement.PlotTwist, Achievements.ForComparison(same, Earlier(daysAgo: 1), 0, 0, 0));
    }

    [Fact]
    public void AComparisonWithoutEarlierSizesJudgesOnlyTheDrive()
    {
        FsNode root = Compared(Gigabyte, Gigabyte, Gigabyte, Gigabyte);
        root.BaselineSize = null;
        foreach (FsNode child in root.Children)
        {
            child.BaselineSize = null;
        }

        Assert.Empty(Achievements.ForComparison(root, Earlier(daysAgo: 30), goneBytes: 0, driveTotal: 0, driveFree: 0));
    }
}
