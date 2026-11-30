using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The language files: every translation holds every key with the same placeholders, and the language list is in the promised order.</summary>
public class StringsTests
{
    private static string ResourcesDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SpaceSharp.sln")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "SpaceSharp.Core", "Resources");
    }

    private static Dictionary<string, string> Read(string file) =>
        XDocument.Load(file).Root!.Elements("data")
            .ToDictionary(e => (string)e.Attribute("name")!, e => (string?)e.Element("value") ?? string.Empty);

    /// <summary>The translation files on disk, after checking there is one for every language the app offers besides English.</summary>
    /// <returns>The full paths of the Strings.xx.resx files.</returns>
    private static List<string> TranslationFiles()
    {
        List<string> files = Directory.EnumerateFiles(ResourcesDir(), "Strings.*.resx").ToList();
        // Without this, a wrong folder would mean no files, and every check below would pass by looking at nothing.
        List<string> offered = AppLanguages.Available().Skip(1).Select(culture => culture.Name).OrderBy(name => name, StringComparer.Ordinal).ToList();
        List<string> onDisk = files.Select(file => Path.GetFileName(file)["Strings.".Length..^".resx".Length]).OrderBy(name => name, StringComparer.Ordinal).ToList();
        Assert.Equal(offered, onDisk);
        return files;
    }

    [Fact]
    public void NeutralStringsLoad()
    {
        Assert.Equal("Language", Strings.Get("Settings_Language"));
    }

    [Fact]
    public void AMissingKeyReadsAsTheKeyInBrackets()
    {
        Assert.Equal("[No_Such_Key]", Strings.Get("No_Such_Key"));
    }

    [Fact]
    public void EveryTranslationHasTheSameKeysAndPlaceholders()
    {
        Dictionary<string, string> neutral = Read(Path.Combine(ResourcesDir(), "Strings.resx"));
        Assert.True(neutral.Count > 1000, $"only {neutral.Count} keys in Strings.resx");
        var placeholders = new Regex(@"\{\d+\}");
        foreach (string file in TranslationFiles())
        {
            Dictionary<string, string> translated = Read(file);
            string name = Path.GetFileName(file);
            var missing = neutral.Keys.Except(translated.Keys).ToList();
            var extra = translated.Keys.Except(neutral.Keys).ToList();
            Assert.True(missing.Count == 0, $"{name} is missing: {string.Join(", ", missing)}");
            Assert.True(extra.Count == 0, $"{name} has keys the neutral file lacks: {string.Join(", ", extra)}");
            foreach ((string? key, string? value) in neutral)
            {
                var want = placeholders.Matches(value).Select(m => m.Value).OrderBy(x => x).ToList();
                var got = placeholders.Matches(translated[key]).Select(m => m.Value).OrderBy(x => x).ToList();
                Assert.True(want.SequenceEqual(got), $"{name}: {key} should use placeholders {string.Join(" ", want)}");
            }
        }
    }

    [Fact]
    public void AvailableLanguagesStartWithEnglish()
    {
        IReadOnlyList<CultureInfo> list = AppLanguages.Available();
        Assert.Equal("en", list[0].Name);
        Assert.Equal(list.Count, list.Select(c => c.Name).Distinct().Count());
    }

    /// <summary>The Settings list offers a language for each language file and nothing else, whatever the app has looked up so far.</summary>
    /// <remarks>
    /// On a Norwegian Windows the app runs under "nb-NO" and finds its strings in the "nb" file. The resource manager then
    /// remembers that file under "nb-NO" too, and the list used to show "Norsk bokmål (Norge)" as a second language. A Windows
    /// language with no translation at all, such as Finnish, showed up the same way and gave English when picked.
    /// </remarks>
    /// <param name="regional">A culture the app can find itself running under.</param>
    [Theory]
    [InlineData("nb-NO")]     // a region of a translated language
    [InlineData("de-AT")]
    [InlineData("zh-CN")]     // two steps below its language file, zh-Hans
    [InlineData("fi-FI")]     // no translation: every string falls back to English
    [InlineData("fi")]
    public void LookingUpAStringUnderARegionalCultureAddsNoLanguage(string regional)
    {
        List<string> before = AppLanguages.Available().Select(culture => culture.Name).ToList();
        CultureInfo was = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(regional);
            Assert.NotEqual("[Settings_Language]", Strings.Get("Settings_Language"));   // the lookup itself, which is what the manager remembers
        }
        finally
        {
            CultureInfo.CurrentUICulture = was;
        }

        Assert.Equal(before, AppLanguages.Available().Select(culture => culture.Name));
        Assert.DoesNotContain(regional, before);
    }

    [Fact]
    public void ReviewedTranslationsComeBeforeMachineMadeOnes()
    {
        IReadOnlyList<CultureInfo> list = AppLanguages.Available();
        Assert.False(AppLanguages.IsMachineTranslated(list[0]));
        Assert.False(AppLanguages.IsMachineTranslated(CultureInfo.GetCultureInfo("nb")));
        Assert.True(AppLanguages.IsMachineTranslated(CultureInfo.GetCultureInfo("de")));
        int firstMachine = list.ToList().FindIndex(AppLanguages.IsMachineTranslated);
        Assert.True(firstMachine > 1, "Norwegian should come before the machine-made languages");
        Assert.All(list.Skip(firstMachine), c => Assert.True(AppLanguages.IsMachineTranslated(c), c.Name));
    }

    [Fact]
    public void EveryTranslationSaysWhetherItIsMachineMade()
    {
        foreach (string file in TranslationFiles())
        {
            var doc = XDocument.Load(file);
            string? flag = doc.Root!.Elements("data").FirstOrDefault(e => (string?)e.Attribute("name") == "Meta_MachineTranslated")?.Element("value")?.Value;
            Assert.True(flag is "true" or "false", $"{Path.GetFileName(file)}: Meta_MachineTranslated must be \"true\" or \"false\"");
        }
    }
}
