using System.Reflection;
using System.Text.RegularExpressions;

namespace SpaceSharp.Tests;

/// <summary>Keeps TESTS.md, the document that explains every test, in step with the tests themselves.</summary>
public class TestsDocumentTests
{
    /// <summary>A class heading in the document: "## FsNodeTests".</summary>
    private static readonly Regex ClassHeading = new(@"^## (\w+Tests)\s*$", RegexOptions.Compiled);

    /// <summary>A test's line in the document: "- `TestName`: what it checks."</summary>
    private static readonly Regex TestLine = new(@"^- `(\w+)`:(.*)$", RegexOptions.Compiled);

    /// <summary>The document's lines, found by walking up from the test binaries to the solution file.</summary>
    /// <returns>Every line of TESTS.md.</returns>
    private static string[] DocumentLines()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SpaceSharp.sln")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return File.ReadAllLines(Path.Combine(dir!.FullName, "TESTS.md"));
    }

    /// <summary>The tests the document explains, each with its explanation.</summary>
    /// <returns>"Class.Test" and the text after the name, for every test line under a class heading.</returns>
    private static Dictionary<string, string> Documented()
    {
        var documented = new Dictionary<string, string>(StringComparer.Ordinal);
        string? currentClass = null;
        foreach (string line in DocumentLines())
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Match heading = ClassHeading.Match(line);
                currentClass = heading.Success ? heading.Groups[1].Value : null;   // "## How the tests are written" ends a class's section
                continue;
            }

            Match test = TestLine.Match(line);
            if (test.Success && currentClass is not null)
            {
                string name = currentClass + "." + test.Groups[1].Value;
                Assert.False(documented.ContainsKey(name), $"{name} has two lines in TESTS.md");
                documented[name] = test.Groups[2].Value.Trim();
            }
        }
        return documented;
    }

    /// <summary>The tests that exist: every public method marked as a fact or a theory in this assembly.</summary>
    /// <returns>"Class.Test" for each.</returns>
    private static HashSet<string> Existing()
    {
        var existing = new HashSet<string>(StringComparer.Ordinal);
        foreach (Type type in typeof(TestsDocumentTests).Assembly.GetTypes())
        {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (method.GetCustomAttributes(typeof(FactAttribute), inherit: true).Length > 0)   // a theory is a kind of fact
                {
                    existing.Add(type.Name + "." + method.Name);
                }
            }
        }
        return existing;
    }

    [Fact]
    public void EveryTestHasALineInTheTestsDocument()
    {
        Dictionary<string, string> documented = Documented();
        HashSet<string> existing = Existing();
        Assert.True(existing.Count > 300, $"only {existing.Count} tests were found in the assembly");

        var missing = existing.Where(test => !documented.ContainsKey(test)).OrderBy(test => test, StringComparer.Ordinal).ToList();

        Assert.True(missing.Count == 0, "Add a line to TESTS.md, under the test's class, for: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryLineInTheTestsDocumentNamesARealTest()
    {
        HashSet<string> existing = Existing();

        var stale = Documented().Keys.Where(test => !existing.Contains(test)).OrderBy(test => test, StringComparer.Ordinal).ToList();

        Assert.True(stale.Count == 0, "TESTS.md explains tests that do not exist (renamed or removed?): " + string.Join(", ", stale));
    }

    [Fact]
    public void EveryLineSaysSomething()
    {
        var thin = Documented().Where(entry => entry.Value.Length < 20 || !entry.Value.EndsWith('.')).Select(entry => entry.Key).OrderBy(test => test, StringComparer.Ordinal).ToList();

        Assert.True(thin.Count == 0, "These lines in TESTS.md need a sentence that says what the test checks: " + string.Join(", ", thin));
    }
}
