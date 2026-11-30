using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>What one run of the layout audit covers.</summary>
public class AuditPlanTests
{
    [Fact]
    public void A_normal_run_poses_only_the_direction_the_language_is_read_in()
    {
        Assert.Equal(new[] { false }, AuditPlan.Directions(languageIsRightToLeft: false, thorough: false));
        Assert.Equal(new[] { true }, AuditPlan.Directions(languageIsRightToLeft: true, thorough: false));
    }

    [Fact]
    public void A_thorough_run_poses_both_directions_whatever_the_language()
    {
        Assert.Equal(new[] { false, true }, AuditPlan.Directions(languageIsRightToLeft: false, thorough: true));
        Assert.Equal(new[] { false, true }, AuditPlan.Directions(languageIsRightToLeft: true, thorough: true));
    }

    [Fact]
    public void A_normal_run_waits_briefly_and_a_thorough_one_in_full()
    {
        Assert.Equal(40, AuditPlan.SettleMilliseconds(400, thorough: false));
        Assert.Equal(40, AuditPlan.SettleMilliseconds(40, thorough: false));
        Assert.Equal(20, AuditPlan.SettleMilliseconds(20, thorough: false));
        Assert.Equal(400, AuditPlan.SettleMilliseconds(400, thorough: true));
    }
}
