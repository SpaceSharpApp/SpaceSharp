using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>What SpaceSharp refuses to delete, on each system.</summary>
public class SystemProtectionTests
{
    private static readonly SystemProtection Windows = SystemProtection.ForWindows(@"C:\");

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"D:\")]
    [InlineData(@"\\nas\media\")]
    [InlineData(@"C:\Windows")]
    [InlineData(@"C:\Windows\System32\drivers\etc\hosts")]
    [InlineData(@"c:\windows\explorer.exe")]
    [InlineData(@"C:\pagefile.sys")]
    [InlineData(@"D:\pagefile.sys")]
    [InlineData(@"C:\hiberfil.sys")]
    [InlineData(@"D:\System Volume Information\tracking.log")]
    [InlineData(@"E:\$Recycle.Bin")]
    [InlineData(@"C:\Program Files")]
    [InlineData(@"C:\Program Files\WindowsApps\Microsoft.ScreenSketch_11\SnippingTool.exe")]
    [InlineData(@"C:\ProgramData")]
    [InlineData(@"C:\ProgramData\Microsoft")]
    [InlineData(@"C:\Users")]
    [InlineData(@"C:\Users\Sam")]
    [InlineData(@"C:\Users\Sam\NTUSER.DAT")]
    [InlineData(@"C:\Users\Sam\ntuser.dat.LOG1")]
    [InlineData(@"C:\Users\Sam\Documents")]
    [InlineData(@"C:\Users\Sam\AppData\Local")]
    [InlineData(@"C:\Users\Sam\AppData\Local\Microsoft")]
    [InlineData(@"C:\Users\Sam\AppData\Local\Microsoft\Windows\UsrClass.dat")]
    [InlineData(@"C:\Users\Sam\AppData\Local\Packages\Microsoft.ScreenSketch_8wekyb3d8bbwe")]
    [InlineData(@"\\?\C:\Windows\System32")]
    public void WindowsKeepsWhatItNeeds(string path)
    {
        Assert.True(Windows.IsProtected(path));
    }

    [Theory]
    [InlineData(@"C:\Users\Sam\Downloads\Windows11_24H2.iso")]
    [InlineData(@"C:\Users\Sam\Documents\Taxes\2024.pdf")]
    [InlineData(@"C:\Users\Sam\AppData\Local\Temp")]
    [InlineData(@"C:\Users\Sam\AppData\Local\Microsoft\Windows\INetCache\IE\cached.htm")]
    [InlineData(@"C:\Users\Sam\AppData\Local\Packages\Microsoft.ScreenSketch_8wekyb3d8bbwe\TempState\shot.png")]
    [InlineData(@"C:\Program Files\Some Game")]
    [InlineData(@"C:\Program Files (x86)\Steam\steamapps\common\Euro Truck Simulator 2")]
    [InlineData(@"C:\ProgramData\Some Vendor\cache.bin")]
    [InlineData(@"C:\Windows.old")]
    [InlineData(@"C:\Windows\Temp")]
    [InlineData(@"C:\Windows\Temp\setup.log")]
    [InlineData(@"C:\Windows\SoftwareDistribution\Download\abc\update.cab")]
    [InlineData(@"C:\Projects\old-site\node_modules")]
    [InlineData(@"D:\Windows")]
    [InlineData(@"D:\Users\Sam")]
    [InlineData(@"D:\Games\pagefile.sys")]
    [InlineData(@"\\nas\media\Films\film.mkv")]
    [InlineData(@"relative\path.txt")]
    [InlineData("")]
    public void WindowsLetsTheRestGo(string path)
    {
        Assert.False(Windows.IsProtected(path));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/etc/fstab")]
    [InlineData("/usr")]
    [InlineData("/usr/bin/bash")]
    [InlineData("/usr/local")]
    [InlineData("/boot")]
    [InlineData("/home")]
    [InlineData("/home/sam")]
    [InlineData("/var")]
    [InlineData("/var/lib/dpkg/status")]
    [InlineData("/swapfile")]
    public void LinuxKeepsWhatItNeeds(string path)
    {
        Assert.True(SystemProtection.ForLinux().IsProtected(path));
    }

    [Theory]
    [InlineData("/home/sam/Downloads/big.iso")]
    [InlineData("/home/sam/.cache")]
    [InlineData("/usr/local/games/old")]
    [InlineData("/var/log/syslog.1")]
    [InlineData("/opt/some-app")]
    [InlineData("/ETC/fstab")]
    public void LinuxLetsTheRestGo(string path)
    {
        Assert.False(SystemProtection.ForLinux().IsProtected(path));
    }

    [Theory]
    [InlineData("/System/Library/CoreServices", true)]
    [InlineData("/system/Library", true)]
    [InlineData("/Users/sam", true)]
    [InlineData("/Users/sam/Library", true)]
    [InlineData("/Applications", true)]
    [InlineData("/Applications/Old Game.app", false)]
    [InlineData("/Users/sam/Library/Caches/com.example", false)]
    [InlineData("/Users/sam/Movies/trip.mov", false)]
    public void TheMacRulesFollowTheSameShape(string path, bool expected)
    {
        Assert.Equal(expected, SystemProtection.ForMac().IsProtected(path));
    }

    [Fact]
    public void ANodeIsJudgedByItsPath()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode windows = TestTree.Dir("Windows", root);
        FsNode hosts = TestTree.File(windows, "hosts", 1);
        FsNode games = TestTree.Dir("Games", root);
        FsNode save = TestTree.File(games, "save.dat", 1);
        TestTree.Finish(root);

        Assert.True(Windows.IsProtected(root));
        Assert.True(Windows.IsProtected(hosts));
        Assert.False(Windows.IsProtected(games));
        Assert.False(Windows.IsProtected(save));
        Assert.False(Windows.IsProtected(new FsNode("2 files", NodeKind.Group, games)));
    }
}
