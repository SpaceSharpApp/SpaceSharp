using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>The filter drawer's two charts: a scan's bytes by file size and by file age, and the handles under them.</summary>
public class FileSpreadTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Bytes_are_added_up_by_the_size_of_each_file()
    {
        FsNode root = TestTree.Dir(@"C:\");
        TestTree.File(root, "tiny.txt", 500, modified: Now);
        TestTree.File(root, "small.txt", 2048, modified: Now);
        FsNode sub = TestTree.Dir("Sub", root);
        TestTree.File(sub, "also-small.txt", 4096, modified: Now);
        TestTree.File(sub, "big.iso", 3L << 30, modified: Now);

        FileSpread spread = FileSpreads.Compute(TestTree.Finish(root), SizeMeasure.FileSize, Now)!;

        Assert.Equal(10, spread.BySize.Length);
        Assert.Equal(500, spread.BySize[0]);
        Assert.Equal(2048 + 4096, spread.BySize[1]);
        Assert.Equal(3L << 30, spread.BySize[7]);
        Assert.Equal(500 + 2048 + 4096 + (3L << 30), spread.BySize.Sum());
    }

    [Fact]
    public void Bytes_are_added_up_by_how_long_ago_each_file_changed()
    {
        FsNode root = TestTree.Dir(@"C:\");
        TestTree.File(root, "today.txt", 10, modified: Now.AddHours(-1));
        TestTree.File(root, "two-months.txt", 20, modified: Now.AddDays(-60));
        TestTree.File(root, "three-years.txt", 40, modified: Now.AddDays(-3 * 365));
        TestTree.File(root, "ancient.txt", 80, modified: Now.AddDays(-9 * 365));
        TestTree.File(root, "from-the-future.txt", 160, modified: Now.AddDays(5));

        FileSpread spread = FileSpreads.Compute(TestTree.Finish(root), SizeMeasure.FileSize, Now)!;

        Assert.Equal(7, spread.ByAge.Length);
        Assert.Equal(10 + 160, spread.ByAge[0]);
        Assert.Equal(20, spread.ByAge[1]);
        Assert.Equal(40, spread.ByAge[5]);
        Assert.Equal(80, spread.ByAge[6]);
    }

    [Fact]
    public void A_file_with_no_date_counts_for_size_but_not_for_age()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode file = TestTree.File(root, "undated.bin", 100);
        file.LastWriteUtc = default;

        FileSpread spread = FileSpreads.Compute(TestTree.Finish(root), SizeMeasure.FileSize, Now)!;

        Assert.Equal(100, spread.BySize.Sum());
        Assert.Equal(0, spread.ByAge.Sum());
    }

    [Fact]
    public void A_stopped_walk_gives_no_spread()
    {
        FsNode root = TestTree.Dir(@"X:\");
        for (int i = 0; i < 10000; i++)
        {
            TestTree.File(root, "file_" + i, 10);
        }
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.Null(FileSpreads.Compute(TestTree.Finish(root), SizeMeasure.FileSize, Now, cancel.Token));
    }

    [Fact]
    public void No_bounds_put_the_handles_at_the_two_ends()
    {
        Assert.Equal((0, 10), FileSpreads.Places(FileSpreads.SizeEdges, null, null));
        Assert.Equal((0, 7), FileSpreads.Places(FileSpreads.AgeEdges, null, null));
    }

    [Fact]
    public void A_bound_on_an_edge_puts_its_handle_on_that_edge()
    {
        Assert.Equal((4, 10), FileSpreads.Places(FileSpreads.SizeEdges, 1L << 20, null));
        Assert.Equal((0, 7), FileSpreads.Places(FileSpreads.SizeEdges, null, 1L << 30));
        Assert.Equal((6, 8), FileSpreads.Places(FileSpreads.SizeEdges, 100L << 20, 10L << 30));
        Assert.Equal((4, 7), FileSpreads.Places(FileSpreads.AgeEdges, 365, null));
        Assert.Equal((0, 1), FileSpreads.Places(FileSpreads.AgeEdges, null, 30));
    }

    [Fact]
    public void A_bound_between_two_edges_keeps_the_whole_class_it_falls_in()
    {
        Assert.Equal((6, 10), FileSpreads.Places(FileSpreads.SizeEdges, 500L << 20, null));
        Assert.Equal((0, 7), FileSpreads.Places(FileSpreads.SizeEdges, null, 500L << 20));
        Assert.Equal((0, 1), FileSpreads.Places(FileSpreads.AgeEdges, null, 7));
    }

    [Fact]
    public void The_high_handle_stays_right_of_the_low_one_whatever_the_bounds()
    {
        Assert.Equal((7, 8), FileSpreads.Places(FileSpreads.SizeEdges, 1L << 30, 1L << 20));
        Assert.Equal((9, 10), FileSpreads.Places(FileSpreads.SizeEdges, 500L << 30, null));
    }

    [Fact]
    public void Handle_places_give_back_the_edges_and_the_ends_give_no_bound()
    {
        Assert.Equal((null, null), FileSpreads.Bounds(FileSpreads.SizeEdges, 0, 10));
        Assert.Equal((1L << 20, null), FileSpreads.Bounds(FileSpreads.SizeEdges, 4, 10));
        Assert.Equal((100L << 20, 10L << 30), FileSpreads.Bounds(FileSpreads.SizeEdges, 6, 8));
        Assert.Equal((365, 1825), FileSpreads.Bounds(FileSpreads.AgeEdges, 4, 6));
    }

    [Fact]
    public void Places_and_bounds_agree_for_every_pair_of_edges()
    {
        for (int low = 0; low < 10; low++)
        {
            for (int high = low + 1; high <= 10; high++)
            {
                (long? atLeast, long? below) = FileSpreads.Bounds(FileSpreads.SizeEdges, low, high);

                Assert.Equal((low, high), FileSpreads.Places(FileSpreads.SizeEdges, atLeast, below));
            }
        }
    }
}
