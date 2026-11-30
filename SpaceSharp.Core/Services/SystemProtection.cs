using SpaceSharp.Models;

namespace SpaceSharp.Services;

/// <summary>Says which files and folders the operating system needs, so that nothing in SpaceSharp deletes them.</summary>
/// <remarks>A list of system places is never complete, so this is the last line and not the only one: the defaults of every
/// delete stay an allow-list of the user's own folders (DEVELOPING.md, "Anything that deletes"). What is listed here is refused
/// outright, whatever the user ticked.</remarks>
public sealed class SystemProtection
{
    private readonly bool _windows;
    private readonly StringComparison _comparison;
    private readonly string? _systemRoot;
    private readonly List<string[]> _trees = new();
    private readonly List<string[]> _items = new();
    private readonly List<string[]> _clearable = new();
    private readonly List<string[]> _anyDriveTrees = new();
    private readonly List<string[]> _anyDriveItems = new();

    private SystemProtection(bool windows, StringComparison comparison, string? systemRoot)
    {
        _windows = windows;
        _comparison = comparison;
        _systemRoot = systemRoot;
    }

    private static SystemProtection? _current;

    /// <summary>The rules for the machine SpaceSharp runs on.</summary>
    public static SystemProtection Current => _current ??= ForThisMachine();

    /// <summary>The rules for a Windows PC.</summary>
    /// <param name="systemDrive">The root of the drive Windows runs from, such as "C:\"; system folders are only looked for there, while page files, the Recycle Bin and System Volume Information are protected on every drive.</param>
    /// <returns>The rules; names are compared without regard to case.</returns>
    public static SystemProtection ForWindows(string systemDrive)
    {
        var rules = new SystemProtection(true, StringComparison.OrdinalIgnoreCase, WindowsRoot(systemDrive));
        rules.Trees("Windows", "Recovery", "Boot", "EFI", "$WinREAgent", "$SysReset", "Config.Msi", "Documents and Settings",
            @"Program Files\WindowsApps", @"Program Files\ModifiableWindowsApps", @"Program Files\Windows Defender",
            @"Program Files\Windows Defender Advanced Threat Protection", @"Program Files\Windows NT", @"Program Files\Windows Security",
            @"Program Files (x86)\Windows Defender", @"Program Files (x86)\Windows NT", @"ProgramData\Microsoft\Windows", @"ProgramData\Packages");
        rules.Items("Program Files", "Program Files (x86)", "ProgramData", "Users", @"Users\*",
            @"Users\*\NTUSER.DAT*", @"Users\*\ntuser.ini", @"Users\*\ntuser.pol", @"Users\*\AppData", @"Users\*\AppData\Local", @"Users\*\AppData\LocalLow",
            @"Users\*\AppData\Roaming", @"Users\*\AppData\Local\Packages", @"Users\*\AppData\Local\Packages\*", @"Users\*\AppData\Local\Microsoft\Windows\UsrClass.dat*",
            @"Users\*\Desktop", @"Users\*\Documents", @"Users\*\Downloads", @"Users\*\Pictures", @"Users\*\Music", @"Users\*\Videos");
        // What Insights offers to clear on purpose.
        rules.Clearable(@"Windows\Temp", @"Windows\SoftwareDistribution\Download");
        rules.AnyDriveTrees("$Recycle.Bin", "System Volume Information");
        rules.AnyDriveItems("pagefile.sys", "hiberfil.sys", "swapfile.sys", "bootmgr", "BOOTNXT", "BOOTSECT.BAK", "DumpStack.log", "DumpStack.log.tmp");
        return rules;
    }

    /// <summary>The rules for a Linux PC.</summary>
    /// <returns>The rules; names are compared exactly.</returns>
    public static SystemProtection ForLinux()
    {
        var rules = new SystemProtection(false, StringComparison.Ordinal, "/");
        rules.Trees("bin", "boot", "dev", "efi", "etc", "lib", "lib32", "lib64", "libx32", "lost+found", "proc", "run", "sbin", "sys", "usr", "var/lib", "swapfile", "swap.img");
        rules.Items("home", "home/*", "root", "var", "opt", "mnt", "media", "srv", "tmp", "snap");
        rules.Clearable("usr/local/*");
        return rules;
    }

    /// <summary>The rules for a Mac.</summary>
    /// <returns>The rules; names are compared without regard to case, as the default file system does.</returns>
    public static SystemProtection ForMac()
    {
        var rules = new SystemProtection(false, StringComparison.OrdinalIgnoreCase, "/");
        rules.Trees("System", "bin", "sbin", "usr", "etc", "dev", "cores", ".vol", "private/etc", "private/var/db", "private/var/vm", "Library/Apple");
        rules.Items("Users", "Users/*", "Users/*/Library", "Users/*/Desktop", "Users/*/Documents", "Users/*/Downloads", "Users/*/Pictures", "Users/*/Music", "Users/*/Movies",
            "Applications", "Library", "Volumes", "opt", "private", "private/var");
        rules.Clearable("usr/local/*");
        return rules;
    }

