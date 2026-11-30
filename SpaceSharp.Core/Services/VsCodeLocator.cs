namespace SpaceSharp.Services;

/// <summary>Works out where Visual Studio Code's command-line launcher can be, without touching the disk: the caller checks which
/// of the candidates exists.</summary>
public static class VsCodeLocator
{
    /// <summary>The places the <c>code</c> launcher can be, most likely first: every folder on the PATH, then where the installers put it.</summary>
    /// <param name="isWindows">True on Windows, where the launcher is <c>code.cmd</c>.</param>
    /// <param name="isMac">True on macOS, where the launcher sits inside the app bundle.</param>
    /// <param name="variable">Reads an environment variable (PATH, LOCALAPPDATA, ProgramFiles, HOME); null or empty for one that is not set.</param>
    /// <returns>Full paths without duplicates; none of them is checked for existence.</returns>
    public static List<string> Candidates(bool isWindows, bool isMac, Func<string, string?> variable)
    {
        string launcher = isWindows ? "code.cmd" : "code";
        char separator = isWindows ? ';' : ':';
        char slash = isWindows ? '\\' : '/';
        var candidates = new List<string>();

        foreach (string folder in (variable("PATH") ?? string.Empty).Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            candidates.Add(folder.TrimEnd(slash) + slash + launcher);
        }

        if (isWindows)
        {
            // The per-user installer, which is the usual one, then the one for all users.
            AddUnder(candidates, variable("LOCALAPPDATA"), @"Programs\Microsoft VS Code\bin\code.cmd", slash);
            AddUnder(candidates, variable("ProgramFiles"), @"Microsoft VS Code\bin\code.cmd", slash);
        }
        else if (isMac)
        {
            const string inBundle = "Visual Studio Code.app/Contents/Resources/app/bin/code";
            candidates.Add("/Applications/" + inBundle);
            AddUnder(candidates, variable("HOME"), "Applications/" + inBundle, slash);
        }
        else
        {
            candidates.Add("/usr/bin/code");
            candidates.Add("/usr/share/code/bin/code");
            candidates.Add("/snap/bin/code");
        }
        return candidates.Distinct(isWindows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal).ToList();
    }

    /// <summary>Adds a path under a folder when the folder is known.</summary>
    private static void AddUnder(List<string> candidates, string? folder, string rest, char slash)
    {
        if (!string.IsNullOrWhiteSpace(folder))
        {
            candidates.Add(folder.TrimEnd(slash) + slash + rest);
        }
    }
}
