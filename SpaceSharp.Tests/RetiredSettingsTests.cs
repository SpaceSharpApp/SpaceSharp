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

    [Fact]
    public void KeysOfSettingsThatWereRemovedAreSkipped()
    {
        // FilterLayout and ShowFilterRail went with the filter rail in 3.1.
        const string saved = "{\"FilterLayout\":\"Rail\",\"ShowFilterRail\":true,\"FastNtfsScan\":false}";

        AppSettings? settings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(saved);

        Assert.NotNull(settings);
        Assert.False(settings.FastNtfsScan);
    }
}
