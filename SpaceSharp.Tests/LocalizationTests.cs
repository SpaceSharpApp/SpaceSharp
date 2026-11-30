using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>Every string key the code asks for exists, whether it is written out or put together at run time, and text and numbers follow the chosen language.</summary>
public class LocalizationTests
{
    /// <summary>The repository folder, found by walking up from the test binaries to the solution file.</summary>
    /// <returns>The folder's full path.</returns>
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SpaceSharp.sln")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    /// <summary>The keys of the English strings file.</summary>
    /// <returns>Every key in Strings.resx.</returns>
    private static HashSet<string> NeutralKeys()
    {
        var doc = XDocument.Load(Path.Combine(RepoRoot(), "SpaceSharp.Core", "Resources", "Strings.resx"));
        return doc.Root!.Elements("data").Select(e => (string)e.Attribute("name")!).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The C# source of the app and of Core, where strings are asked for. The UI is built in code, so there is no markup to read.</summary>
    /// <returns>Each file's name and text, build output left out.</returns>
    private static List<(string File, string Text)> Sources()
    {
        var sources = new List<(string File, string Text)>();
        foreach (string project in new[] { "SpaceSharp", "SpaceSharp.Core" })
        {
            foreach (string file in Directory.EnumerateFiles(Path.Combine(RepoRoot(), project), "*.cs", SearchOption.AllDirectories))
            {
                string separator = Path.DirectorySeparatorChar.ToString();
                if (file.Contains(separator + "obj" + separator) || file.Contains(separator + "bin" + separator))
                {
                    continue;
                }
                sources.Add((Path.GetFileName(file), File.ReadAllText(file)));
            }
        }
        // Without this, a wrong folder would mean no files, and the checks below would pass by looking at nothing.
        Assert.True(sources.Count > 100, $"only {sources.Count} source files found");
        return sources;
    }

    /// <summary>A key written out in full: <c>Strings.Get("Scan_Title")</c>, or a bare <c>Get("...")</c> inside the Strings class itself.</summary>
    private static readonly Regex WholeKey = new(@"(?:Strings\.|(?<![\w.]))(?:Get|Format)\(""([A-Za-z0-9_]*[A-Za-z0-9])""", RegexOptions.Compiled);

    /// <summary>The start of a key that is finished at run time: <c>Strings.Get("Density_" + density)</c> or <c>Strings.Get($"ShadingLook_{look}_Desc")</c>.</summary>
    private static readonly Regex KeyPrefix = new(@"(?:Strings\.|(?<![\w.]))(?:Get|Format)\(\$?""([A-Za-z0-9_]*_)(?:""\s*\+|\{)", RegexOptions.Compiled);

    /// <summary>A list of names written in a source file, such as the Settings tabs, read from the file so the test cannot drift from it.</summary>
    /// <param name="file">The source file's name.</param>
    /// <param name="list">The array's name in that file.</param>
    /// <returns>The quoted names in the array's initializer.</returns>
    private static string[] NamesIn(string file, string list)
    {
        string text = Assert.Single(Sources(), source => source.File == file).Text;
        Match initializer = Regex.Match(text, @"\b" + Regex.Escape(list) + @"\s*=\s*\{([^}]*)\}");
        Assert.True(initializer.Success, $"{file} has no list named {list}");
        string[] names = Regex.Matches(initializer.Groups[1].Value, @"""([^""]+)""").Select(match => match.Groups[1].Value).ToArray();
        Assert.NotEmpty(names);
        return names;
    }

    /// <summary>Every key the code finishes at run time: the prefix as written in the source, and the full keys it can become.</summary>
    /// <returns>The prefixes with their keys.</returns>
    private static Dictionary<string, string[]> RuntimeKeys()
    {
        static string[] Each(string prefix, IEnumerable<string> names, params string[] endings) =>
            names.SelectMany(name => endings.Length == 0 ? new[] { prefix + name } : endings.Select(ending => prefix + name + ending)).ToArray();

        IEnumerable<string> exportColumns = Enum.GetValues<ExportColumns>().Where(column => System.Numerics.BitOperations.PopCount((uint)column) == 1).Select(column => column.ToString());
        return new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Category_"] = Each("Category_", Enum.GetNames<FileCategory>()),
            ["Ach_"] = Each("Ach_", Enum.GetNames<Achievement>(), "_Name", "_Hint"),
            ["AchGroup_"] = Each("AchGroup_", Enum.GetNames<AchievementGroup>()),
            ["ShadingLook_"] = Each("ShadingLook_", Enum.GetNames<SpaceSharp.Controls.ShadingLook>(), "", "_Desc"),
            ["Density_"] = Each("Density_", Enum.GetNames<SpaceSharp.Controls.MapDensity>()),
            ["Cleanup_"] = Each("Cleanup_", DriveInsights.SuggestionKeys, "", "_Note"),
            ["Col_"] = Each("Col_", exportColumns),
            ["Inspect_Age_"] = Each("Inspect_Age_", Enum.GetNames<InspectSummary.AgeBucket>()),
            ["Stats_Age_"] = Each("Stats_Age_", Enum.GetNames<StatAge>()),
            ["Period_"] = Each("Period_", new[] { "Day", "Week", "Month", "Year" }, "", "s"),
            ["ScanCard_"] = Each("ScanCard_", NamesIn("SettingsWindow.axaml.cs", "placeKeys").Union(ScanCardDock.Corners)),
            ["SettingsTab_"] = Each("SettingsTab_", NamesIn("SettingsWindow.axaml.cs", "Tabs")),
            ["LabelSize_"] = Each("LabelSize_", NamesIn("SettingsWindow.axaml.cs", "LabelSizes")),
        };
    }

