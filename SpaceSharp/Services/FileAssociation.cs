using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace SpaceSharp.Services;

/// <summary>Gives saved scans their own icon and makes a double-click open them here, under HKEY_CURRENT_USER.</summary>
/// <remarks>The icon is a file of its own, written beside the settings from the copy embedded in the app, because Explorer
/// reads icons from disk and the portable exe has no folder of its own to keep one in.</remarks>
[SupportedOSPlatform("windows")]
public static class FileAssociation
{
    /// <summary>The registry name of the file type both extensions point at.</summary>
    private const string TypeKey = "SpaceSharp.ScanFile";
    /// <summary>What Explorer shows in its Type column.</summary>
    private const string TypeName = "SpaceSharp scan";
    private const string Classes = @"Software\Classes\";
    private const string IconResource = "ScanFile.ico";
    private const int AssociationChanged = 0x08000000;

    /// <summary>Registers .sharpmap, and .sscan from before 3.0, to open with this exe and show the saved-scan icon.</summary>
    /// <remarks>Run on every start so the entry follows the exe when it moves; nothing is written when it is already right,
    /// and Explorer is only told to refresh its icons when something changed.</remarks>
    /// <exception cref="System.Security.SecurityException">The current user cannot write under HKEY_CURRENT_USER\Software\Classes.</exception>
    /// <exception cref="IOException">The icon file could not be written.</exception>
    public static void Register()
    {
        if (Environment.ProcessPath is not { } exePath)
        {
            return;
        }

        string command = $"\"{exePath}\" \"%1\"";
        string icon = $"\"{WriteIcon()}\"";
        bool changed = Set(Classes + TypeKey, TypeName);
        changed |= Set(Classes + TypeKey + @"\DefaultIcon", icon);
        changed |= Set(Classes + TypeKey + @"\shell\open\command", command);
        foreach (string extension in new[] { ScanFile.Extension, ScanFile.LegacyExtension })
        {
            changed |= Set(Classes + extension, TypeKey);
        }
        if (changed)
        {
            SHChangeNotify(AssociationChanged, 0, IntPtr.Zero, IntPtr.Zero);
        }
    }

    /// <summary>Writes a key's default value unless it already holds it.</summary>
    /// <returns>True when the registry was changed.</returns>
    private static bool Set(string keyPath, string value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath);
        if (key.GetValue(null) as string == value)
        {
            return false;
        }
        key.SetValue(null, value);
        return true;
    }

    /// <summary>Puts the saved-scan icon in %LocalAppData%\SpaceSharp, replacing a copy of another size (an older drawing).</summary>
    /// <returns>The icon file's full path.</returns>
    private static string WriteIcon()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceSharp");
        string path = Path.Combine(folder, IconResource);
        using Stream? source = typeof(FileAssociation).Assembly.GetManifestResourceStream(IconResource);
        if (source is null)
        {
            return path;
        }
        if (!File.Exists(path) || new FileInfo(path).Length != source.Length)
        {
            Directory.CreateDirectory(folder);
            using FileStream target = File.Create(path);
            source.CopyTo(target);
        }
        return path;
    }

    [DllImport("shell32.dll")] private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
}
