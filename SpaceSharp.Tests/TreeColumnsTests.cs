using SpaceSharp.Layout;

namespace SpaceSharp.Tests;

public class TreeColumnsTests
{
    private const double Wide = 1400;

    private static TreeColumn[] Order(TreeColumns columns) => columns.Order.ToArray();

    [Fact]
    public void TheColumnsStartInOrderWithTheShareNextToTheName()
    {
        var columns = new TreeColumns();
        Assert.Equal(new[] { TreeColumn.Name, TreeColumn.Share, TreeColumn.Size, TreeColumn.Files, TreeColumn.Folders, TreeColumn.Modified }, Order(columns));
        Assert.True(columns.IsDefault);
    }

    [Fact]
    public void TheShareColumnTakesTheRoomTheOthersLeave()
    {
        var columns = new TreeColumns();
        double[] widths = columns.Fit(Wide);
        Assert.Equal(Wide, widths.Sum() + TreeColumns.Spacing * (TreeColumns.Count - 1));
        Assert.Equal(380, widths[0]);
        Assert.Equal(Wide - 380 - 100 - 80 - 80 - 110 - 5 * TreeColumns.Spacing, widths[1]);
    }

    [Fact]
    public void InANarrowTableTheNameGivesWayBeforeTheShareBar()
    {
        var columns = new TreeColumns();
        double[] widths = columns.Fit(900);
        Assert.Equal(TreeColumns.FillMin, widths[1]);
        Assert.Equal(900, widths.Sum() + TreeColumns.Spacing * (TreeColumns.Count - 1));
        Assert.True(widths[0] < 380 && widths[0] >= TreeColumns.MinWidth(TreeColumn.Name));
    }

    [Fact]
    public void BeforeTheFirstLayoutEveryColumnHasItsOwnWidth()
    {
        double[] widths = new TreeColumns().Fit(0);
        Assert.Equal(new double[] { 380, TreeColumns.FillMin, 100, 80, 80, 110 }, widths);
    }

    [Fact]
    public void AResizeStaysBetweenTheNarrowestAndTheWidest()
    {
        var columns = new TreeColumns();
        Assert.True(columns.Resize(TreeColumn.Size, 5, Wide));
        Assert.Equal(TreeColumns.MinWidth(TreeColumn.Size), columns.Width(TreeColumn.Size));
        Assert.True(columns.Resize(TreeColumn.Size, 5000, 0));
        Assert.Equal(TreeColumns.MaxWidth(TreeColumn.Size), columns.Width(TreeColumn.Size));
        Assert.False(columns.Resize(TreeColumn.Size, 9000, 0));
    }

    [Fact]
    public void AResizeLeavesTheShareBarItsRoom()
    {
        var columns = new TreeColumns();
        columns.Resize(TreeColumn.Name, 1500, Wide);
        double[] widths = columns.Fit(Wide);
        Assert.Equal(TreeColumns.FillMin, widths[1]);
        Assert.Equal(columns.Width(TreeColumn.Name), widths[0]);
    }

    [Fact]
    public void TheShareColumnHasNoWidthToSet()
    {
        var columns = new TreeColumns();
        Assert.False(columns.Resize(TreeColumn.Share, 400, Wide));
        Assert.True(columns.IsDefault);
    }

    [Fact]
    public void AnEdgeLeftOfTheShareColumnResizesTheColumnBeforeIt()
    {
        var columns = new TreeColumns();
        double[] widths = columns.Fit(Wide);
        (TreeColumn Column, int Direction)? grip = columns.GripAt(widths[0] + TreeColumns.Spacing / 2, widths);
        Assert.Equal((TreeColumn.Name, 1), grip);
    }

    [Fact]
    public void AnEdgeRightOfTheShareColumnResizesTheColumnAfterIt()
    {
        var columns = new TreeColumns();
        double[] widths = columns.Fit(Wide);
        double afterShare = widths[0] + widths[1] + TreeColumns.Spacing * 1.5;
        Assert.Equal((TreeColumn.Size, -1), columns.GripAt(afterShare, widths));
        double afterSize = afterShare + widths[2] + TreeColumns.Spacing;
        Assert.Equal((TreeColumn.Files, -1), columns.GripAt(afterSize, widths));
    }

    [Fact]
    public void TheMiddleOfAHeaderIsNoEdge()
    {
        var columns = new TreeColumns();
        double[] widths = columns.Fit(Wide);
        Assert.Null(columns.GripAt(widths[0] / 2, widths));
        Assert.Null(columns.GripAt(Wide - 2, widths));
    }

