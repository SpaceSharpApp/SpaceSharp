namespace SpaceSharp.Services;

/// <summary>What Visual Studio Code has of the SpaceSharp extension, read from the folder VS Code keeps its extensions in, so
/// Settings can say whether the extension is installed and whether it is older than the one inside the app.</summary>
/// <remarks>VS Code unpacks each extension into a folder named publisher.name-version. An extension that was removed or replaced
/// keeps its folder until VS Code clears it, and is listed in a file named .obsolete in the meantime. The functions here work on
/// names and text handed to them, so they give the same answer on every PC; reading the disk is the caller's part.</remarks>
public static class VsCodeExtensions
{
    /// <summary>The extension's identifier, as its folder name starts: publisher, a dot, name.</summary>
    public const string Id = "clearanceclarence.spacesharp";

    /// <summary>The name of the file in the extensions folder that lists folders VS Code no longer uses.</summary>
    public const string ObsoleteFile = ".obsolete";

    /// <summary>Where Visual Studio Code keeps a user's extensions.</summary>
    /// <param name="isWindows">True for Windows, where the user's folder is in USERPROFILE; elsewhere it is HOME.</param>
    /// <param name="variable">Reads an environment variable; null when it is not set.</param>
    /// <returns>The folder's path, which may not exist; null when the user's folder is not known.</returns>
    public static string? Folder(bool isWindows, Func<string, string?> variable)
    {
        string? home = variable(isWindows ? "USERPROFILE" : "HOME");
        if (string.IsNullOrWhiteSpace(home))
        {
            return null;
        }
        char slash = isWindows ? '\\' : '/';

        return home.TrimEnd(slash) + slash + ".vscode" + slash + "extensions";
    }

    /// <summary>The version of the SpaceSharp extension that is installed.</summary>
    /// <param name="folderNames">The names of the folders in VS Code's extensions folder.</param>
    /// <param name="obsolete">The content of the .obsolete file there; null or empty when there is none.</param>
    /// <returns>The newest version among the extension's folders that are still in use; null when it is not installed.</returns>
    public static Version? Installed(IEnumerable<string> folderNames, string? obsolete)
    {
        Version? newest = null;
        foreach (string name in folderNames)
        {
            if (VersionOf(name) is { } version && !IsObsolete(name, obsolete) && (newest is null || version > newest))
            {
                newest = version;
            }
        }

        return newest;
    }

    /// <summary>True when the installed extension is older than the one the app carries.</summary>
    /// <param name="installed">The installed version; null when the extension is not installed, which is not "older".</param>
    /// <param name="shipped">The version inside the app, as text; one that cannot be read counts as not newer.</param>
    /// <returns>True when an update is there to offer.</returns>
    public static bool IsOlder(Version? installed, string? shipped) =>
        installed is not null && Version.TryParse(shipped, out Version? carried) && installed < carried;

    /// <summary>Reads the version out of an extension folder's name.</summary>
    /// <param name="folderName">A folder name such as clearanceclarence.spacesharp-3.1.0.</param>
    /// <returns>The version; null when the folder is another extension's or its name ends in no version.</returns>
    internal static Version? VersionOf(string folderName)
    {
        if (folderName.Length <= Id.Length + 1 || folderName[Id.Length] != '-' || !folderName.StartsWith(Id, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        // A build for one system has the system after the version: 3.1.0-win32-x64.
        string rest = folderName[(Id.Length + 1)..];
        int dash = rest.IndexOf('-', StringComparison.Ordinal);

        return Version.TryParse(dash < 0 ? rest : rest[..dash], out Version? version) ? version : null;
    }

    /// <summary>True when the .obsolete file names a folder. The file is a small JSON object whose keys are folder names; looking
    /// for the quoted name is enough, and a file that is damaged then hides nothing.</summary>
    /// <param name="folderName">The folder's name.</param>
    /// <param name="obsolete">The file's content; null or empty when there is none.</param>
    /// <returns>True when VS Code has marked the folder as no longer in use.</returns>
    private static bool IsObsolete(string folderName, string? obsolete) =>
        !string.IsNullOrEmpty(obsolete) && obsolete.Contains("\"" + folderName + "\"", StringComparison.OrdinalIgnoreCase);
}
