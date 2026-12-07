using SpaceSharp.Layout;
using SpaceSharp.Models;

namespace SpaceSharp.Tests;

public class GroupingTests
{
    private const double Below = 30 * 22;   // treemap GroupBelowArea
    private const double Visible = 10 * 10; // treemap VisibleArea

    private static FsNode Folder(params long[] sizes)
    {
        FsNode dir = TestTree.Dir(@"C:\photos");
        for (int i = 0; i < sizes.Length; i++)
        {
            TestTree.File(dir, $"f{i}", sizes[i]);
        }
        return TestTree.Finish(dir);
    }

    [Fact]
    public void CutoffIsTheFirstChildUnderTheBudget()
    {
        FsNode dir = Folder(1000, 800, 50, 40, 10);
        Assert.Equal(2, Grouping.Cutoff(dir.Children, SizeMeasure.FileSize, 1, Below));
    }

    [Fact]
    public void CutoffIsTheCountWhenEveryChildIsBigEnough()
    {
        FsNode dir = Folder(5000, 4000, 3000);
        Assert.Equal(3, Grouping.Cutoff(dir.Children, SizeMeasure.FileSize, 1, Below));
    }

    [Fact]
    public void CutoffIsZeroWhenNoChildIsBigEnough()
    {
        FsNode dir = Folder(100, 90, 80);
        Assert.Equal(0, Grouping.Cutoff(dir.Children, SizeMeasure.FileSize, 1, Below));
    }

    [Fact]
    public void CutoffUsesTheRequestedMeasure()
    {
        FsNode dir = TestTree.Dir(@"C:\x");
        TestTree.File(dir, "sparse", size: 10, allocated: 5000);
        TestTree.File(dir, "plain", size: 2000, allocated: 2000);
        TestTree.Finish(dir);
        Assert.Equal(1, Grouping.Cutoff(dir.Children, SizeMeasure.FileSize, 1, Below));
        dir.SortBy(SizeMeasure.SizeOnDisk);
        Assert.Equal(2, Grouping.Cutoff(dir.Children, SizeMeasure.SizeOnDisk, 1, Below));
    }

    [Fact]
    public void BadBudgetsGroupEverything()
    {
        FsNode dir = Folder(1000, 800);
        Assert.Equal(0, Grouping.Cutoff(dir.Children, SizeMeasure.FileSize, 0, Below));
        Assert.Equal(0, Grouping.Cutoff(dir.Children, SizeMeasure.FileSize, double.NaN, Below));
        Assert.Equal(0, Grouping.Cutoff(dir.Children, SizeMeasure.FileSize, double.PositiveInfinity, Below));
    }

    [Fact]
    public void OnScreenMergesEverythingInATinyFolder()
    {
        FsNode dir = Folder(Enumerable.Repeat(1_000_000L, 1000).ToArray());
        Assert.Equal(0, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, dir.Size, 40, 40, Visible));
    }

    [Fact]
    public void OnScreenOpensAnEqualSizedFolderThatFillsTheWindow()
    {
        FsNode dir = Folder(Enumerable.Repeat(10_000_000L, 1998).ToArray());
        Assert.Equal(1998, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, dir.Size, 1300, 1250, Visible));   // about 525 px each
        Assert.Equal(0, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, dir.Size, 300, 300, Visible));
    }

    [Fact]
    public void OnScreenShowsTheLargestOnesWhenThereIsRoom()
    {
        // a child needs about 95 KB
        FsNode dir = Folder(400_000_000, 300_000_000, 200_000_000, 100_000_000, 90_000, 80_000);
        Assert.Equal(4, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, dir.Size, 1024, 1024, Visible));
    }

    [Fact]
    public void OnScreenCutsOnlyWhenTheAreaDoubles()
    {
        // area rounds down to a power of two, so the cut moves at 512 px
        FsNode dir = Folder(250, 250, 250, 250);
        Assert.Equal(0, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, dir.Size, 21, 21, Visible));  // 441 -> 256
        Assert.Equal(0, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, dir.Size, 22, 22, Visible));  // 484 -> 256
        Assert.Equal(4, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, dir.Size, 23, 23, Visible));  // 529 -> 512
    }

    [Fact]
    public void OnScreenWithNoRoomOrNoSizeGroupsEverything()
    {
        FsNode dir = Folder(100, 100);
        Assert.Equal(0, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, dir.Size, 0, 40, Visible));
        Assert.Equal(0, Grouping.CutoffOnScreen(dir.Children, SizeMeasure.FileSize, 0, 40, 40, Visible));
    }

    /// <summary>One large box on the left and a 42 px column down the right edge, cut into the given heights from the top.</summary>
    /// <param name="heights">The height of each box in the column, top to bottom; zero stands for a child that got no box.</param>
    /// <returns>The large box first, then the column's boxes in order.</returns>
    private static LayoutRect[] ColumnBeside(params double[] heights)
    {
        var rects = new List<LayoutRect> { new(0, 0, 1088, 870) };
        double y = 0;
        foreach (double height in heights)
        {
            rects.Add(height > 0 ? new LayoutRect(1088, y, 42, height) : LayoutRect.Empty);
            y += height;
        }
        return rects.ToArray();
    }

    [Fact]
    public void ThinTailFindsLeftoversBesideOneLargeChild()
    {
        Assert.Equal(1, Grouping.ThinTail(ColumnBeside(306, 184, 153, 92, 61, 43, 31)));
    }

    [Fact]
    public void ThinTailLeavesAColumnOfSquarishBoxesAlone()
    {
        // forty boxes of 42 by 21.75 are small, but none of them is a sliver
        Assert.Equal(-1, Grouping.ThinTail(ColumnBeside(Enumerable.Repeat(21.75, 40).ToArray())));
    }

    [Fact]
    public void ThinTailNeedsTwoBoxesToFold()
    {
        Assert.Equal(-1, Grouping.ThinTail(ColumnBeside(870)));
        Assert.Equal(-1, Grouping.ThinTail(Array.Empty<LayoutRect>()));
    }

    [Fact]
    public void ThinTailLeavesALargeShareAlone()
    {
        // the right column holds a third of the folder: a real part of it, not leftovers
        LayoutRect[] rects = { new(0, 0, 800, 870), new(800, 0, 400, 500), new(800, 500, 400, 370) };
        Assert.Equal(-1, Grouping.ThinTail(rects));
    }

    [Fact]
    public void ThinTailSkipsAChildWithoutABox()
    {
        Assert.Equal(1, Grouping.ThinTail(ColumnBeside(400, 300, 170, 0)));
    }

    [Fact]
    public void ThinTailIsTheSameAtAnyZoom()
    {
        LayoutRect[] rects = ColumnBeside(306, 184, 153, 92, 61, 43, 31);
        LayoutRect[] zoomed = rects.Select(rect => new LayoutRect(rect.X * 7, rect.Y * 7, rect.Width * 7, rect.Height * 7)).ToArray();
        Assert.Equal(Grouping.ThinTail(rects), Grouping.ThinTail(zoomed));
    }
}
