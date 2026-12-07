using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>What the program makes of its arguments: paths to scan or open, help, and the flags for the pretend PC and its screenshots.</summary>
public class CommandLineTests
{
    /// <summary>A new empty folder under the temp folder; the caller deletes it.</summary>
    /// <returns>The folder's full path.</returns>
    private static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "spacesharp-cli-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void NoArgumentsMeansNothing()
    {
        var parsed = CommandLine.Parse(Array.Empty<string>());

        Assert.Null(parsed.ScanPath);
        Assert.Null(parsed.OpenFile);
        Assert.Null(parsed.CompareFile);
        Assert.False(parsed.ShowHelp);
        Assert.False(parsed.Mock);
        Assert.False(parsed.RightToLeft);
        Assert.Null(parsed.Audit);
        Assert.False(parsed.AuditThorough);
        Assert.Null(parsed.Language);
        Assert.Null(parsed.Scene);
        Assert.Null(parsed.Shot);
        Assert.Null(parsed.Size);
    }

    [Fact]
    public void ABareFolderIsScannedAndABareScanFileIsOpened()
    {
        string dir = TempDir();
        string file = Path.Combine(dir, "old.sharpmap");
        File.WriteAllText(file, "x");
        try
        {
            Assert.Equal(dir, CommandLine.Parse(new[] { dir }).ScanPath);
            Assert.Null(CommandLine.Parse(new[] { dir }).OpenFile);
            Assert.Equal(file, CommandLine.Parse(new[] { file }).OpenFile);
            Assert.Null(CommandLine.Parse(new[] { file }).ScanPath);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ASaveFromBefore3IsStillOpened()
    {
        string dir = TempDir();
        string legacy = Path.Combine(dir, "from-2.11.sscan");
        File.WriteAllText(legacy, "x");
        try
        {
            var parsed = CommandLine.Parse(new[] { legacy });

            Assert.Equal(legacy, parsed.OpenFile);
            Assert.Null(parsed.ScanPath);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ScanOpenAndCompareTakeTheNextArgument()
    {
        string dir = TempDir();
        string file = Path.Combine(dir, "old.sharpmap");
        File.WriteAllText(file, "x");
        try
        {
            Assert.Equal(dir, CommandLine.Parse(new[] { "--scan", dir }).ScanPath);
            Assert.Equal(file, CommandLine.Parse(new[] { "--open", file }).OpenFile);

            var both = CommandLine.Parse(new[] { "--compare", file, dir });
            Assert.Equal(file, both.CompareFile);
            Assert.Equal(dir, both.ScanPath);
            Assert.Null(both.OpenFile);   // the file after --compare is the baseline, not the scan to open
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void TheFirstBarePathOfEachKindWinsAndQuotesAreDropped()
    {
        string first = TempDir();
        string second = TempDir();
        try
        {
            Assert.Equal(first, CommandLine.Parse(new[] { first, second }).ScanPath);
            Assert.Equal(first, CommandLine.Parse(new[] { "\"" + first + "\"" }).ScanPath);
        }
        finally
        {
            Directory.Delete(first, recursive: true);
            Directory.Delete(second, recursive: true);
        }
    }

    [Fact]
    public void UnknownFlagsMissingPathsAndFlagsWithoutAValueAreIgnored()
    {
        var parsed = CommandLine.Parse(new[] { "--nonsense", Path.Combine(Path.GetTempPath(), "spacesharp-no-such-" + Guid.NewGuid().ToString("N")), "--scan" });

        Assert.Null(parsed.ScanPath);
        Assert.Null(parsed.OpenFile);
        Assert.Null(parsed.CompareFile);
        Assert.False(parsed.ShowHelp);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("/?")]
    [InlineData("--HELP")]
    public void HelpIsAskedForInAnyOfItsSpellings(string flag)
    {
        Assert.True(CommandLine.Parse(new[] { flag }).ShowHelp);
    }

    [Fact]
    public void NoElevateIsParsedAndListedInTheHelp()
    {
        Assert.False(CommandLine.Parse(Array.Empty<string>()).NoElevate);
        Assert.True(CommandLine.Parse(new[] { "--no-elevate" }).NoElevate);
        Assert.Contains("--no-elevate", CommandLine.HelpText);
    }

    [Fact]
    public void TheMockFlagIsParsedAndKeptOutOfTheHelp()
    {
        Assert.True(CommandLine.Parse(new[] { "--mock" }).Mock);
        Assert.DoesNotContain("--mock", CommandLine.HelpText);
        Assert.Contains("--scan", CommandLine.HelpText);   // the help is not simply empty
    }

    [Fact]
    public void ASceneImpliesTheMockAndIsLowercased()
    {
        var parsed = CommandLine.Parse(new[] { "--scene", "Start" });

        Assert.Equal("start", parsed.Scene);
        Assert.True(parsed.Mock);
    }

    [Fact]
    public void AShotIsAFullPathAndDoesNotImplyTheMock()
    {
        var parsed = CommandLine.Parse(new[] { "--shot", Path.Combine("out", "shot-start.png") });

        Assert.Equal(Path.GetFullPath(Path.Combine("out", "shot-start.png")), parsed.Shot);
        Assert.False(parsed.Mock);
    }

    [Theory]
    [InlineData("1600x900", 1600, 900)]
    [InlineData("1600X900", 1600, 900)]
    [InlineData("201x201", 201, 201)]
    public void ASizeIsWidthTimesHeight(string text, int width, int height)
    {
        Assert.Equal((width, height), CommandLine.Parse(new[] { "--size", text }).Size);
    }

    [Theory]
    [InlineData("tiny")]
    [InlineData("1600")]
    [InlineData("1600x900x2")]
    [InlineData("200x900")]     // 200 is too small a side; a window needs more than that
    [InlineData("1600x200")]
    [InlineData("widexhigh")]
    public void ASizeThatIsNotTwoSidesOverTwoHundredIsIgnored(string text)
    {
        Assert.Null(CommandLine.Parse(new[] { "--size", text }).Size);
    }

    [Fact]
    public void RightToLeftAndLanguageAreParsed()
    {
        var parsed = CommandLine.Parse(new[] { "--rtl", "--lang", "nb" });

        Assert.True(parsed.RightToLeft);
        Assert.Equal("nb", parsed.Language);
        Assert.False(parsed.Mock);
    }

    [Fact]
    public void AnAuditImpliesTheMockAndItsReportPathIsOptional()
    {
        var withPath = CommandLine.Parse(new[] { "--audit", "report.txt" });
        Assert.Equal(Path.GetFullPath("report.txt"), withPath.Audit);
        Assert.True(withPath.Mock);

        var followedByAFlag = CommandLine.Parse(new[] { "--audit", "--rtl" });
        Assert.Equal(string.Empty, followedByAFlag.Audit);
        Assert.True(followedByAFlag.RightToLeft);   // the next flag was not eaten as the path

        Assert.Equal(string.Empty, CommandLine.Parse(new[] { "--audit" }).Audit);
    }

    [Fact]
    public void ThoroughBelongsToTheAudit()
    {
        Assert.False(CommandLine.Parse(new[] { "--audit" }).AuditThorough);
        Assert.True(CommandLine.Parse(new[] { "--audit", "--thorough" }).AuditThorough);
        Assert.NotNull(CommandLine.Parse(new[] { "--audit", "--thorough" }).Audit);
    }
}
