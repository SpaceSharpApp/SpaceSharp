using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>Settings saved by older versions that name something a later version removed.</summary>
public class RetiredSettingsTests
{
    [Theory]
    [InlineData("Everything", "Dense", "Dense")]
    [InlineData("Everything", null, "Maximum")]
    [InlineData("everything", "Bogus", "Maximum")]
    [InlineData("Normal", "Sparse", "Normal")]
    public void TheEverythingDensityGoesBackToWhatWasUsedBefore(string saved, string? before, string expected)
    {
        var settings = new AppSettings { Density = saved, DensityBeforeEverything = before };

        settings.LeaveRetiredDensity();

        Assert.Equal(expected, settings.Density);
        Assert.Null(settings.DensityBeforeEverything);
    }
}
