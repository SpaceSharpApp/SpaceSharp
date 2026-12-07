using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>How an attempt to install the extension ended.</summary>
public enum VsCodeInstall
{
    /// <summary>Visual Studio Code took the extension.</summary>
    Installed,
    /// <summary>Visual Studio Code's launcher was not found on this computer.</summary>
    NotFound,
    /// <summary>The launcher ran and refused, or could not be run; the detail says why.</summary>
    Failed
}

/// <summary>Installs the SpaceSharp extension that ships inside the app into Visual Studio Code, through VS Code's own command line.</summary>
/// <remarks>Nothing is downloaded: the package is a resource of this program, written to a temporary file for VS Code to read. The
/// app also notes its own path beside its settings, which is how the extension finds the program on every system.</remarks>
public static class VsCodeExtension
{
    private const string PackageResource = "spacesharp.vsix";
    /// <summary>The file the extension reads to find this program, in the settings folder.</summary>
    private const string PathNoteName = "exe-path.txt";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(90);
    private static string? _shippedVersion;

    /// <summary>The version of the extension inside the app, read from the package's own manifest; the app's version when the
    /// package cannot be read, since the two are kept in step.</summary>
    public static string ShippedVersion => _shippedVersion ??= ReadShippedVersion();

    /// <summary>Looks in the folder Visual Studio Code keeps its extensions in for the SpaceSharp extension.</summary>
    /// <returns>Known is false when there is no such folder to look in, as with a portable VS Code or one that was never started;
    /// otherwise Version is the installed version, or null when the extension is not installed.</returns>
    public static (bool Known, Version? Version) Installed()
    {
        try
        {
            string? folder = VsCodeExtensions.Folder(OperatingSystem.IsWindows(), Environment.GetEnvironmentVariable);
            if (folder is null || !Directory.Exists(folder))
            {
                return (false, null);
            }
            string obsoletePath = Path.Combine(folder, VsCodeExtensions.ObsoleteFile);
            string? obsolete = File.Exists(obsoletePath) ? File.ReadAllText(obsoletePath) : null;
            var names = Directory.GetDirectories(folder).Select(Path.GetFileName).OfType<string>().ToList();

            return (true, VsCodeExtensions.Installed(names, obsolete));
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            return (false, null);
        }
    }

    /// <summary>Reads the version from the package.json inside the embedded package.</summary>
    /// <returns>The version, or the app's own when the package or its manifest cannot be read.</returns>
    private static string ReadShippedVersion()
    {
        try
        {
            using Stream? source = typeof(VsCodeExtension).Assembly.GetManifestResourceStream(PackageResource);
            if (source is not null)
            {
                using var package = new ZipArchive(source, ZipArchiveMode.Read);
                if (package.GetEntry("extension/package.json") is { } entry)
                {
                    using Stream manifest = entry.Open();
                    using var json = JsonDocument.Parse(manifest);
                    if (json.RootElement.TryGetProperty("version", out JsonElement version) && version.GetString() is { Length: > 0 } text)
                    {
                        return text;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException || ex.IsFileSystemFailure())
        {
            // An unreadable package is reported when it is installed; here the app's version stands in.
        }

        return AppInfo.Version;
    }

    /// <summary>Installs or updates the extension.</summary>
    /// <returns>How it ended, and for a failure what VS Code or the system said.</returns>
    public static async Task<(VsCodeInstall Result, string Detail)> InstallAsync()
    {
        string? launcher = VsCodeLocator
            .Candidates(OperatingSystem.IsWindows(), OperatingSystem.IsMacOS(), Environment.GetEnvironmentVariable)
            .FirstOrDefault(File.Exists);
        if (launcher is null)
        {
            return (VsCodeInstall.NotFound, string.Empty);
        }

        string package = Path.Combine(Path.GetTempPath(), "SpaceSharp-" + PackageResource);
        try
        {
            using (Stream? source = typeof(VsCodeExtension).Assembly.GetManifestResourceStream(PackageResource))
            {
                if (source is null)
                {
                    return (VsCodeInstall.Failed, PackageResource);
                }
                using FileStream target = File.Create(package);
                await source.CopyToAsync(target);
            }
            NoteProgramPath();

            var start = new ProcessStartInfo(launcher)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            start.ArgumentList.Add("--install-extension");
            start.ArgumentList.Add(package);
            start.ArgumentList.Add("--force");
            using var process = Process.Start(start);
            if (process is null)
            {
                return (VsCodeInstall.Failed, launcher);
            }
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> errors = process.StandardError.ReadToEndAsync();
            using var limit = new CancellationTokenSource(Patience);
            await process.WaitForExitAsync(limit.Token);
            string said = ((await errors).Trim() + "\n" + (await output).Trim()).Trim();
            return process.ExitCode == 0 ? (VsCodeInstall.Installed, string.Empty) : (VsCodeInstall.Failed, said);
        }
        catch (Exception ex) when (ex.IsLaunchFailure() || ex.IsFileSystemFailure() || ex is OperationCanceledException)
        {
            return (VsCodeInstall.Failed, ex.Message);
        }
        finally
        {
            try
            {
                File.Delete(package);
            }
            catch (Exception ex) when (ex.IsFileSystemFailure())
            {
                // A temporary file that stays is the system's to clear.
            }
        }
    }

    /// <summary>Writes this program's path beside the settings, where the extension looks for it.</summary>
    private static void NoteProgramPath()
    {
        if (Environment.ProcessPath is not { } program)
        {
            return;
        }
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceSharp");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, PathNoteName), program);
    }
}
