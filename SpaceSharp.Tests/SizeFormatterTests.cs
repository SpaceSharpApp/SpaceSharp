using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>Byte counts as text: the full form, the compact form for narrow places, and the signed forms for changes.</summary>
public class SizeFormatterTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1, "1 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1024L * 1024, "1 MB")]
    [InlineData(1024L * 1024 * 1024, "1 GB")]
    [InlineData(1024L * 1024 * 1024 * 1024, "1 TB")]
    [InlineData(1024L * 1024 * 1024 * 1024 * 1024, "1 PB")]
    public void FormatsWithTheLargestFittingUnit(long bytes, string expected)
    {
        Assert.Equal(expected, SizeFormatter.Format(bytes));
    }

    [Fact]
    public void RoundsToTwoDecimals()
    {
        Assert.Equal("1.33 KB", SizeFormatter.Format(1365));
    }

    [Fact]
    public void StopsAtPetabytes()
    {
        long exabyte = 1024L * 1024 * 1024 * 1024 * 1024 * 1024;
        Assert.Equal("1024 PB", SizeFormatter.Format(exabyte));
    }

    [Theory]
    [InlineData(444L * 1024 * 1024 + 450_000, "444 MB")]
    [InlineData(22_060L * 1024 * 1024, "21.5 GB")]
    [InlineData(1100, "1.07 KB")]
    [InlineData(512, "512 B")]
    [InlineData(1L << 60, "1024 PB")]     // an exabyte: petabytes are the largest unit here too
    public void CompactKeepsOnlyTheDigitsThatFit(long bytes, string expected) => Assert.Equal(expected, SizeFormatter.Compact(bytes));

    /// <summary>A change is written with its sign, using a true minus sign (U+2212) and a plus-minus for no change.</summary>
    /// <param name="bytes">The change in bytes.</param>
    /// <param name="expected">The text.</param>
    [Theory]
    [InlineData(0, "±0 B")]
    [InlineData(2048, "+2 KB")]
    [InlineData(-2048, "−2 KB")]
    [InlineData(-1536, "−1.5 KB")]
    public void SignedSizesWriteTheSign(long bytes, string expected) => Assert.Equal(expected, SizeFormatter.Signed(bytes));

    /// <summary>A change in a count, grouped by thousands (with commas under the culture the tests run in).</summary>
    /// <param name="count">The change.</param>
    /// <param name="expected">The text.</param>
    [Theory]
    [InlineData(0, "±0")]
    [InlineData(12, "+12")]
    [InlineData(-12, "−12")]
    [InlineData(3210, "+3,210")]
    public void SignedCountsWriteTheSign(long count, string expected) => Assert.Equal(expected, SizeFormatter.SignedCount(count));
}
