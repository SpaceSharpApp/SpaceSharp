using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>Breaking a name over lines, with the width counted in characters.</summary>
public class LabelWrapTests
{
    private static Func<string, bool> Width(int characters) => line => line.Length <= characters;

    [Fact]
    public void ANameThatFitsStaysOnOneLine()
    {
        Assert.Equal(new[] { "upc.exe" }, LabelWrap.Split("upc.exe", 3, Width(10)));
    }

    [Fact]
    public void TheExtensionGoesToItsOwnLine()
    {
        Assert.Equal(new[] { "UplayService", ".exe" }, LabelWrap.Split("UplayService.exe", 2, Width(12)));
    }

    [Fact]
    public void WordsThatStartWithACapitalBreakThere()
    {
        Assert.Equal(new[] { "Uplay", "Service", ".exe" }, LabelWrap.Split("UplayService.exe", 3, Width(8)));
    }

    [Fact]
    public void SpacesBreakAndAreDropped()
    {
        Assert.Equal(new[] { "My holiday", "video.mp4" }, LabelWrap.Split("My holiday video.mp4", 3, Width(10)));
    }

    [Fact]
    public void WithoutANaturalBreakTheLineIsFilled()
    {
        Assert.Equal(new[] { "abcdef", "ghijkl", "mnop" }, LabelWrap.Split("abcdefghijklmnop", 3, Width(6)));
    }

    [Fact]
    public void NoStubIsLeftForTheLastLine()
    {
        string[]? lines = LabelWrap.Split("abcdefgh", 2, Width(7));

        Assert.NotNull(lines);
        Assert.Equal("abcdefgh", string.Concat(lines));
        Assert.All(lines, line => Assert.True(line.Length >= LabelWrap.MinLineLength));
    }

    [Theory]
    [InlineData("abcdefghijklmnopqrstuvwxyz", 2, 5)]
    [InlineData("abcdefgh", 1, 5)]
    [InlineData("abcdefgh", 4, 2)]
    [InlineData("", 3, 10)]
    [InlineData("abc", 0, 10)]
    public void WhatDoesNotFitIsNotBroken(string text, int maxLines, int characters)
    {
        Assert.Null(LabelWrap.Split(text, maxLines, Width(characters)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(40)]
    public void TheGuessOnlySpeedsUpTheSearch(int guess)
    {
        Assert.Equal(new[] { "Uplay", "Service", ".exe" }, LabelWrap.Split("UplayService.exe", 3, Width(8), guess));
    }
}
