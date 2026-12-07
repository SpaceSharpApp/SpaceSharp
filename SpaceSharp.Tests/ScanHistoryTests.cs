using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

public class ScanHistoryTests
{
    private const long GB = 1L << 30;
    private static readonly DateTime Start = new(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);

    private static ScanPoint Point(double day, long usedGigabytes) => new(Start.AddDays(day), usedGigabytes * GB, (1000 - usedGigabytes) * GB, 1000);

    [Fact]
    public void ALineReadsBackTheSame()
    {
        ScanPoint point = Point(3.5, 412);
        Assert.Equal(new[] { point }, ScanHistory.Parse(new[] { ScanHistory.Line(point) }));
    }

    [Fact]
    public void ALineThatCannotBeReadIsSkipped()
    {
        string good = ScanHistory.Line(Point(1, 400));
        List<ScanPoint> read = ScanHistory.Parse(new[] { "", "not a line", "1\t2\t3", "x\t1\t2\t3", "-5\t1\t2\t3", good });
        Assert.Equal(new[] { Point(1, 400) }, read);
    }

    [Fact]
    public void ScansAreKeptOldestFirstWhateverOrderTheyArrive()
    {
        List<ScanPoint> history = ScanHistory.Merge(ScanHistory.Merge(new[] { Point(5, 410) }, Point(1, 400)), Point(3, 405));
        Assert.Equal(new[] { Point(1, 400), Point(3, 405), Point(5, 410) }, history);
    }

    [Fact]
    public void AScanFromTheSameMomentReplacesTheOneThatWasThere()
    {
        List<ScanPoint> history = ScanHistory.Merge(new[] { Point(1, 400), Point(2, 401) }, Point(2, 450));
        Assert.Equal(new[] { Point(1, 400), Point(2, 450) }, history);
    }

    [Fact]
    public void AFullHistoryDropsItsOldestScan()
    {
        IReadOnlyList<ScanPoint> history = Array.Empty<ScanPoint>();
        for (int day = 0; day <= ScanHistory.MostPoints; day++)
        {
            history = ScanHistory.Merge(history, Point(day, 400));
        }
        Assert.Equal(ScanHistory.MostPoints, history.Count);
        Assert.Equal(Point(1, 400), history[0]);
    }

    [Fact]
    public void TheRangeIsWiderThanTheSizesAndNeverEmpty()
    {
        (long low, long high) = ScanHistory.Range(new[] { Point(0, 400), Point(1, 420) });
        Assert.True(low < 400 * GB && high > 420 * GB);

        (long flatLow, long flatHigh) = ScanHistory.Range(new[] { Point(0, 400), Point(1, 400) });
        Assert.True(flatLow < 400 * GB && flatHigh > 400 * GB);
        Assert.Equal((0L, 1L), ScanHistory.Range(Array.Empty<ScanPoint>()));
    }

    [Fact]
    public void TheChartRunsLeftToRightByTimeAndUpBySize()
    {
        List<(double X, double Y)> plotted = ScanHistory.Plot(new[] { Point(0, 400), Point(1, 420), Point(4, 410) }, 300, 100);
        Assert.Equal(0, plotted[0].X);
        Assert.Equal(75, plotted[1].X);
        Assert.Equal(300, plotted[2].X);
        // The fullest scan is the highest, so it has the smallest Y, and every point is inside the chart.
        Assert.True(plotted[1].Y < plotted[2].Y && plotted[2].Y < plotted[0].Y);
        Assert.True(plotted.All(point => point.Y > 0 && point.Y < 100));
    }

    [Fact]
    public void ASingleScanSitsInTheMiddle()
    {
        List<(double X, double Y)> plotted = ScanHistory.Plot(new[] { Point(0, 400) }, 300, 100);
        Assert.Equal(150, plotted[0].X);
        Assert.True(plotted[0].Y > 0 && plotted[0].Y < 100);
        Assert.Empty(ScanHistory.Plot(Array.Empty<ScanPoint>(), 300, 100));
    }

    [Fact]
    public void TheDaysUntilFullFollowThePaceOfTheHistory()
    {
        // 20 GB in 10 days is 2 GB a day; 100 GB free lasts 50 days.
        Assert.Equal(50, ScanHistory.DaysUntilFull(new[] { Point(0, 400), Point(10, 420) }, 100 * GB));
    }

    [Fact]
    public void NoPaceIsGivenWithoutADayOfHistoryOrWithoutGrowth()
    {
        Assert.Null(ScanHistory.DaysUntilFull(new[] { Point(0, 400) }, 100 * GB));
        Assert.Null(ScanHistory.DaysUntilFull(new[] { Point(0, 400), Point(0.5, 420) }, 100 * GB));
        Assert.Null(ScanHistory.DaysUntilFull(new[] { Point(0, 420), Point(10, 400) }, 100 * GB));
        Assert.Null(ScanHistory.DaysUntilFull(new[] { Point(0, 400), Point(10, 420) }, 0));
    }

    [Fact]
    public void AHistoryIsWrittenToItsFileAndReadBack()
    {
        string folder = Path.Combine(Path.GetTempPath(), "spacesharp-history-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder, "C.history");
        try
        {
            Assert.Empty(ScanHistory.Load(path));
            ScanHistory.Add(path, Point(1, 400), Point(2, 405));
            ScanHistory.Add(path, Point(3, 410));
            Assert.Equal(new[] { Point(1, 400), Point(2, 405), Point(3, 410) }, ScanHistory.Load(path));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void TheSampleHistoryEndsWithTheTwoScansThatAreCompared()
    {
        (FsNode root, ScanFileInfo info, ScanFileInfo baseline, ScanComparison _) = MockSystem.Build(@"C:\");
        IReadOnlyList<ScanPoint> history = MockSystem.History(root, info, baseline);

        Assert.True(history.Count >= 5);
        Assert.Equal(history.OrderBy(point => point.ScannedUtc).ToList(), history.ToList());
        Assert.Equal(baseline.ScannedUtc, history[^2].ScannedUtc);
        Assert.Equal(root.BaselineSize, history[^2].UsedBytes);
        Assert.Equal(info.ScannedUtc, history[^1].ScannedUtc);
        Assert.Equal(info.Bytes, history[^1].UsedBytes);
    }
}
