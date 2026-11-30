using SpaceSharp.Layout;

namespace SpaceSharp.Tests;

/// <summary>The rectangle the map is laid out in: its edges, what counts as inside it, and where two of them overlap.</summary>
public class LayoutRectTests
{
    [Fact]
    public void TheEdgesAndAreaComeFromThePositionAndSize()
    {
        var rect = new LayoutRect(10, 20, 300, 200);

        Assert.Equal((10, 20, 310, 220), (rect.Left, rect.Top, rect.Right, rect.Bottom));
        Assert.Equal(60000, rect.Area);
    }

    [Theory]
    [InlineData(10, 20, true)]        // the left and top edges belong to the rectangle
    [InlineData(309.9, 219.9, true)]
    [InlineData(310, 100, false)]     // the right and bottom edges belong to its neighbor
    [InlineData(100, 220, false)]
    [InlineData(9.9, 100, false)]
    [InlineData(100, 19.9, false)]
    public void APointIsInsideFromTheLeftAndTopEdgeUpToButNotOnTheRightAndBottom(double x, double y, bool inside)
    {
        Assert.Equal(inside, new LayoutRect(10, 20, 300, 200).Contains(x, y));
    }

    [Theory]
    [InlineData(0, 100, true)]
    [InlineData(100, 0, true)]
    [InlineData(-1, 100, true)]
    [InlineData(0.5, 0.5, false)]
    public void ARectangleWithNoWidthOrNoHeightIsEmpty(double width, double height, bool empty)
    {
        Assert.Equal(empty, new LayoutRect(0, 0, width, height).IsEmpty);
    }

    [Fact]
    public void TwoRectanglesIntersectInTheAreaTheyShare()
    {
        var first = new LayoutRect(0, 0, 100, 100);

        Assert.Equal(new LayoutRect(50, 60, 50, 40), LayoutRect.Intersect(first, new LayoutRect(50, 60, 200, 200)));
        Assert.Equal(new LayoutRect(20, 20, 10, 10), LayoutRect.Intersect(first, new LayoutRect(20, 20, 10, 10)));   // one inside the other
    }

    [Fact]
    public void RectanglesThatOnlyTouchOrAreApartDoNotIntersect()
    {
        var first = new LayoutRect(0, 0, 100, 100);

        Assert.Equal(LayoutRect.Empty, LayoutRect.Intersect(first, new LayoutRect(100, 0, 50, 100)));   // side by side
        Assert.Equal(LayoutRect.Empty, LayoutRect.Intersect(first, new LayoutRect(0, 100, 100, 50)));   // one above the other
        Assert.Equal(LayoutRect.Empty, LayoutRect.Intersect(first, new LayoutRect(300, 300, 10, 10)));
        Assert.True(LayoutRect.Empty.IsEmpty);
    }
}