    private static SystemProtection ForThisMachine()
    {
        if (OperatingSystem.IsWindows())
        {
            string windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return ForWindows(windowsFolder.Length >= 3 ? windowsFolder[..3] : @"C:\");
        }
        return OperatingSystem.IsMacOS() ? ForMac() : ForLinux();
    }

    /// <summary>Whether a node of a scan is something the system needs.</summary>
    /// <param name="node">Any node; a group box or the free-space box is never protected, since neither can be deleted at all.</param>
    /// <returns>True for a real file or folder whose path <see cref="IsProtected(string)"/> refuses.</returns>
    public bool IsProtected(FsNode node) => node.IsReal && IsProtected(node.FullPath);

    /// <summary>Whether a path is something the system needs, or a folder that holds something it needs.</summary>
    /// <param name="fullPath">A full path in the form of the system these rules are for.</param>
    /// <returns>True for the root of any drive, a listed system file or folder, anything inside a listed system folder, and any folder
    /// that one of those sits in; false for everything else, the folders Insights clears included, and for a path
    /// that is not a full path.</returns>
    public bool IsProtected(string fullPath)
    {
        if (!TrySplit(fullPath, out string root, out string[] parts))
        {
            return false;
        }
        if (parts.Length == 0)
        {
            return true;
        }

        bool onSystemDrive = _systemRoot is not null && string.Equals(root, _systemRoot, _comparison);
        if (onSystemDrive && _clearable.Any(pattern => parts.Length >= pattern.Length && Matches(parts, pattern, pattern.Length)))
        {
            return false;
        }
        if (Refuses(parts, _anyDriveTrees, _anyDriveItems))
        {
            return true;
        }
        return onSystemDrive && Refuses(parts, _trees, _items);
    }

    /// <summary>True when the path is in a protected tree, is a protected item, or is a folder on the way down to either.</summary>
    private bool Refuses(string[] parts, List<string[]> trees, List<string[]> items) =>
        trees.Any(pattern => parts.Length >= pattern.Length && Matches(parts, pattern, pattern.Length))
        || items.Any(pattern => parts.Length == pattern.Length && Matches(parts, pattern, pattern.Length))
        || trees.Concat(items).Any(pattern => parts.Length < pattern.Length && Matches(parts, pattern, parts.Length));

    /// <summary>Compares the first names of a path with the first names of a pattern.</summary>
    /// <param name="parts">The path's names.</param>
    /// <param name="pattern">The pattern's names.</param>
    /// <param name="count">How many names to compare; neither sequence may be shorter.</param>
    private bool Matches(string[] parts, string[] pattern, int count)
    {
        for (int index = 0; index < count; index++)
        {
            if (!NameMatches(parts[index], pattern[index]))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>One name against one pattern name: "*" is any name, a trailing "*" any ending.</summary>
    private bool NameMatches(string name, string pattern)
    {
        if (pattern == "*")
        {
            return true;
        }
        return pattern.EndsWith('*') ? name.StartsWith(pattern[..^1], _comparison) : string.Equals(name, pattern, _comparison);
    }

    /// <summary>Splits a full path into its root and the names under it.</summary>
    /// <param name="fullPath">The path; a trailing separator is ignored.</param>
    /// <param name="root">"C:\" or "\\server\share\" on Windows, "/" elsewhere.</param>
    /// <param name="parts">The names under the root, none for the root itself.</param>
    /// <returns>False for an empty or relative path.</returns>
    private bool TrySplit(string fullPath, out string root, out string[] parts)
    {
        root = string.Empty;
        parts = Array.Empty<string>();
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return false;
        }

        if (!_windows)
        {
            if (fullPath[0] != '/')
            {
                return false;
            }
            root = "/";
            parts = fullPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return true;
        }

        string path = fullPath.Replace('/', '\\');
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path[4..];
        }
        if (path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            string[] names = path.Split('\\', StringSplitOptions.RemoveEmptyEntries);
            if (names.Length < 2)
            {
                return false;
            }
            root = $@"\\{names[0]}\{names[1]}\";
            parts = names[2..];
            return true;
        }
        if (path.Length < 2 || path[1] != ':')
        {
            return false;
        }
        root = WindowsRoot(path);
        parts = path[2..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return true;
    }

    /// <summary>"c:" or "C:\Windows" to "C:\".</summary>
    private static string WindowsRoot(string path) => char.ToUpperInvariant(path[0]) + @":\";

    private void Trees(params string[] patterns) => _trees.AddRange(patterns.Select(Split));
    private void Items(params string[] patterns) => _items.AddRange(patterns.Select(Split));
    private void Clearable(params string[] patterns) => _clearable.AddRange(patterns.Select(Split));
    private void AnyDriveTrees(params string[] patterns) => _anyDriveTrees.AddRange(patterns.Select(Split));
    private void AnyDriveItems(params string[] patterns) => _anyDriveItems.AddRange(patterns.Select(Split));

    private static string[] Split(string pattern) => pattern.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
}
