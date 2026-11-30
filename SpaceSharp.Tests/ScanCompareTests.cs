using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>Comparing a scan with an earlier one of the same root: what grew, shrank, is new or is gone, and how hard links are kept from showing as changes.</summary>
public class ScanCompareTests
{
    private static FsNode SampleDrive()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode videos = TestTree.Dir("Videos", root);
        TestTree.File(videos, "a.mp4", 300, modified: new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc));
        TestTree.File(videos, "b.mkv", 200, allocated: 256);
        FsNode docs = TestTree.Dir("Docs", root);
        TestTree.File(docs, "notes.txt", 50);
        FsNode link = TestTree.File(docs, "link.txt", 0);
        link.IsHardLinkDuplicate = true;
        link.LinkedSize = 77;
        TestTree.File(root, "readme.md", 10);
        TestTree.Finish(root);
        root.AddFreeSpace(1000);
        return root;
    }

    [Fact]
    public void CompareMarksGrownShrunkNewAndUnchanged()
    {
        FsNode then = SampleDrive();
        FsNode now = SampleDrive();
        FsNode videos = now.FindDescendant(@"C:\Videos")!;
        FsNode a = videos.Children.Single(c => c.Name == "a.mp4");
        a.Size = 400; // grew by 100
        TestTree.File(videos, "c.avi", 60); // new
        now.FindDescendant(@"C:\Docs")!.Children.Single(c => c.Name == "notes.txt").Size = 20; // shrank
        TestTree.Finish(now);

        ScanCompare.Apply(now, then);

        Assert.True(now.HasBaseline);
        Assert.Equal(100, a.ChangeFor(SizeMeasure.FileSize));
        Assert.Null(videos.Children.Single(c => c.Name == "c.avi").BaselineSize);
        Assert.Equal(60, videos.Children.Single(c => c.Name == "c.avi").ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(-30, now.FindDescendant(@"C:\Docs")!.Children.Single(c => c.Name == "notes.txt").ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(160, videos.ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(0, now.FindDescendant(@"C:\Docs")!.Children.Single(c => c.Name == "link.txt").ChangeFor(SizeMeasure.FileSize));
    }

    [Fact]
    public void ClearTakesTheComparisonOffEveryNode()
    {
        FsNode then = SampleDrive();
        FsNode now = SampleDrive();
        FsNode a = now.FindDescendant(@"C:\Videos")!.Children.Single(c => c.Name == "a.mp4");
        a.Size = 400;
        TestTree.Finish(now);
        ScanCompare.Apply(now, then);
        Assert.True(now.HasBaseline);
        Assert.Equal(300, a.BaselineSize);

        ScanCompare.Clear(now);

        Assert.All(now.DescendantDirectories().Concat(now.DescendantFiles()), node =>
        {
            Assert.False(node.HasBaseline);
            Assert.Null(node.BaselineSize);
            Assert.Null(node.BaselineAllocated);
        });
    }

    [Fact]
    public void CompareRecordsWhatIsGone()
    {
        FsNode then = SampleDrive();
        FsNode now = SampleDrive();
        FsNode videos = now.FindDescendant(@"C:\Videos")!;
        FsNode b = videos.Children.Single(c => c.Name == "b.mkv");
        long bSize = b.Size;
        videos.Children.Remove(b);
        TestTree.Finish(now);

        ScanComparison comparison = ScanCompare.Apply(now, then);

        GoneEntry gone = Assert.Single(comparison.GoneIn(videos));
        Assert.Equal("b.mkv", gone.Name);
        Assert.False(gone.IsDirectory);
        Assert.Equal(bSize, gone.Size);
        Assert.Equal(1, comparison.GoneFiles);
        Assert.Equal(bSize, comparison.GoneBytes);
        Assert.Empty(comparison.GoneIn(now));
        // the folder shrank by the file, and the totals say so too
        Assert.Equal(-bSize, videos.ChangeFor(SizeMeasure.FileSize));
        ChangeTotals totals = DriveInsights.Changes(now, SizeMeasure.FileSize, comparison);
        Assert.Equal(bSize, totals.Shrank);
        Assert.Equal(1, totals.GoneFiles);
        Assert.Equal(-bSize, totals.Net);
    }

    [Fact]
    public void GoneItemsAreListedLargestFirst()
    {
        FsNode then = TestTree.Dir(@"C:\");
        TestTree.File(then, "small.bin", 10);
        TestTree.File(then, "large.bin", 900);
        TestTree.File(then, "middle.bin", 300);
        TestTree.File(then, "stays.txt", 5);
        TestTree.Finish(then);
        FsNode now = TestTree.Dir(@"C:\");
        TestTree.File(now, "stays.txt", 5);
        TestTree.Finish(now);

        ScanComparison comparison = ScanCompare.Apply(now, then);

        Assert.Equal(new[] { "large.bin", "middle.bin", "small.bin" }, comparison.GoneIn(now).Select(gone => gone.Name));
        Assert.Equal(3, comparison.GoneFiles);
        Assert.Equal(1210, comparison.GoneBytes);
    }

    [Fact]
    public void AFileThatWasEmptyBeforeHasGrownAndIsNotNew()
    {
        // "No earlier size" means new; an earlier size of zero means the file was there and empty. The two must not be mixed up.
        FsNode then = TestTree.Dir(@"C:\");
        TestTree.File(then, "log.txt", 0);
        TestTree.Finish(then);
        FsNode now = TestTree.Dir(@"C:\");
        FsNode log = TestTree.File(now, "log.txt", 40);
        FsNode added = TestTree.File(now, "new.txt", 7);
        TestTree.Finish(now);

        ScanCompare.Apply(now, then);

        Assert.Equal(0, log.BaselineSize);
        Assert.Equal(40, log.ChangeFor(SizeMeasure.FileSize));
        Assert.Null(added.BaselineSize);
        Assert.Equal(7, added.ChangeFor(SizeMeasure.FileSize));
    }

    [Fact]
    public void AGoneItemKeepsBothItsSizes()
    {
        FsNode then = SampleDrive();
        FsNode now = SampleDrive();
        FsNode videos = now.FindDescendant(@"C:\Videos")!;
        videos.Children.Remove(videos.Children.Single(c => c.Name == "b.mkv"));   // 200 bytes, 256 on disk
        TestTree.Finish(now);

        GoneEntry gone = Assert.Single(ScanCompare.Apply(now, then).GoneIn(videos));

        Assert.Equal(200, gone.SizeFor(SizeMeasure.FileSize));
        Assert.Equal(256, gone.SizeFor(SizeMeasure.SizeOnDisk));
    }

    [Fact]
    public void WhatOnlyOneScanMethodCanSeeIsNeitherGoneNorNew()
    {
        // A file-table scan lists the NTFS metafiles at the root; a folder walk cannot. Comparing the two must not report them.
        static FsNode Drive(bool withMetafile)
        {
            FsNode root = TestTree.Dir(@"C:\");
            TestTree.File(root, "readme.md", 10);
            if (withMetafile)
            {
                TestTree.File(root, "$MFT", 5000);
            }
            return TestTree.Finish(root);
        }

        FsNode walked = Drive(withMetafile: false);
        ScanComparison afterTableScan = ScanCompare.Apply(walked, Drive(withMetafile: true));
        GoneEntry unseen = Assert.Single(afterTableScan.GoneIn(walked));
        Assert.True(unseen.Unseen);                                   // listed, but marked as not visible to this scan
        Assert.Equal(0, walked.ChangeFor(SizeMeasure.FileSize));      // and not counted as freed space

        FsNode tableScanned = Drive(withMetafile: true);
        ScanCompare.Apply(tableScanned, Drive(withMetafile: false));
        FsNode metafile = tableScanned.Children.Single(c => c.Name == "$MFT");
        Assert.Equal(0, metafile.ChangeFor(SizeMeasure.FileSize));    // not new, only newly visible
        Assert.Equal(0, tableScanned.ChangeFor(SizeMeasure.FileSize));
    }

    [Fact]
    public void AMetafileNameBelowTheRootIsAnOrdinaryItem()
    {
        FsNode then = TestTree.Dir(@"C:\");
        TestTree.File(TestTree.Dir("Backup", then), "$MFT", 5000);
        TestTree.Finish(then);
        FsNode now = TestTree.Dir(@"C:\");
        FsNode backup = TestTree.Dir("Backup", now);
        TestTree.Finish(now);

        GoneEntry gone = Assert.Single(ScanCompare.Apply(now, then).GoneIn(backup));

        Assert.False(gone.Unseen);
        Assert.Equal(-5000, backup.ChangeFor(SizeMeasure.FileSize));
    }

    /// <summary>A drive with one file reachable under two names; which path is the primary is the caller's choice.</summary>
    private static FsNode LinkedDrive(bool primaryInDocs, long sizeNow = 77)
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode docs = TestTree.Dir("Docs", root);
        FsNode videos = TestTree.Dir("Videos", root);
        TestTree.File(docs, "notes.txt", 50);
        FsNode inDocs = TestTree.File(docs, "shared.bin", primaryInDocs ? sizeNow : 0);
        FsNode inVideos = TestTree.File(videos, "shared.bin", primaryInDocs ? 0 : sizeNow);
        FsNode duplicate = primaryInDocs ? inVideos : inDocs;
        duplicate.IsHardLinkDuplicate = true;
        duplicate.LinkedSize = sizeNow;
        TestTree.Finish(root);
        return root;
    }

    [Fact]
    public void HardLinkPrimaryMovingBetweenScansIsNotAChange()
    {
        // The MFT scan and the folder walk pick the primary path differently, and the parallel walk is not even stable.
        FsNode then = LinkedDrive(primaryInDocs: true);
        FsNode now = LinkedDrive(primaryInDocs: false);

        ScanComparison comparison = ScanCompare.Apply(now, then);

        FsNode docs = now.FindDescendant(@"C:\Docs")!;
        FsNode videos = now.FindDescendant(@"C:\Videos")!;
        Assert.Equal(0, docs.Children.Single(c => c.Name == "shared.bin").ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(0, videos.Children.Single(c => c.Name == "shared.bin").ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(0, docs.ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(0, videos.ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(0, now.ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(0, comparison.GoneFiles);

        ChangeTotals totals = DriveInsights.Changes(now, SizeMeasure.FileSize, comparison);
        Assert.Equal(0, totals.Grew);
        Assert.Equal(0, totals.Shrank);
    }

    [Fact]
    public void HardLinkGrowthShowsWhereThePrimaryIsNow()
    {
        FsNode then = LinkedDrive(primaryInDocs: true, sizeNow: 77);
        FsNode now = LinkedDrive(primaryInDocs: false, sizeNow: 80);

        ScanCompare.Apply(now, then);

        FsNode videos = now.FindDescendant(@"C:\Videos")!;
        Assert.Equal(3, videos.Children.Single(c => c.Name == "shared.bin").ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(3, videos.ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(0, now.FindDescendant(@"C:\Docs")!.ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(3, now.ChangeFor(SizeMeasure.FileSize));
    }

    [Fact]
    public void FolderBaselineIsRebuiltFromItsChildren()
    {
        // A folder's "then" is what its children added up to, gone ones included, so it stays consistent with the rows under it.
        FsNode then = SampleDrive();
        FsNode now = SampleDrive();
        FsNode videos = now.FindDescendant(@"C:\Videos")!;
        videos.Children.Remove(videos.Children.Single(c => c.Name == "b.mkv"));
        TestTree.File(videos, "c.avi", 60);
        TestTree.Finish(now);

        ScanCompare.Apply(now, then);

        Assert.Equal(500, videos.BaselineSize);           // a.mp4 300 + the gone b.mkv 200
        Assert.Equal(300 + 60 - 500, videos.ChangeFor(SizeMeasure.FileSize));
        Assert.Equal(560, now.BaselineSize);              // the whole drive then, without the free-space node
    }

    [Fact]
    public void ChangesListRanksByAbsoluteChange()
    {
        FsNode then = SampleDrive();
        FsNode now = SampleDrive();
        now.FindDescendant(@"C:\Videos")!.Children.Single(c => c.Name == "a.mp4").Size = 1000;
        now.FindDescendant(@"C:\Docs")!.Children.Single(c => c.Name == "notes.txt").Size = 1;
        TestTree.Finish(now);
        ScanCompare.Apply(now, then);

        List<TopRow> rows = TopLists.Build(now, TopListKind.Changes, SizeMeasure.FileSize, Palette.Schemes[0]);
        string[] top = new[] { rows[0].Name, rows[1].Name };
        Assert.Contains("Videos", top);
        Assert.Contains("a.mp4", top);
        Assert.Contains(rows, r => r.Name == "notes.txt" && r.SizeText.StartsWith("−"));
    }
}
