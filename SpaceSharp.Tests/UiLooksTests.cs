using System.Text.RegularExpressions;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The window looks from Settings: the colors of the app around the map, six for the dark theme and six for the light one.</summary>
public class UiLooksTests
{
    [Fact]
    public void ThereAreSixLooksPerThemeEachOfTheRightTheme()
    {
        IReadOnlyList<UiLook> dark = UiLooks.For(dark: true);
        IReadOnlyList<UiLook> light = UiLooks.For(dark: false);

        Assert.Equal(new[] { "Graphite", "Slate", "Mocha", "Midnight", "Carbon", "GitHub Dark" }, dark.Select(look => look.Name));
        Assert.Equal(new[] { "Paper", "Linen", "Mist", "Sand", "Snow", "GitHub Light" }, light.Select(look => look.Name));
        Assert.All(dark, look => Assert.True(look.Dark, look.Name));
        Assert.All(light, look => Assert.False(look.Dark, look.Name));
    }

    [Fact]
    public void TheDefaultLooksAreTheFirstOfEachTheme()
    {
        Assert.Equal(UiLooks.DefaultDark, UiLooks.For(dark: true)[0].Name);
        Assert.Equal(UiLooks.DefaultLight, UiLooks.For(dark: false)[0].Name);
    }

    [Fact]
    public void ALookIsFoundByNameWithoutCaseWithinItsTheme()
    {
        Assert.Equal("Mocha", UiLooks.Find("mocha", dark: true).Name);
        Assert.Equal("Sand", UiLooks.Find("SAND", dark: false).Name);
    }

    [Fact]
    public void AnUnknownNameOrOneFromTheOtherThemeGivesTheThemesDefault()
    {
        Assert.Equal(UiLooks.DefaultDark, UiLooks.Find("No such look", dark: true).Name);
        Assert.Equal(UiLooks.DefaultDark, UiLooks.Find(null, dark: true).Name);
        Assert.Equal(UiLooks.DefaultLight, UiLooks.Find("Mocha", dark: false).Name);   // Mocha is a dark look
    }

    [Fact]
    public void EveryColorOfEveryLookIsAHexColor()
    {
        var hex = new Regex("^#[0-9A-F]{6}$");
        foreach (UiLook look in UiLooks.All.Append(UiLooks.Gold))
        {
            List<(string Key, string Hex)> colors = look.Colors().ToList();

            Assert.Equal(11, colors.Count);
            Assert.All(colors.Where(color => color.Key != "Scrim"), color => Assert.True(hex.IsMatch(color.Hex), $"{look.Name}.{color.Key} is {color.Hex}"));
            Assert.Equal(3, look.Swatches.Length);
        }
    }

    [Fact]
    public void TheScrimIsTheBackgroundMadeTranslucent()
    {
        // The dimming behind a dialog is the look's own background with an alpha in front: stronger on dark looks than on light ones.
        Assert.Equal("#C80D1117", UiLooks.Find("Graphite", dark: true).Colors().Single(color => color.Key == "Scrim").Hex);
        Assert.Equal("#B3F3F3F6", UiLooks.Find("Paper", dark: false).Colors().Single(color => color.Key == "Scrim").Hex);
    }
}
