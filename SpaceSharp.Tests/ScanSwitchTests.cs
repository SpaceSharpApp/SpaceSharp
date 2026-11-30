using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>Matching saved scans to places for the scan switcher.</summary>
public class ScanSwitchTests
{
    [Theory]
    [InlineData(@"C:\", @"C:", true)]
    [InlineData(@"C:\", @"c:\", true)]
    [InlineData(@"C:\Projects\", @"C:\Projects", true)]
    [InlineData(@"C:\", @"D:\", false)]
    [InlineData(@"C:\", @"C:\Projects", false)]
    public void SamePlace_ignores_trailing_separators_and_case(string first, string second, bool expected)
    {
        Assert.Equal(expected, ScanSwitch.SamePlace(first, second, ignoreCase: true));
    }

    [Fact]
    public void SamePlace_respects_case_where_file_names_do()
    {
        Assert.False(ScanSwitch.SamePlace("/home/Sam", "/home/sam", ignoreCase: false));
        Assert.True(ScanSwitch.SamePlace("/home/sam/", "/home/sam", ignoreCase: false));
    }

    [Fact]
    public void SamePlace_keeps_a_bare_root()
    {
        Assert.True(ScanSwitch.SamePlace("/", "/", ignoreCase: false));
        Assert.False(ScanSwitch.SamePlace("/", "/home", ignoreCase: false));
    }

    [Fact]
    public void NotScanned_lists_drives_without_a_save_in_order()
    {
        List<string> left = ScanSwitch.NotScanned(new[] { @"C:\", @"D:\", @"F:\" }, new[] { @"d:\", @"C:\Projects" }, ignoreCase: true);

        Assert.Equal(new[] { @"C:\", @"F:\" }, left);
    }

    [Fact]
    public void NotScanned_is_empty_when_every_drive_has_a_save()
    {
        Assert.Empty(ScanSwitch.NotScanned(new[] { @"C:\" }, new[] { @"C:\" }, ignoreCase: true));
    }
}
