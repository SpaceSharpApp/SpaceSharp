using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The Statistics view's report: counts, size classes, kinds, ages and extensions, with the filters and labels its bars use.</summary>
public class StatisticsTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);

    private static FsNode Sample()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode pictures = TestTree.Dir("Pictures", root);
        FsNode deep = TestTree.Dir("Deep", TestTree.Dir("Deeper", pictures));
        TestTree.Dir("Empty", root);
        TestTree.File(pictures, "a.jpg", 3000, allocated: 4096, modified: Now.AddDays(-2));
        TestTree.File(pictures, "b.jpg", 1500, allocated: 4096, modified: Now.AddDays(-400));
        TestTree.File(deep, "movie.mp4", 5_000_000, modified: Now.AddDays(-3 * 365));
        TestTree.File(root, "empty.txt", 0, allocated: 0, modified: Now.AddHours(-1));
        TestTree.Finish(root);
        return root;
    }

    [Fact]
    public void ClassesAreDoublings()
    {
        Assert.Equal(0, StatisticsReport.ClassOf(0));
        Assert.Equal(1, StatisticsReport.ClassOf(1));
        Assert.Equal(2, StatisticsReport.ClassOf(2));
        Assert.Equal(2, StatisticsReport.ClassOf(3));
        Assert.Equal(11, StatisticsReport.ClassOf(1024));
        Assert.Equal(11, StatisticsReport.ClassOf(2047));
        Assert.Equal(1024, StatisticsReport.ClassMin(11));
        Assert.Equal(2048, StatisticsReport.ClassMax(11));
    }

    [Fact]
    public void TheFirstTwoClassesAreEmptyFilesAndOneByteFiles()
    {
        // Class 0 holds the empty files alone and class 1 the one-byte files; each class runs from its minimum up to, not including, its maximum.
        Assert.Equal((0, 1), (StatisticsReport.ClassMin(0), StatisticsReport.ClassMax(0)));
        Assert.Equal((1, 2), (StatisticsReport.ClassMin(1), StatisticsReport.ClassMax(1)));
        Assert.Equal((2, 4), (StatisticsReport.ClassMin(2), StatisticsReport.ClassMax(2)));
        Assert.Equal(0, StatisticsReport.ClassOf(-5));   // a negative size is treated as empty
    }

    /// <summary>Each age class starts at its limit and ends just before the next one's.</summary>
    /// <param name="daysAgo">How long before now the file was written.</param>
    /// <param name="expected">Its class.</param>
    [Theory]
    [InlineData(0, StatAge.Today)]
    [InlineData(0.99, StatAge.Today)]
    [InlineData(1, StatAge.ThisWeek)]
    [InlineData(6.99, StatAge.ThisWeek)]
    [InlineData(7, StatAge.ThisMonth)]
    [InlineData(29.99, StatAge.ThisMonth)]
    [InlineData(30, StatAge.ThisYear)]
    [InlineData(364.99, StatAge.ThisYear)]
    [InlineData(365, StatAge.OneToTwoYears)]
    [InlineData(729.99, StatAge.OneToTwoYears)]
    [InlineData(730, StatAge.TwoToFiveYears)]
    [InlineData(1824.99, StatAge.TwoToFiveYears)]
    [InlineData(1825, StatAge.Older)]
    [InlineData(-3, StatAge.Today)]       // written "in the future": a clock that was wrong, counted as today
    public void AgeOfSortsAWriteTimeIntoItsClass(double daysAgo, StatAge expected)
    {
        Assert.Equal(expected, StatisticsReport.AgeOf(Now.AddDays(-daysAgo), Now));
    }

    [Fact]
    public void AFileWithNoWriteTimeCountsAsOlder()
    {
        Assert.Equal(StatAge.Older, StatisticsReport.AgeOf(DateTime.MinValue, Now));
    }

    /// <summary>The report on <see cref="Sample"/>, by file size and with nothing to compare to.</summary>
    /// <returns>The report.</returns>
    private static StatisticsReport SampleReport() => StatisticsReport.Compute(Sample(), SizeMeasure.FileSize, Now, null);

    [Fact]
    public void ReportCountsFilesFoldersAndBytes()
    {
        StatisticsReport report = SampleReport();

        Assert.Equal(4, report.Files);
        Assert.Equal(4, report.Folders);                 // Pictures, Deeper, Deep and Empty; the root is not counted
        Assert.Equal(3000 + 1500 + 5_000_000, report.Bytes);
        Assert.Equal("movie.mp4", report.Largest!.Name);
        Assert.Null(report.PreviousBytes);               // nothing to compare with
    }

    [Fact]
    public void ReportCountsWhatIsSmallOrEmpty()
    {
        StatisticsReport report = SampleReport();

        Assert.Equal(1, report.EmptyFolders);
        Assert.Equal(1, report.ZeroByteFiles);
        Assert.Equal(3, report.TinyFiles);               // empty.txt, b.jpg and a.jpg are under 4 KB
        Assert.Equal((4096 - 3000) + (4096 - 1500), report.SlackBytes);
    }

    [Fact]
    public void ReportFindsTheDeepestFolderAndTheMedianFile()
    {
        StatisticsReport report = SampleReport();

        Assert.Equal(3, report.MaxDepth);                // Pictures, Deeper, Deep
        Assert.Equal("Deep", report.Deepest!.Name);
        Assert.Equal((1500 + 3000) / 2, report.MedianBytes);   // of 0, 1500, 3000 and 5,000,000
    }

    [Fact]
    public void ReportSortsFilesIntoSizeClassesSplitByKind()
    {
        StatisticsReport report = SampleReport();

        Assert.Equal(StatisticsReport.ClassOf(5_000_000) + 1, report.Classes.Count);   // every class up to the largest file's
        Assert.Equal(1, report.Classes[0].Files);                                      // empty.txt
        Assert.Equal(1, report.Classes[StatisticsReport.ClassOf(1500)].Files);         // b.jpg, 1 to 2 KB
        Assert.Equal(1, report.Classes[StatisticsReport.ClassOf(3000)].Files);         // a.jpg, 2 to 4 KB
        Assert.Equal(1, report.Classes[StatisticsReport.ClassOf(5_000_000)].Files);    // movie.mp4
        Assert.Equal(4, report.Classes.Sum(sizeClass => sizeClass.Files));
        Assert.Equal(3000, report.Classes[StatisticsReport.ClassOf(3000)].KindBytes[(int)FileCategory.Images]);
        Assert.Equal(0, report.Classes[StatisticsReport.ClassOf(3000)].KindBytes[(int)FileCategory.Video]);
    }

    [Fact]
    public void ReportRanksKindsAndExtensionsBySize()
    {
        StatisticsReport report = SampleReport();

        Assert.Equal(FileCategory.Video, report.Kinds[0].Category);
        Assert.Equal(FileCategory.Images, report.Kinds[1].Category);
        Assert.Equal(new[] { ".mp4", ".jpg", ".txt" }, report.Extensions.Select(extension => extension.Extension));
        Assert.Equal(3, report.ExtensionCount);
    }

    [Fact]
    public void ReportSortsFilesIntoAges()
    {
        StatisticsReport report = SampleReport();

        // one file an hour old, one two days, one 400 days, one three years
        Assert.Equal(1, report.Ages[(int)StatAge.Today].Files);
        Assert.Equal(1, report.Ages[(int)StatAge.ThisWeek].Files);
        Assert.Equal(0, report.Ages[(int)StatAge.ThisMonth].Files);
        Assert.Equal(0, report.Ages[(int)StatAge.ThisYear].Files);
        Assert.Equal(1, report.Ages[(int)StatAge.OneToTwoYears].Files);
        Assert.Equal(1, report.Ages[(int)StatAge.TwoToFiveYears].Files);
        Assert.Equal(0, report.Ages[(int)StatAge.Older].Files);
        Assert.Equal(1, report.UntouchedFiles);          // only the three-year-old movie is past two years
    }

    [Fact]
    public void ClassFilterIsInclusiveOnBothEnds()
    {
        StatisticsReport report = StatisticsReport.Compute(Sample(), SizeMeasure.FileSize, Now, null);
        Assert.Equal("is:file <0B", StatisticsReport.ClassFilter(report.Classes[0]));
        Assert.Equal("is:file >=2KB <4095B", StatisticsReport.ClassFilter(report.Classes[12]));
        FilterSpec spec = FilterSpec.Parse(StatisticsReport.ClassFilter(report.Classes[12]));
        Assert.Equal(2048, spec.MinBytes);
        Assert.Equal(4095, spec.MaxBytes);
    }

    [Fact]
    public void ComparisonFillsThePreviousFigures()
    {
        FsNode before = TestTree.Dir(@"C:\");
        FsNode pictures = TestTree.Dir("Pictures", before);
        TestTree.File(pictures, "a.jpg", 1000);
        TestTree.File(pictures, "gone.jpg", 300);
        TestTree.Finish(before);

        FsNode now = TestTree.Dir(@"C:\");
        FsNode picturesNow = TestTree.Dir("Pictures", now);
        TestTree.File(picturesNow, "a.jpg", 3000);
        TestTree.File(picturesNow, "new.png", 10);
        TestTree.Finish(now);
        ScanComparison comparison = ScanCompare.Apply(now, before);

        StatisticsReport report = StatisticsReport.Compute(now, SizeMeasure.FileSize, Now, comparison);
        Assert.Equal(1300, report.PreviousBytes);
        Assert.Equal(2, report.PreviousFiles);
        Assert.Equal(1000, report.Classes[StatisticsReport.ClassOf(1000)].PreviousBytes);
        Assert.Equal(300, report.Classes[StatisticsReport.ClassOf(300)].PreviousBytes);
        ExtensionTotal jpg = report.Extensions.First(extension => extension.Extension == ".jpg");
        Assert.Equal(1300, jpg.PreviousBytes);
        ExtensionTotal png = report.Extensions.First(extension => extension.Extension == ".png");
        Assert.Equal(0, png.PreviousBytes);
    }

    [Fact]
    public void ClassLabelsCountWithinTheirUnit()
    {
        Assert.Equal("0", StatisticsReport.ClassLabel(0));
        Assert.Equal("1", StatisticsReport.ClassLabel(1));
        Assert.Equal("2–3", StatisticsReport.ClassLabel(2));
        Assert.Equal("512–1023", StatisticsReport.ClassLabel(10));
        Assert.Equal("1–2", StatisticsReport.ClassLabel(11));
        Assert.Equal("512–1024", StatisticsReport.ClassLabel(20));
        Assert.Equal("1–2", StatisticsReport.ClassLabel(21));
    }

    [Fact]
    public void ClassUnitsStepEveryTenClasses()
    {
        Assert.Equal("B", StatisticsReport.ClassUnit(0));
        Assert.Equal("B", StatisticsReport.ClassUnit(10));
        Assert.Equal("KB", StatisticsReport.ClassUnit(11));
        Assert.Equal("KB", StatisticsReport.ClassUnit(20));
        Assert.Equal("MB", StatisticsReport.ClassUnit(21));
        Assert.Equal("PB", StatisticsReport.ClassUnit(64));
    }

    /// <summary>Clicking an age bar filters the map; the filter text has to parse back into the same day limits the bar was counted with.</summary>
    /// <param name="age">The bar.</param>
    /// <param name="newerThanDays">The filter's upper age limit in days, or null for none.</param>
    /// <param name="olderThanDays">The filter's lower age limit in days, or null for none.</param>
    [Theory]
    [InlineData(StatAge.Today, 1, null)]
    [InlineData(StatAge.ThisWeek, 7, 1)]
    [InlineData(StatAge.ThisMonth, 30, 7)]
    [InlineData(StatAge.ThisYear, 365, 30)]
    [InlineData(StatAge.OneToTwoYears, 730, 365)]
    [InlineData(StatAge.TwoToFiveYears, 1825, 730)]
    [InlineData(StatAge.Older, null, 1825)]
    public void EveryAgeFilterParsesToItsDayLimitsAndFilesOnly(StatAge age, int? newerThanDays, int? olderThanDays)
    {
        FilterSpec spec = FilterSpec.Parse(StatisticsReport.AgeFilter(age));

        Assert.Equal(ItemKind.Files, spec.Kind);
        Assert.Equal(newerThanDays, spec.NewerThanDays);
        Assert.Equal(olderThanDays, spec.OlderThanDays);
        Assert.Empty(spec.Words);   // every word of the text was understood
        Assert.Equal(7, Enum.GetValues<StatAge>().Length);   // an eighth bar needs a row above
    }

    [Fact]
    public void ExtensionTableListsEveryExtensionInPlainNumbers()
    {
        StatisticsReport report = StatisticsReport.Compute(Sample(), SizeMeasure.FileSize, Now, null, int.MaxValue);
        (IReadOnlyList<string> header, IReadOnlyList<IReadOnlyList<string>> rows) = report.ExtensionTable();

        Assert.Equal(6, header.Count);
        Assert.Equal(report.Extensions.Count, rows.Count);
        IReadOnlyList<string> jpg = rows.First(row => row[0] == ".jpg");
        Assert.Equal("Images", jpg[1]);
        Assert.Equal("4500", jpg[2]);
        Assert.Equal("2", jpg[3]);
        Assert.Equal("2250", jpg[4]);
        Assert.Equal("0.1", jpg[5]);
        Assert.All(rows, row => Assert.Equal(header.Count, row.Count));
    }

    [Fact]
    public void ExtensionTableAddsTheChangeWhenCompared()
    {
        FsNode before = TestTree.Dir(@"C:\");
        TestTree.File(before, "a.jpg", 1000);
        TestTree.Finish(before);
        FsNode now = TestTree.Dir(@"C:\");
        TestTree.File(now, "a.jpg", 3000);
        TestTree.Finish(now);
        ScanComparison comparison = ScanCompare.Apply(now, before);

        StatisticsReport report = StatisticsReport.Compute(now, SizeMeasure.FileSize, Now, comparison, int.MaxValue);
        (IReadOnlyList<string> header, IReadOnlyList<IReadOnlyList<string>> rows) = report.ExtensionTable();

        Assert.Equal(7, header.Count);
        Assert.Equal("2000", rows.First(row => row[0] == ".jpg")[6]);
    }
}
