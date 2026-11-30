using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>Which steps of a long path the breadcrumbs show.</summary>
public class CrumbTrailTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    public void APathThatFitsIsShownWhole(int count)
    {
        Assert.Equal(Enumerable.Range(0, count).Select(index => (int?)index), CrumbTrail.Shown(count));
    }

    [Fact]
    public void ALongerPathKeepsTheRootAGapAndTheLastThree()
    {
        Assert.Equal(new int?[] { 0, null, 2, 3, 4 }, CrumbTrail.Shown(5));
        Assert.Equal(new int?[] { 0, null, 6, 7, 8 }, CrumbTrail.Shown(9));
    }

    [Fact]
    public void TheLimitCanBeSet()
    {
        Assert.Equal(new int?[] { 0, null, 5, 6 }, CrumbTrail.Shown(7, most: 3));
        Assert.Equal(new int?[] { 0, 1, 2, 3, 4, 5 }, CrumbTrail.Shown(6, most: 6));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-3)]
    public void TheRootAndTheFolderOnScreenAreAlwaysShown(int most)
    {
        // A limit under two is taken as two: the root to go back to and the folder the map shows.
        Assert.Equal(new int?[] { 0, null, 9 }, CrumbTrail.Shown(10, most));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void APathWithoutStepsShowsNothing(int count)
    {
        Assert.Empty(CrumbTrail.Shown(count));
    }
}
