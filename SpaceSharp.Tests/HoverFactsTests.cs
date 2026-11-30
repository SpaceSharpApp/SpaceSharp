using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>What the map's hover card says about a folder's contents and a file's place in its folder.</summary>
public class HoverFactsTests
{
    [Fact]
    public void TheTopCategoryIsTheOneWithTheMostBytes()
    {
        FsNode root = TestTree.Dir(@"C:\");
        TestTree.File(root, "a.png", 10);
        TestTree.File(root, "b.png", 10);
        FsNode sub = TestTree.Dir("sub", root);
        TestTree.File(sub, "movie.mp4", 500);
        TestTree.Finish(root);

        Assert.Equal(FileCategories.Categorize(".mp4"), HoverFacts.TopCategory(root, SizeMeasure.FileSize));
    }

    [Fact]
    public void AFolderWithoutBytesHasNoTopCategory()
    {
        FsNode root = TestTree.Dir(@"C:\");
        TestTree.File(root, "empty.txt", 0);
        TestTree.Finish(root);

        Assert.Null(HoverFacts.TopCategory(root, SizeMeasure.FileSize));
        Assert.Null(HoverFacts.TopCategory(TestTree.Finish(TestTree.Dir(@"D:\")), SizeMeasure.FileSize));
    }

    [Fact]
    public void TheLargestFileKnowsHowManyFilesItLeads()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode big = TestTree.File(root, "big.bin", 900);
        FsNode small = TestTree.File(root, "small.bin", 5);
        TestTree.File(root, "tiny.bin", 1);
        FsNode sub = TestTree.Dir("sub", root);
        TestTree.File(sub, "elsewhere.bin", 5000);
        TestTree.Finish(root);

        Assert.Equal(3, HoverFacts.FilesWhereLargest(big, SizeMeasure.FileSize));
        Assert.Null(HoverFacts.FilesWhereLargest(small, SizeMeasure.FileSize));
        Assert.Null(HoverFacts.FilesWhereLargest(sub, SizeMeasure.FileSize));
    }

    [Fact]
    public void ATieOrAFileOnItsOwnIsNotTheLargest()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode first = TestTree.File(root, "first.bin", 100);
        TestTree.File(root, "second.bin", 100);
        FsNode alone = TestTree.Dir("alone", root);
        FsNode only = TestTree.File(alone, "only.bin", 100);
        TestTree.Finish(root);

        Assert.Null(HoverFacts.FilesWhereLargest(first, SizeMeasure.FileSize));
        Assert.Null(HoverFacts.FilesWhereLargest(only, SizeMeasure.FileSize));
    }

    [Fact]
    public void TheMeasureDecidesWhichFileIsLargest()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode sparse = TestTree.File(root, "sparse.bin", 1000, allocated: 10);
        FsNode dense = TestTree.File(root, "dense.bin", 500, allocated: 500);
        TestTree.Finish(root);

        Assert.Equal(2, HoverFacts.FilesWhereLargest(sparse, SizeMeasure.FileSize));
        Assert.Equal(2, HoverFacts.FilesWhereLargest(dense, SizeMeasure.SizeOnDisk));
        Assert.Null(HoverFacts.FilesWhereLargest(sparse, SizeMeasure.SizeOnDisk));
    }
}
