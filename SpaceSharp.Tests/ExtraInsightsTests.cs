using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>The extra Insights rows: games, media, developer, Downloads, hard links, small and empty, deep and long.</summary>
public class ExtraInsightsTests
{
    private const long MB = 1L << 20;
    private const long GB = 1L << 30;

    /// <summary>A small drive with one of everything the walk looks for.</summary>
    /// <returns>The finished root, C:\.</returns>
    private static FsNode SampleDrive()
    {
        FsNode root = TestTree.Dir("C:\\");

        FsNode steam = TestTree.Dir("steamapps", TestTree.Dir("Steam", TestTree.Dir("Program Files (x86)", root)));
        FsNode common = TestTree.Dir("common", steam);
        TestTree.File(TestTree.Dir("Game One", common), "data.pak", 30 * GB);
        TestTree.File(TestTree.Dir("Game Two", common), "data.pak", 10 * GB);

        FsNode users = TestTree.Dir("Users", root);
        FsNode me = TestTree.Dir("adria", users);
        FsNode downloads = TestTree.Dir("Downloads", me);
        TestTree.File(downloads, "setup.exe", 500 * MB, modified: new DateTime(2023, 3, 1, 0, 0, 0, DateTimeKind.Utc));
        TestTree.File(downloads, "photos.zip", 200 * MB);
        TestTree.File(TestTree.Dir("photos", downloads), "a.jpg", 50 * MB);

        FsNode pictures = TestTree.Dir("Pictures", me);
        TestTree.File(pictures, "holiday.jpg", 4 * MB);
        TestTree.File(TestTree.Dir("Screenshots", pictures), "shot.png", 2 * MB);
        TestTree.File(me, "song.mp3", 6 * MB);
        TestTree.File(me, "clip.mp4", 100 * MB);

        FsNode project = TestTree.Dir("app", TestTree.Dir("src", me));
        TestTree.File(project, "app.csproj", 2000);
        TestTree.File(TestTree.Dir("bin", project), "app.dll", 3 * MB);
        TestTree.File(TestTree.Dir("node_modules", project), "index.js", 300 * MB);
        TestTree.File(TestTree.Dir(".git", project), "pack", 40 * MB);

        FsNode windows = TestTree.Dir("Windows", root);
        FsNode winSxS = TestTree.Dir("WinSxS", windows);
        TestTree.File(winSxS, "a.dll", 5 * MB);
        FsNode duplicate = TestTree.File(winSxS, "a-link.dll", 0);
        duplicate.IsHardLinkDuplicate = true;
        duplicate.LinkedSize = 5 * MB;

        FsNode tiny = TestTree.Dir("tiny", root);
        for (int i = 0; i < 10; i++)
        {
            TestTree.File(tiny, "t" + i, 100, allocated: 4096);
        }
        TestTree.Dir("empty", root);
        TestTree.File(TestTree.Dir("lonely", root), "only.txt", 10);

        FsNode deep = root;
        for (int i = 0; i < 25; i++)
        {
            deep = TestTree.Dir("a-rather-long-folder-name-" + i, deep);
        }
        TestTree.File(deep, "bottom.txt", 1);

        return TestTree.Finish(root);
    }

    [Fact]
    public void GameStoresAreFoundAndCounted()
    {
        ExtraFacts facts = ExtraInsights.Compute(SampleDrive(), SizeMeasure.FileSize, null);
        GameStore steam = Assert.Single(facts.Games);
        Assert.Equal("Steam", steam.Store);
        Assert.Equal(2, steam.Games);
        Assert.Equal(40 * GB, steam.Bytes);
    }

    [Fact]
    public void MediaCountsTypesAndScreenshots()
    {
        ExtraFacts facts = ExtraInsights.Compute(SampleDrive(), SizeMeasure.FileSize, null);
        Assert.Equal(3, facts.Media.ImageFiles);   // holiday.jpg, shot.png and the a.jpg in Downloads
        Assert.Equal(6 * MB, facts.Media.Audio);
        Assert.Equal(100 * MB, facts.Media.Video);
        Assert.Equal(1, facts.Media.ScreenshotFiles);
        Assert.Equal(2 * MB, facts.Media.Screenshots);
    }

    [Fact]
    public void DeveloperFoldersAreClaimedWhole()
    {
        ExtraFacts facts = ExtraInsights.Compute(SampleDrive(), SizeMeasure.FileSize, null);
        Assert.NotNull(facts.Developer);
        Assert.Equal(300 * MB, facts.Developer!.NodeModules);
        Assert.Equal(1, facts.Developer.Projects);
        Assert.Equal(40 * MB, facts.Developer.Git);
        Assert.Equal(3 * MB, facts.Developer.BuildOutput);   // bin beside app.csproj
        Assert.Equal("node_modules", facts.Developer.Largest[0].Name);
    }

