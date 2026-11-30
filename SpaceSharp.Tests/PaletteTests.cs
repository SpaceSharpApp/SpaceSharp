using Avalonia.Media;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The built-in palettes: how many there are, that each is complete, and that each has its line of description.</summary>
/// <remarks>
/// <see cref="Palette.Schemes"/> also holds the palettes saved on the PC the tests run on, and the secret Gold palette when
/// that PC's achievements have unlocked it. The tests here look at <see cref="BuiltIn"/> so they give the same answer everywhere.
/// </remarks>
public class PaletteTests
{
    /// <summary>The palettes that ship with the app, without custom ones and without the secret one.</summary>
    /// <returns>The built-in schemes, which there must be some of.</returns>
    private static List<ColorScheme> BuiltIn()
    {
        List<ColorScheme> builtIn = Palette.Schemes.Where(scheme => !scheme.IsCustom && !scheme.IsSecret).ToList();
        Assert.NotEmpty(builtIn);
        return builtIn;
    }

    [Fact]
    public void EveryBuiltInSchemeHasAColorForEveryCategory()
    {
        FileCategory[] categories = Enum.GetValues<FileCategory>();

        Assert.All(BuiltIn(), scheme => Assert.Equal(categories, scheme.Categories.Select(entry => entry.Category).OrderBy(category => category)));
    }

    [Fact]
    public void AShortCategoryListIsPaddedToTheFullSet()
    {
        // legacy eight-color palette: seven categories plus Other
        Color[] given = Enumerable.Range(0, 8).Select(i => Avalonia.Media.Color.FromRgb((byte)i, 0, 0)).ToArray();
        var scheme = new ColorScheme("test", d => Avalonia.Media.Colors.Gray, d => Avalonia.Media.Colors.Silver, given, d => Avalonia.Media.Colors.Gray);
        var categories = scheme.Categories.ToDictionary(c => c.Category, c => (Avalonia.Media.ISolidColorBrush)c.Brush);
        Assert.Equal(Enum.GetValues<FileCategory>().Length, categories.Count);
        Assert.Equal(given[0], categories[FileCategory.Images].Color);
        Assert.Equal(given[^1], categories[FileCategory.Other].Color);
        Assert.Equal(Avalonia.Media.Colors.Silver, categories[FileCategory.GameData].Color);
    }

    [Fact]
    public void TwelveBuiltInPalettesPerTheme()
    {
        List<ColorScheme> builtIn = BuiltIn();
        Assert.Equal(12, builtIn.Count(s => s.Theme == PaletteTheme.Dark));
        Assert.Equal(12, builtIn.Count(s => s.Theme == PaletteTheme.Light));
        Assert.Equal(builtIn.Count, builtIn.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (string? name in new[] { "Berry", "Mineral", "Twilight", "Copper", "Prism" })
        {
            Assert.Equal(PaletteTheme.Dark, Palette.Find(name).Theme);
        }
        foreach (string? name in new[] { "Meadow", "Sorbet", "Sea glass", "Terracotta", "Lilac" })
        {
            Assert.Equal(PaletteTheme.Light, Palette.Find(name).Theme);
        }
    }

    [Fact]
    public void EveryBuiltInPaletteButRetroHasTwelveDistinctFolderColors()
    {
        Assert.All(BuiltIn().Where(scheme => scheme.Name != "Retro"), scheme =>
        {
            Assert.True(scheme.FolderColors.Count == 12, $"{scheme.Name} has {scheme.FolderColors.Count} folder colors");
            Assert.True(scheme.FolderColors.Distinct().Count() == 12, $"{scheme.Name} repeats a folder color");
        });
    }

    [Fact]
    public void RetroKeepsItsSevenColorsAndRepeatsThemToFillTheTwelvePlaces()
    {
        IReadOnlyList<Color> folders = Palette.Find("Retro").FolderColors;

        Assert.Equal(12, folders.Count);
        Assert.Equal(7, folders.Distinct().Count());
        Assert.Equal(folders.Take(5), folders.Skip(7));   // the eighth place starts over from the first color
    }

    [Fact]
    public void AboutKeyIsThePaletteNameWithoutSpacesOrPunctuation()
    {
        Assert.Equal("PaletteAbout_Highcontrastlight", ColorScheme.AboutKey("High-contrast (light)"));
        Assert.Equal("PaletteAbout_Seaglass", ColorScheme.AboutKey("Sea glass"));
    }

    [Fact]
    public void EveryBuiltInPaletteHasALineAboutIt()
    {
        // A missing string reads as its key in square brackets. The secret palette has a line too, whether or not it is listed here.
        Assert.All(BuiltIn(), scheme => Assert.True(scheme.About != $"[{ColorScheme.AboutKey(scheme.Name)}]", $"{scheme.Name} has no {ColorScheme.AboutKey(scheme.Name)} string"));
    }
}
