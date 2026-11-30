using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>Settings that are read from an older version's file and have to be brought forward.</summary>
public class AppSettingsTests
{
    /// <summary>The two "Color-blind safe" palettes were replaced by the Color vision setting, which adjusts any palette.</summary>
    /// <param name="dark">The dark palette in the settings file.</param>
    /// <param name="light">The light palette in the settings file.</param>
    /// <param name="vision">The Color vision setting in the file.</param>
    /// <param name="expectedDark">The dark palette afterwards; null is the default palette.</param>
    /// <param name="expectedLight">The light palette afterwards; null is the default palette.</param>
    /// <param name="expectedVision">The Color vision setting afterwards.</param>
    [Theory]
    [InlineData("Color-blind safe", null, "Off", null, null, "Deutan")]                     // the retired dark palette becomes the default palette with the adjustment on
    [InlineData(null, "Color-blind safe (light)", "Off", null, null, "Deutan")]             // and so does the retired light one
    [InlineData("Color-blind safe", null, "Tritan", null, null, "Tritan")]                  // an adjustment the user already chose is kept
    [InlineData("Color-blind safe", "Pastel", "Off", null, "Pastel", "Deutan")]             // the other theme's palette is left alone
    [InlineData("Graphite", "Pastel", "Off", "Graphite", "Pastel", "Off")]                  // nothing retired: nothing changes
    public void TheRetiredColorBlindPalettesBecomeTheColorVisionSetting(string? dark, string? light, string vision, string? expectedDark, string? expectedLight, string expectedVision)
    {
        var settings = new AppSettings { PaletteDark = dark, PaletteLight = light, ColorVision = vision };

        settings.LeaveRetiredPalettes();

        Assert.Equal(expectedDark, settings.PaletteDark);
        Assert.Equal(expectedLight, settings.PaletteLight);
        Assert.Equal(expectedVision, settings.ColorVision);
    }
}