    [Fact]
    public void EveryKeyWrittenOutInTheCodeExists()
    {
        HashSet<string> keys = NeutralKeys();
        var used = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string file, string text) in Sources())
        {
            foreach (Match match in WholeKey.Matches(text))
            {
                used.TryAdd(match.Groups[1].Value, file);
            }
        }

        Assert.True(used.Count > 500, $"expected many hundreds of keys in use, found {used.Count}");
        var missing = used.Where(pair => !keys.Contains(pair.Key)).Select(pair => $"{pair.Key} ({pair.Value})").OrderBy(name => name).ToList();
        Assert.True(missing.Count == 0, "Keys used but not in Strings.resx: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryKeyPutTogetherAtRunTimeIsInTheTable()
    {
        Dictionary<string, string[]> table = RuntimeKeys();
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string file, string text) in Sources())
        {
            foreach (Match match in KeyPrefix.Matches(text))
            {
                found.TryAdd(match.Groups[1].Value, file);
            }
        }

        var unlisted = found.Where(pair => !table.ContainsKey(pair.Key)).Select(pair => $"{pair.Key} ({pair.Value})").OrderBy(name => name).ToList();
        Assert.True(unlisted.Count == 0, "Keys finished at run time with no row in RuntimeKeys, so nothing checks they exist: " + string.Join(", ", unlisted));
        var unused = table.Keys.Where(prefix => !found.ContainsKey(prefix)).OrderBy(name => name).ToList();
        Assert.True(unused.Count == 0, "Rows in RuntimeKeys that no code uses any more: " + string.Join(", ", unused));
    }

    [Fact]
    public void EveryKeyPutTogetherAtRunTimeExists()
    {
        HashSet<string> keys = NeutralKeys();

        var missing = RuntimeKeys().Values.SelectMany(group => group).Where(key => !keys.Contains(key)).OrderBy(name => name).ToList();

        Assert.True(missing.Count == 0, "Keys the code can ask for but Strings.resx lacks: " + string.Join(", ", missing));
    }

    [Fact]
    public void NorwegianIsAvailableAndTranslates()
    {
        IReadOnlyList<CultureInfo> available = AppLanguages.Available();
        Assert.Contains(available, c => c.Name == "nb");

        CultureInfo before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("nb");
            Assert.Equal("Språk", Strings.Get("Settings_Language"));
            Assert.Equal("Dokumenter", Strings.Category(FileCategory.Documents));
        }
        finally { CultureInfo.CurrentUICulture = before; }
    }

    [Fact]
    public void ResolveFallsBackToWindowsForUnknownCodes()
    {
        Assert.Equal(AppLanguages.SystemCulture, AppLanguages.Resolve(null));
        Assert.Equal(AppLanguages.SystemCulture, AppLanguages.Resolve("not-a-culture-code"));
        Assert.Equal("nb", AppLanguages.Resolve("nb").Name);
    }

    [Fact]
    public void FormatUsesTheCurrentCultureForNumbers()
    {
        (CultureInfo CurrentCulture, CultureInfo CurrentUICulture) before = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("nb");
            Assert.Contains("1 234", Strings.Format("Inspect_ItemsSelected", 1234).Replace('\u00A0', ' '));
        }
        finally { (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = before; }
    }

    /// <summary>Sizes, percentages and resources follow the user's culture: a French Windows sees a decimal comma and French text.</summary>
    /// <remarks>The rest of the suite runs under the invariant culture (see <see cref="TestCulture"/>); this and <see cref="FormattingFollowsTheCurrentCulture"/> assert the other way.</remarks>
    [Fact]
    public void FrenchCultureFormatsWithADecimalComma()
    {
        (CultureInfo CurrentCulture, CultureInfo CurrentUICulture) before = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal("1,5 KB", SizeFormatter.Format(1536));
            Assert.Equal("1,07 KB", SizeFormatter.Compact(1100));
            Assert.Equal("8,9%", InspectSummary.Percent(0.089));
            Assert.Equal("Langue", Strings.Get("Settings_Language"));
        }
        finally { (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = before; }
    }

    /// <summary>The suite runs under the invariant culture whatever the machine is set to, so expected English text and decimal points hold everywhere.</summary>
    /// <remarks>Fails if <see cref="TestCulture"/> is removed or stops running before the tests.</remarks>
    [Fact]
    public void SuiteRunsUnderTheInvariantCulture()
    {
        Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentCulture);
        Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentUICulture);
        Assert.Equal("1.5 KB", SizeFormatter.Format(1536));
        Assert.Equal("Language", Strings.Get("Settings_Language"));
    }

    /// <summary>Numbers follow the current culture's separators and text follows its translation, or English where there is none.</summary>
    /// <remarks>
    /// Covers a decimal comma (de-DE, fr-FR, ru-RU, tr-TR), a decimal point in a non-English culture (de-CH, ja-JP),
    /// a space as the thousands separator (nb-NO, fr-FR), a culture with a translation and one without (de-CH falls back to German, ja-JP has its own).
    /// </remarks>
    /// <param name="cultureName">The culture to run the assertions under.</param>
    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    [InlineData("de-CH")]
    [InlineData("nb-NO")]
    [InlineData("ru-RU")]
    [InlineData("tr-TR")]
    [InlineData("ja-JP")]
    public void FormattingFollowsTheCurrentCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        (CultureInfo CurrentCulture, CultureInfo CurrentUICulture) before = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;

            // The same numbers formatted with the culture by hand are what the app must produce.
            Assert.Equal(string.Format(culture, "{0:0.##} KB", 1.5), SizeFormatter.Format(1536));
            Assert.Equal(string.Format(culture, "{0:0.##} KB", 1100 / 1024.0), SizeFormatter.Compact(1100));
            Assert.Equal(string.Format(culture, "{0:0.#}%", 8.9), InspectSummary.Percent(0.089));
            Assert.Contains(1234.ToString("N0", culture), Strings.Format("Inspect_ItemsSelected", 1234));

            // Text comes from the culture's resources, or the nearest parent, or English; never a bare key.
            string? expected = Strings.Manager.GetString("Settings_Language", culture);
            Assert.NotNull(expected);
            Assert.Equal(expected, Strings.Get("Settings_Language"));
            Assert.DoesNotContain("[", Strings.Get("Settings_Language"));
        }
        finally { (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = before; }
    }
}