    [Fact]
    public void APointBelongsToTheColumnItIsOver()
    {
        var columns = new TreeColumns();
        double[] widths = columns.Fit(Wide);
        Assert.Equal(TreeColumn.Name, columns.ColumnAt(10, widths));
        Assert.Equal(TreeColumn.Share, columns.ColumnAt(widths[0] + TreeColumns.Spacing + 10, widths));
        Assert.Equal(TreeColumn.Modified, columns.ColumnAt(Wide - 10, widths));
        Assert.Equal(TreeColumn.Modified, columns.ColumnAt(Wide + 500, widths));
        Assert.Equal(TreeColumn.Name, columns.ColumnAt(-50, widths));
    }

    [Fact]
    public void AColumnDropsBeforeTheFirstColumnWhoseMiddleIsPastThePointer()
    {
        var columns = new TreeColumns();
        double[] widths = columns.Fit(Wide);
        Assert.Equal(0, columns.GapAt(10, widths));
        Assert.Equal(1, columns.GapAt(widths[0] / 2 + 1, widths));
        Assert.Equal(TreeColumns.Count, columns.GapAt(Wide - 5, widths));
    }

    [Fact]
    public void MovingAColumnPutsItInTheGapAndKeepsTheOthersInOrder()
    {
        var columns = new TreeColumns();
        Assert.True(columns.Move(TreeColumn.Modified, 1));
        Assert.Equal(new[] { TreeColumn.Name, TreeColumn.Modified, TreeColumn.Share, TreeColumn.Size, TreeColumn.Files, TreeColumn.Folders }, Order(columns));
        Assert.True(columns.Move(TreeColumn.Name, TreeColumns.Count));
        Assert.Equal(TreeColumn.Name, columns.Order[^1]);
        Assert.False(columns.IsDefault);
    }

    [Fact]
    public void TheGapsOnEitherSideOfAColumnLeaveItWhereItIs()
    {
        var columns = new TreeColumns();
        Assert.False(columns.Move(TreeColumn.Size, 2));
        Assert.False(columns.Move(TreeColumn.Size, 3));
        Assert.True(columns.IsDefault);
    }

    [Fact]
    public void TheDropMarkIsDrawnInTheMiddleOfAGapAndAtTheEdges()
    {
        var columns = new TreeColumns();
        double[] widths = columns.Fit(Wide);
        Assert.Equal(0, columns.GapOffset(0, widths));
        Assert.Equal(widths[0] + TreeColumns.Spacing / 2, columns.GapOffset(1, widths));
        Assert.Equal(Wide, columns.GapOffset(TreeColumns.Count, widths));
    }

    [Fact]
    public void TheColumnsComeBackFromTheirText()
    {
        var columns = new TreeColumns();
        columns.Move(TreeColumn.Share, TreeColumns.Count);
        columns.Resize(TreeColumn.Name, 512, 0);
        columns.Resize(TreeColumn.Files, 64, 0);

        TreeColumns read = TreeColumns.Parse(columns.ToString());
        Assert.Equal(Order(columns), Order(read));
        Assert.Equal(512, read.Width(TreeColumn.Name));
        Assert.Equal(64, read.Width(TreeColumn.Files));
        Assert.Equal(columns.ToString(), read.ToString());
    }

    [Fact]
    public void TheTextDoesNotDependOnTheLanguage()
    {
        System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("nb-NO");
            Assert.Equal("Name:380,Share,Size:100,Files:80,Folders:80,Modified:110", new TreeColumns().ToString());
            Assert.Equal(412, TreeColumns.Parse("Name:412.4").Width(TreeColumn.Name));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void TextThatCannotBeReadStillGivesAWholeTable()
    {
        Assert.True(TreeColumns.Parse(null).IsDefault);
        Assert.True(TreeColumns.Parse("  ").IsDefault);

        TreeColumns read = TreeColumns.Parse("Size:90,Bogus:40,Size:300,Name:1,7,Files:x,Modified:NaN");
        Assert.Equal(TreeColumns.Count, read.Order.Count);
        Assert.Equal(TreeColumns.Count, read.Order.Distinct().Count());
        Assert.Equal(new[] { TreeColumn.Size, TreeColumn.Name, TreeColumn.Files, TreeColumn.Modified, TreeColumn.Share, TreeColumn.Folders }, Order(read));
        Assert.Equal(90, read.Width(TreeColumn.Size));
        Assert.Equal(TreeColumns.MinWidth(TreeColumn.Name), read.Width(TreeColumn.Name));
        Assert.Equal(80, read.Width(TreeColumn.Files));
        Assert.Equal(110, read.Width(TreeColumn.Modified));
    }

    [Fact]
    public void ResetPutsEveryColumnBack()
    {
        var columns = new TreeColumns();
        columns.Move(TreeColumn.Size, 0);
        columns.Resize(TreeColumn.Name, 600, 0);
        columns.Reset();
        Assert.True(columns.IsDefault);
    }
}
