using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>Leaving the system's own small partitions out of the drives offered for scanning.</summary>
public class SystemVolumesTests
{
    private const long Megabyte = 1024L * 1024;
    private const long Gigabyte = 1024 * Megabyte;

    [Fact]
    public void A_small_fixed_drive_is_reserved_whatever_its_label()
    {
        Assert.True(SystemVolumes.IsReserved("System Reserved", 50 * Megabyte, isFixed: true));
        Assert.True(SystemVolumes.IsReserved(null, 500 * Megabyte, isFixed: true));
        Assert.True(SystemVolumes.IsReserved("Data", 999 * Megabyte, isFixed: true));
    }

    [Fact]
    public void A_recovery_partition_over_a_gigabyte_is_reserved_by_its_label()
    {
        Assert.True(SystemVolumes.IsReserved("Recovery", 2 * Gigabyte, isFixed: true));
        Assert.True(SystemVolumes.IsReserved(" winre_drv ", 3 * Gigabyte, isFixed: true));
    }

    [Theory]
    [InlineData("Data", Gigabyte - 1, true)]              // under 1 GB: reserved whatever it is called
    [InlineData("Data", Gigabyte, false)]                 // at 1 GB the label decides
    [InlineData("Recovery", Gigabyte, true)]
    [InlineData("Recovery", 4 * Gigabyte - 1, true)]      // a telling label counts up to 4 GB
    [InlineData("Recovery", 4 * Gigabyte, false)]
    public void The_limits_are_one_gigabyte_and_four(string label, long bytes, bool expected)
    {
        Assert.Equal(expected, SystemVolumes.IsReserved(label, bytes, isFixed: true));
    }

    [Fact]
    public void An_ordinary_drive_is_not_reserved()
    {
        Assert.False(SystemVolumes.IsReserved("Local Disk", 952 * Gigabyte, isFixed: true));
        Assert.False(SystemVolumes.IsReserved("", 2 * Gigabyte, isFixed: true));
        Assert.False(SystemVolumes.IsReserved("Data", 2 * Gigabyte, isFixed: true));
    }

    [Fact]
    public void A_label_alone_does_not_reserve_a_large_drive()
    {
        Assert.False(SystemVolumes.IsReserved("Recovery", 200 * Gigabyte, isFixed: true));
        Assert.False(SystemVolumes.IsReserved("SYSTEM", 4 * Gigabyte, isFixed: true));
    }

    [Fact]
    public void A_removable_or_network_drive_is_never_reserved()
    {
        Assert.False(SystemVolumes.IsReserved("EFI", 200 * Megabyte, isFixed: false));
        Assert.False(SystemVolumes.IsReserved(null, 512 * Megabyte, isFixed: false));
    }
}
