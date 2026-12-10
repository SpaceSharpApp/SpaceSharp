using System.Globalization;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>The drive report's numbers and dates, which are English whatever language the app is in.</summary>
public class DriveReportTextTests
{
    private const long KB = 1024, MB = KB * 1024, GB = MB * 1024;

    [Theory]
    [InlineData(512, "512 B")]                 // whole bytes below 1 KB
    [InlineData(6 * GB + 256 * MB, "6.25 GB")] // below 10: two decimals
    [InlineData(58 * GB + 410 * MB, "58.4 GB")] // below 100: one decimal (58.4004)
    [InlineData(290 * GB + 30 * MB, "290 GB")] // 100 and up: none
    [InlineData(1024 * GB, "1 TB")]            // a whole number has no trailing zeros
    public void SizeKeepsFewerDecimalsAsTheNumberGrows(long bytes, string expected)
    {
        Assert.Equal(expected, DriveReportText.Size(bytes));
    }

    [Fact]
    public void SizeHasADecimalPointOnAPcThatWritesACommaElsewhere()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");

            Assert.Equal("6.25 GB", DriveReportText.Size(6 * GB + 256 * MB));
            Assert.Equal("412,806", DriveReportText.Count(412806));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void SignedWritesAPlusOrATrueMinus()
    {
        Assert.Equal("+2 KB", DriveReportText.Signed(2 * KB));
        Assert.Equal("−2 KB", DriveReportText.Signed(-2 * KB));
        Assert.Equal("0 B", DriveReportText.Signed(0));
    }

    [Theory]
    [InlineData(0, "0%")]
    [InlineData(0.004, "<1%")]   // something, but under half a percent
    [InlineData(0.005, "1%")]    // half a percent rounds up
    [InlineData(0.283, "28%")]
    [InlineData(1.4, "100%")]    // never more than the whole
    public void PercentIsAWholeNumberAndASliverIsNotZero(double share, string expected)
    {
        Assert.Equal(expected, DriveReportText.Percent(share));
    }

    [Fact]
    public void CountedUsesTheSingularForOne()
    {
        Assert.Equal("1 file", DriveReportText.Counted(1, "file", "files"));
        Assert.Equal("1,200 files", DriveReportText.Counted(1200, "file", "files"));
        Assert.Equal("0 files", DriveReportText.Counted(0, "file", "files"));
    }

    [Fact]
    public void DatesAreWrittenOutInEnglishOnThe24HourClock()
    {
        var moment = new DateTime(2026, 12, 8, 17, 5, 0);

        Assert.Equal("8 December 2026", DriveReportText.Day(moment));
        Assert.Equal("8 Dec 2026", DriveReportText.ShortDay(moment));
        Assert.Equal("8 December 2026, 17:05", DriveReportText.DayAndTime(moment));
    }
}
