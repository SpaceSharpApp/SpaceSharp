using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>Telling which version of the SpaceSharp extension Visual Studio Code has.</summary>
public class VsCodeExtensionsTests
{
    private static Func<string, string?> Variables(params (string Name, string Value)[] set) =>
        name => set.Where(entry => entry.Name == name).Select(entry => entry.Value).FirstOrDefault();

    [Fact]
    public void The_extensions_folder_is_under_the_users_own_folder()
    {
        Assert.Equal(@"C:\Users\Sam\.vscode\extensions", VsCodeExtensions.Folder(isWindows: true, Variables(("USERPROFILE", @"C:\Users\Sam\"))));
        Assert.Equal("/home/sam/.vscode/extensions", VsCodeExtensions.Folder(isWindows: false, Variables(("HOME", "/home/sam"))));
        Assert.Null(VsCodeExtensions.Folder(isWindows: true, Variables(("HOME", "/home/sam"))));
    }

    [Fact]
    public void Nothing_is_installed_when_no_folder_is_the_extensions()
    {
        Assert.Null(VsCodeExtensions.Installed(Array.Empty<string>(), null));
        Assert.Null(VsCodeExtensions.Installed(new[] { "ms-python.python-2026.1.0", "clearanceclarence.spacesharper-3.0.0", "clearanceclarence.spacesharp" }, null));
    }

    [Fact]
    public void The_installed_version_is_the_newest_of_the_extensions_folders()
    {
        string[] folders = { "ms-python.python-2026.1.0", "clearanceclarence.spacesharp-3.0.0", "ClearanceClarence.SpaceSharp-3.1.0", "clearanceclarence.spacesharp-2.11.1" };

        Assert.Equal(new Version(3, 1, 0), VsCodeExtensions.Installed(folders, null));
    }

    [Fact]
    public void A_folder_marked_obsolete_does_not_count()
    {
        string[] folders = { "clearanceclarence.spacesharp-3.0.0", "clearanceclarence.spacesharp-3.1.0" };

        Assert.Equal(new Version(3, 0, 0), VsCodeExtensions.Installed(folders, "{\"clearanceclarence.spacesharp-3.1.0\":true}"));
        Assert.Null(VsCodeExtensions.Installed(folders, "{\"clearanceclarence.spacesharp-3.0.0\":true,\"clearanceclarence.spacesharp-3.1.0\":true}"));
        Assert.Equal(new Version(3, 1, 0), VsCodeExtensions.Installed(folders, "not json at all"));
    }

    [Fact]
    public void A_version_is_read_from_a_folder_name_with_a_system_after_it()
    {
        Assert.Equal(new Version(3, 1, 0), VsCodeExtensions.VersionOf("clearanceclarence.spacesharp-3.1.0-win32-x64"));
        Assert.Null(VsCodeExtensions.VersionOf("clearanceclarence.spacesharp-latest"));
    }

    [Fact]
    public void Older_means_installed_and_below_what_the_app_carries()
    {
        Assert.True(VsCodeExtensions.IsOlder(new Version(3, 0, 0), "3.1.0"));
        Assert.True(VsCodeExtensions.IsOlder(new Version(3, 9, 0), "3.10.0"));
        Assert.False(VsCodeExtensions.IsOlder(new Version(3, 1, 0), "3.1.0"));
        Assert.False(VsCodeExtensions.IsOlder(new Version(3, 2, 0), "3.1.0"));
        Assert.False(VsCodeExtensions.IsOlder(null, "3.1.0"));
        Assert.False(VsCodeExtensions.IsOlder(new Version(3, 0, 0), "unknown"));
    }
}
