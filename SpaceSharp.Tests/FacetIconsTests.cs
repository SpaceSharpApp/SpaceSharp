using System.Text.RegularExpressions;
using SpaceSharp.Util;
using Xunit;

namespace SpaceSharp.Tests;

/// <summary>The app's own icon set as data: what it holds and that every path is one the icon control can read.</summary>
public sealed class FacetIconsTests
{
    [Fact]
    public void TheSetHasEveryIconTheAppAsksFor()
    {
        Assert.Equal(66, FacetIcons.Names.Count);
        foreach (string name in new[] { "Folder", "ScanFolder", "File", "Drive", "DriveNvme", "Treemap", "Tree", "Statistics", "Settings", "Close" })
        {
            Assert.NotNull(FacetIcons.Find(name));
        }
    }

    [Fact]
    public void AnUnknownNameHasNoIcon()
    {
        Assert.Null(FacetIcons.Find("NoSuchIcon"));
        Assert.Null(FacetIcons.Find("folder"));
    }

    [Fact]
    public void EveryPathIsPlainPathData()
    {
        var allowed = new Regex(@"^M[0-9MmLlHhVvCcSsQqTtAaZ .\-]+$");
        foreach (string name in FacetIcons.Names)
        {
            IReadOnlyList<IconLayer> layers = FacetIcons.Find(name)!;
            Assert.NotEmpty(layers);
            foreach (IconLayer layer in layers)
            {
                Assert.True(allowed.IsMatch(layer.Path), $"{name}: {layer.Path}");
            }
        }
    }

    [Fact]
    public void EveryIconHasItsMainTone()
    {
        // An icon with no main tone would vanish wherever the quiet and accent tones are not drawn apart.
        foreach (string name in FacetIcons.Names)
        {
            Assert.Contains(FacetIcons.Find(name)!, layer => layer.Tone == IconTone.Main);
        }
    }

    [Theory]
    [InlineData("SpaceSharp", true)]
    [InlineData("Lucide", false)]
    [InlineData("lucide", false)]
    [InlineData("", true)]
    [InlineData(null, true)]
    [InlineData("Something else", true)]
    public void OnlyLucideTurnsTheOwnSetOff(string? setting, bool own)
    {
        Assert.Equal(own, FacetIcons.IsChosen(setting));
    }
}
