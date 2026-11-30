using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The exclusion list from Settings: one name or wildcard pattern per line.</summary>

public class NamePatternsTests
{
    [Fact]
    public void MatchesWildcardsCaseInsensitively()
    {
        var p = NamePatterns.Parse("node_modules\n$Recycle.Bin\n*.tmp\n# a comment\n\n");
        Assert.Equal(3, p.Patterns.Count);
        Assert.True(p.Matches("node_modules"));
        Assert.True(p.Matches("NODE_MODULES"));
        Assert.True(p.Matches("$Recycle.Bin"));
        Assert.True(p.Matches("cache.TMP"));
        Assert.False(p.Matches("node_modules_old"));
        Assert.False(p.Matches("tmp"));
    }

    [Fact]
    public void EmptyMatchesNothing()
    {
        Assert.True(NamePatterns.Parse("").IsEmpty);
        Assert.False(NamePatterns.Parse(null).Matches("anything"));
    }
}
