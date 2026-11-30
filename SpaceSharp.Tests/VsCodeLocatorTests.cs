using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>Finding Visual Studio Code's command-line launcher.</summary>
public class VsCodeLocatorTests
{
    private static Func<string, string?> Variables(params (string Name, string Value)[] set) =>
        name => set.Where(entry => entry.Name == name).Select(entry => entry.Value).FirstOrDefault();

    [Fact]
    public void Windows_looks_on_the_path_first_then_where_the_installers_put_it()
    {
        List<string> candidates = VsCodeLocator.Candidates(isWindows: true, isMac: false, Variables(
            ("PATH", @"C:\Tools;C:\Windows\"),
            ("LOCALAPPDATA", @"C:\Users\Sam\AppData\Local"),
            ("ProgramFiles", @"C:\Program Files")));

        Assert.Equal(new[]
        {
            @"C:\Tools\code.cmd",
            @"C:\Windows\code.cmd",
            @"C:\Users\Sam\AppData\Local\Programs\Microsoft VS Code\bin\code.cmd",
            @"C:\Program Files\Microsoft VS Code\bin\code.cmd"
        }, candidates);
    }

    [Fact]
    public void Windows_lists_a_folder_once_whatever_its_case()
    {
        List<string> candidates = VsCodeLocator.Candidates(isWindows: true, isMac: false, Variables(("PATH", @"C:\Tools;c:\tools")));

        Assert.Single(candidates);
    }

    [Fact]
    public void Mac_looks_inside_the_app_bundle()
    {
        List<string> candidates = VsCodeLocator.Candidates(isWindows: false, isMac: true, Variables(("PATH", "/usr/local/bin"), ("HOME", "/Users/sam")));

        Assert.Equal(new[]
        {
            "/usr/local/bin/code",
            "/Applications/Visual Studio Code.app/Contents/Resources/app/bin/code",
            "/Users/sam/Applications/Visual Studio Code.app/Contents/Resources/app/bin/code"
        }, candidates);
    }

    [Fact]
    public void Linux_looks_on_the_path_and_in_the_package_locations()
    {
        List<string> candidates = VsCodeLocator.Candidates(isWindows: false, isMac: false, Variables(("PATH", "/usr/bin:/home/sam/bin")));

        Assert.Equal(new[] { "/usr/bin/code", "/home/sam/bin/code", "/usr/share/code/bin/code", "/snap/bin/code" }, candidates);
    }

    [Fact]
    public void Missing_variables_leave_only_the_fixed_places()
    {
        Assert.Empty(VsCodeLocator.Candidates(isWindows: true, isMac: false, _ => null));
        Assert.Equal(new[] { "/usr/bin/code", "/usr/share/code/bin/code", "/snap/bin/code" }, VsCodeLocator.Candidates(isWindows: false, isMac: false, _ => null));
        Assert.Equal(new[] { "/Applications/Visual Studio Code.app/Contents/Resources/app/bin/code" }, VsCodeLocator.Candidates(isWindows: false, isMac: true, _ => null));
    }
}