    [Fact]
    public void DownloadsSeesInstallersAndExtractedArchives()
    {
        ExtraFacts facts = ExtraInsights.Compute(SampleDrive(), SizeMeasure.FileSize, "C:\\Users\\adria\\Downloads");
        Assert.NotNull(facts.Downloads);
        DownloadsFacts downloads = facts.Downloads!;
        Assert.Equal(1, downloads.Installers);
        Assert.Equal(500 * MB, downloads.InstallerBytes);
        Assert.Equal(1, downloads.ExtractedArchives);
        Assert.Equal(new DateTime(2023, 3, 1, 0, 0, 0, DateTimeKind.Utc), downloads.OldestUtc);
        Assert.Equal("setup.exe", downloads.Largest[0].Name);
    }

    [Fact]
    public void WithoutADownloadsFolderThereAreNoDownloadsFacts()
    {
        Assert.Null(ExtraInsights.Compute(SampleDrive(), SizeMeasure.FileSize, "C:\\Nowhere\\Downloads").Downloads);
        Assert.Null(ExtraInsights.Compute(SampleDrive(), SizeMeasure.FileSize, null).Downloads);
    }

    [Fact]
    public void HardLinkSavingsAreSummedAndCreditedToTheirTopFolder()
    {
        ExtraFacts facts = ExtraInsights.Compute(SampleDrive(), SizeMeasure.FileSize, null);

        Assert.NotNull(facts.HardLinks);
        Assert.Equal(5 * MB, facts.HardLinks!.BytesSaved);   // a-link.dll is a second name for 5 MB
        Assert.Equal(1, facts.HardLinks.LinkCount);
        Assert.Equal("Windows", facts.HardLinks.TopFolder?.Name);
    }

    [Fact]
    public void ADriveWithoutHardLinksHasNoHardLinkFacts()
    {
        FsNode root = TestTree.Dir("C:\\");
        TestTree.File(root, "plain.bin", MB);
        TestTree.Finish(root);

        Assert.Null(ExtraInsights.Compute(root, SizeMeasure.FileSize, null).HardLinks);
    }

    [Fact]
    public void SmallAndEmptyCountsTinyFilesSlackAndNearEmptyFolders()
    {
        FsNode root = TestTree.Dir("C:\\");
        FsNode small = TestTree.Dir("small", root);
        TestTree.File(small, "a.txt", 100, allocated: 4096);
        TestTree.File(small, "b.txt", 4095, allocated: 4096);
        TestTree.File(small, "c.bin", 4096, allocated: 4096);     // a full cluster is not tiny and wastes nothing
        TestTree.File(small, "zero.txt", 0, allocated: 0);
        TestTree.Dir("empty", root);
        TestTree.File(TestTree.Dir("lonely", root), "only.dat", 5000, allocated: 8192);
        TestTree.Dir("inner", TestTree.Dir("nested", root));       // nested holds one folder, which is not "one file"; inner is empty
        TestTree.Finish(root);

        SmallAndEmptyFacts facts = ExtraInsights.Compute(root, SizeMeasure.FileSize, null).SmallAndEmpty;

        Assert.Equal(3, facts.TinyFiles);                           // a.txt, b.txt and zero.txt are under 4 KB
        Assert.Equal(100 + 4095, facts.TinyBytes);
        Assert.Equal(1, facts.ZeroByteFiles);
        Assert.Equal((4096 - 100) + (4096 - 4095) + (8192 - 5000), facts.SlackBytes);
        Assert.Equal(2, facts.EmptyFolders);                        // empty and inner
        Assert.Equal(1, facts.SingleFileFolders);                   // lonely
    }

    [Fact]
    public void DeepAndLongFindsTheDeepestFolderAndThePathsOverTheLimit()
    {
        // 25 folders one inside the other: ten named with one digit (27 letters), fifteen with two (28).
        FsNode root = TestTree.Dir("C:\\");
        FsNode deepest = root;
        for (int index = 0; index < 25; index++)
        {
            deepest = TestTree.Dir("a-rather-long-folder-name-" + index, deepest);
        }
        TestTree.File(deepest, "bottom.txt", 1);
        TestTree.Finish(root);

        DeepAndLongFacts facts = ExtraInsights.Compute(root, SizeMeasure.FileSize, null).DeepAndLong;

        Assert.Equal(25, facts.MaxDepth);
        Assert.Same(deepest, facts.Deepest);
        // "C:" and nine folders make 254 characters; the tenth folder's path is 282, so it, the fifteen below it and the file are long.
        Assert.Equal(17, facts.LongPaths);
        Assert.Equal(new[] { "bottom.txt", "a-rather-long-folder-name-24", "a-rather-long-folder-name-23", "a-rather-long-folder-name-22", "a-rather-long-folder-name-21" }, facts.Longest.Select(node => node.Name));
    }

    [Theory]
    [InlineData(257, 0)]     // C:\ and a 257-letter name is 260 characters: the longest path that is not long
    [InlineData(258, 1)]
    public void APathIsLongFromTwoHundredSixtyOneCharacters(int nameLength, int longPaths)
    {
        FsNode root = TestTree.Dir("C:\\");
        TestTree.Dir(new string('n', nameLength), root);
        TestTree.Finish(root);

        Assert.Equal(longPaths, ExtraInsights.Compute(root, SizeMeasure.FileSize, null).DeepAndLong.LongPaths);
    }
}
