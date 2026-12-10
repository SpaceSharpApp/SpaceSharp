using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>The map the locked achievements are drawn as: which frame each one is in and how the frames and boxes are arranged.</summary>
public class AchievementMapTests
{
    private static readonly Achievement[] All = Enum.GetValues<Achievement>();

    [Fact]
    public void EveryAchievementHasAGroupAndAWeightFromTwoToFive()
    {
        Assert.All(All, achievement =>
        {
            Assert.True(Enum.IsDefined(AchievementMap.GroupOf(achievement)));
            Assert.InRange(AchievementMap.Weight(achievement), 2, 5);
        });
    }

    [Theory]
    [InlineData(Achievement.SpringCleaning, AchievementGroup.BetweenScans)]
    [InlineData(Achievement.NightShift, AchievementGroup.Scanning)]
    [InlineData(Achievement.Whale, AchievementGroup.Finds)]
    [InlineData(Achievement.Housekeeper, AchievementGroup.CleaningUp)]
    [InlineData(Achievement.Painter, AchievementGroup.AroundTheApp)]
    [InlineData(Achievement.OldFlame, AchievementGroup.AroundTheApp)]
    [InlineData(Achievement.Collector, AchievementGroup.Last)]
    public void AnAchievementIsInTheGroupItIsAbout(Achievement achievement, AchievementGroup group)
    {
        Assert.Equal(group, AchievementMap.GroupOf(achievement));
    }

    [Fact]
    public void CollectorIsAloneInItsGroupAndAsHeavyAsAnyOther()
    {
        Assert.Equal(new[] { Achievement.Collector }, All.Where(achievement => AchievementMap.GroupOf(achievement) == AchievementGroup.Last));
        Assert.Equal(5, AchievementMap.Weight(Achievement.Collector));
    }

    [Fact]
    public void WithEverythingLockedTheMapHasThreeRowsOfOneTwoAndThreeFrames()
    {
        IReadOnlyList<IReadOnlyList<AchievementMap.Frame>> rows = AchievementMap.Rows(All);

        Assert.Equal(new[] { 1, 2, 3 }, rows.Select(row => row.Count));
        Assert.Equal(
            new[] { AchievementGroup.BetweenScans, AchievementGroup.Scanning, AchievementGroup.Finds, AchievementGroup.CleaningUp, AchievementGroup.AroundTheApp, AchievementGroup.Last },
            rows.SelectMany(row => row).Select(frame => frame.Group));
    }

    [Fact]
    public void EveryLockedAchievementIsDrawnOnceInItsOwnGroupsFrame()
    {
        var frames = AchievementMap.Rows(All).SelectMany(row => row).ToList();
        var drawn = frames.SelectMany(frame => frame.Rows.SelectMany(boxes => boxes)).ToList();

        Assert.Equal(All.OrderBy(achievement => achievement), drawn.OrderBy(achievement => achievement));
        Assert.All(frames, frame => Assert.All(frame.Rows.SelectMany(boxes => boxes), achievement => Assert.Equal(frame.Group, AchievementMap.GroupOf(achievement))));
    }

    [Fact]
    public void ARepeatedAchievementIsDrawnOnce()
    {
        var rows = AchievementMap.Rows(new[] { Achievement.Whale, Achievement.Whale });

        AchievementMap.Frame frame = Assert.Single(Assert.Single(rows));
        Assert.Equal(new[] { Achievement.Whale }, Assert.Single(frame.Rows));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    public void TheMoreFramesShareARowTheFewerBoxesSitSideBySide(int framesInRow, int across)
    {
        Assert.Equal(across, AchievementMap.BoxesAcross(framesInRow));
    }

    [Fact]
    public void NoRowOfBoxesIsWiderThanItsFrameAllowsAndNoneIsEmpty()
    {
        Assert.All(AchievementMap.Rows(All), row =>
        {
            int across = AchievementMap.BoxesAcross(row.Count);
            Assert.All(row, frame => Assert.All(frame.Rows, boxes => Assert.InRange(boxes.Count, 1, across)));
        });
    }

    [Fact]
    public void BoxesRunHeaviestFirstThenInDeclaredOrder()
    {
        // The five about two scans: Spring Cleaning is the one 5; then the three 4s in the order they are declared; then the 3.
        AchievementMap.Frame frame = AchievementMap.Rows(All)[0][0];

        Assert.Equal(
            new[] { Achievement.SpringCleaning, Achievement.BreathingRoom, Achievement.NothingHappened, Achievement.Archaeologist, Achievement.PlotTwist },
            frame.Rows.SelectMany(boxes => boxes));
        Assert.Equal(new[] { 3, 2 }, frame.Rows.Select(boxes => boxes.Count));
    }

    [Fact]
    public void AGroupWithNothingLockedHasNoFrameAndTheOthersGetItsRoom()
    {
        // Only one of the three groups of the last row is still locked, so it has the row to itself and three boxes across.
        var rows = AchievementMap.Rows(new[] { Achievement.Tidy, Achievement.SecondThoughts, Achievement.Housekeeper, Achievement.Whale });

        Assert.Equal(new[] { AchievementGroup.Finds, AchievementGroup.CleaningUp }, rows.SelectMany(row => row).Select(frame => frame.Group));
        Assert.Equal(new[] { Achievement.Tidy, Achievement.SecondThoughts, Achievement.Housekeeper }, Assert.Single(rows[1][0].Rows));
    }

    [Fact]
    public void WithNothingLockedThereIsNoMap()
    {
        Assert.Empty(AchievementMap.Rows(Array.Empty<Achievement>()));
    }
}
