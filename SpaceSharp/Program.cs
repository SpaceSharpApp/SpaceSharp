using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Principal;
using Avalonia;
using SpaceSharp.Util;
using Velopack;

namespace SpaceSharp;

/// <summary>Process entry: runs the Velopack hooks, makes sure the app runs as administrator on Windows, then starts the Avalonia app.</summary>
internal static class Program
{
    /// <summary>Marks the copy that was started as administrator, so it never starts another.</summary>
    private const string ElevatedFlag = "--elevated";

    // No Avalonia or SynchronizationContext-reliant code before AppMain runs.
    /// <summary>Entry point.</summary>
    /// <param name="args">Raw command-line arguments, handed to the app as <see cref="App.StartupArgs"/>.</param>
    /// <returns>The app's exit code when the last window closes, or 0 from the copy that only started the elevated one; Velopack hooks
    /// may exit before either.</returns>
    [STAThread]
    public static int Main(string[] args)
    {
        // Velopack install/update hooks may exit the process.
        VelopackApp.Build().Run();

        if (OperatingSystem.IsWindows() && StartedElevatedCopy(args))
        {
            return 0;
        }

        App.StartupArgs = args;
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Starts this app again as administrator when it is not one yet, so drives can be read from their file table.</summary>
    /// <remarks>Windows shows its permission prompt. When that is declined the app goes on as it is, and reads drives folder by
    /// folder. Not done under a debugger, for the sample PC, for a screenshot or audit run, or when the command line says not to.</remarks>
    /// <param name="args">The command line, passed on to the new copy.</param>
    /// <returns>True when the elevated copy was started and this one should end.</returns>
    [SupportedOSPlatform("windows")]
    private static bool StartedElevatedCopy(string[] args)
    {
        var wanted = CommandLine.Parse(args);
        bool stayAsIs = wanted.NoElevate || wanted.Mock || wanted.ShowHelp || wanted.Audit is not null || wanted.Shot is not null
            || Array.IndexOf(args, ElevatedFlag) >= 0 || Debugger.IsAttached;
        if (stayAsIs || IsElevated() || Environment.ProcessPath is not { } exe)
        {
            return false;
        }

        var start = new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.CurrentDirectory };
        foreach (string argument in args)
        {
            // An elevated process may start in another folder, so a path that is relative here is made whole first.
            bool isPath = !argument.StartsWith('-') && (File.Exists(argument) || Directory.Exists(argument));
            start.ArgumentList.Add(isPath ? Path.GetFullPath(argument) : argument);
        }
        start.ArgumentList.Add(ElevatedFlag);
        try
        {
            using var copy = Process.Start(start);
            return true;
        }
        catch (Win32Exception)
        {
            // The permission prompt was declined.
            return false;
        }
    }

    /// <summary>True when this process runs as administrator.</summary>
    /// <returns>True for an elevated process.</returns>
    [SupportedOSPlatform("windows")]
    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>The Avalonia configuration; public so the designer and previewer can find it by name.</summary>
    /// <returns>A builder for <see cref="App"/> with platform detection, the Inter font and trace logging; not yet started.</returns>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();
}
