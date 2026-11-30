using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The dotted background shown during a file-table scan when the moving boxes are turned off.</summary>
public class DotLatticeTests
{
    [Fact]
    public void Dots_stay_inside_the_area()
    {
        var dots = DotLattice.Centers(400, 300, 40).ToList();

        Assert.NotEmpty(dots);
        Assert.All(dots, dot => Assert.InRange(dot.X, 0, 400));
        Assert.All(dots, dot => Assert.InRange(dot.Y, 0, 300));
    }

    [Fact]
    public void Every_second_row_is_shifted_half_a_step()
    {
        var dots = DotLattice.Centers(400, 300, 40).ToList();
        double firstRow = dots[0].Y;
        double secondRow = dots.First(dot => dot.Y > firstRow).Y;

        Assert.Equal(20, secondRow - firstRow, 6);
        Assert.Equal(20, dots.First(dot => dot.Y == secondRow).X - dots.First(dot => dot.Y == firstRow).X, 6);
        Assert.Equal(40, dots[1].X - dots[0].X, 6);
    }

    [Fact]
    public void A_wider_spacing_gives_fewer_dots()
    {
        Assert.True(DotLattice.Centers(800, 600, 40).Count() > DotLattice.Centers(800, 600, 80).Count());
    }

    [Fact]
    public void No_area_or_no_spacing_gives_no_dots()
    {
        Assert.Empty(DotLattice.Centers(0, 300, 40));
        Assert.Empty(DotLattice.Centers(400, 0, 40));
        Assert.Empty(DotLattice.Centers(400, 300, 0));
    }
}
