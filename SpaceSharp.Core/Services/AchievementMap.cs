namespace SpaceSharp.Services;

/// <summary>What an achievement is about; the locked ones are drawn as a small map with a frame for each group.</summary>
public enum AchievementGroup
{
    /// <summary>Earned by comparing a scan with an earlier one.</summary>
    BetweenScans,
    /// <summary>Earned by how, when or what was scanned.</summary>
    Scanning,
    /// <summary>Earned by something a scan turned up.</summary>
    Finds,
    /// <summary>Earned by deleting, or by deciding not to.</summary>
    CleaningUp,
    /// <summary>Earned in the app itself: its views, languages and palettes.</summary>
    AroundTheApp,
    /// <summary>Collector alone, which the others lead to.</summary>
    Last
}

/// <summary>Lays the locked achievements out as a map: frames by group, boxes by how much each one asks for.</summary>
public static class AchievementMap
{
    /// <summary>A group's frame in the map.</summary>
    /// <param name="Group">The group the frame is for.</param>
    /// <param name="Rows">The frame's boxes, row by row from the top; every row has at least one box.</param>
    public sealed record Frame(AchievementGroup Group, IReadOnlyList<IReadOnlyList<Achievement>> Rows);

    /// <summary>Which groups share a row of the map, from the top. The widest group has a row to itself.</summary>
    private static readonly AchievementGroup[][] Arrangement =
    {
        new[] { AchievementGroup.BetweenScans },
        new[] { AchievementGroup.Scanning, AchievementGroup.Finds },
        new[] { AchievementGroup.CleaningUp, AchievementGroup.AroundTheApp, AchievementGroup.Last }
    };

    /// <summary>The group an achievement belongs to.</summary>
    /// <param name="achievement">Any achievement.</param>
    /// <returns>Its group; every achievement has exactly one.</returns>
    public static AchievementGroup GroupOf(Achievement achievement) => achievement switch
    {
        Achievement.MirrorMirror or Achievement.BreathingRoom or Achievement.SpringCleaning or Achievement.NothingHappened
            or Achievement.PlotTwist or Achievement.Archaeologist => AchievementGroup.BetweenScans,
        Achievement.Speedrun or Achievement.LongWayRound or Achievement.NightShift or Achievement.TerabyteClub
            or Achievement.Regular or Achievement.FullHouse => AchievementGroup.Scanning,
        Achievement.Encyclopedia or Achievement.DeepDive or Achievement.Hoarder or Achievement.Whale
            or Achievement.HallOfMirrors or Achievement.Dust or Achievement.Twins => AchievementGroup.Finds,
        Achievement.Tidy or Achievement.SecondThoughts or Achievement.Housekeeper => AchievementGroup.CleaningUp,
        Achievement.Tourist or Achievement.Polyglot or Achievement.Painter => AchievementGroup.AroundTheApp,
        Achievement.Collector => AchievementGroup.Last,
        _ => throw new ArgumentOutOfRangeException(nameof(achievement), achievement, "An achievement without a group.")
    };

    /// <summary>How much an achievement asks for, which is how large its box is drawn.</summary>
    /// <param name="achievement">Any achievement.</param>
    /// <returns>From 2 for one a single ordinary scan or click can earn to 5 for one that takes luck, patience or a great deal of
    /// disk; never so far apart that the smallest box cannot hold its name.</returns>
    public static int Weight(Achievement achievement) => achievement switch
    {
        Achievement.Collector or Achievement.Whale or Achievement.SpringCleaning or Achievement.LongWayRound => 5,
        Achievement.BreathingRoom or Achievement.NothingHappened or Achievement.Archaeologist or Achievement.FullHouse
            or Achievement.Encyclopedia or Achievement.HallOfMirrors or Achievement.Tidy or Achievement.NightShift => 4,
        Achievement.PlotTwist or Achievement.Regular or Achievement.TerabyteClub or Achievement.DeepDive or Achievement.Hoarder
            or Achievement.Dust or Achievement.Twins or Achievement.Speedrun or Achievement.SecondThoughts => 3,
        _ => 2
    };

    /// <summary>The most boxes a frame puts side by side, so a name always has room: three in a frame that has the map's width to
    /// itself, two in one of two frames, one in one of three.</summary>
    /// <param name="framesInRow">How many frames share the map's row.</param>
    /// <returns>3, 2 or 1.</returns>
    public static int BoxesAcross(int framesInRow) => framesInRow switch
    {
        <= 1 => 3,
        2 => 2,
        _ => 1
    };

    /// <summary>Arranges the locked achievements as rows of frames.</summary>
    /// <param name="locked">The achievements not yet unlocked, in any order; a repeated one is drawn once.</param>
    /// <returns>The map's rows from the top, each a list of frames from the start side. A group with nothing locked has no frame,
    /// and a row whose groups are all unlocked is left out, so an empty list means there is nothing left to find. Inside a frame the
    /// boxes run heaviest first, then in the order the achievements are declared.</returns>
    public static IReadOnlyList<IReadOnlyList<Frame>> Rows(IEnumerable<Achievement> locked)
    {
        ILookup<AchievementGroup, Achievement> byGroup = locked.Distinct().ToLookup(GroupOf);
        var rows = new List<IReadOnlyList<Frame>>();
        foreach (AchievementGroup[] arranged in Arrangement)
        {
            var present = arranged.Where(byGroup.Contains).ToList();
            if (present.Count == 0)
            {
                continue;
            }
            int across = BoxesAcross(present.Count);
            var frames = new List<Frame>();
            foreach (AchievementGroup group in present)
            {
                var boxes = byGroup[group].OrderByDescending(Weight).ThenBy(achievement => achievement).ToList();
                var boxRows = new List<IReadOnlyList<Achievement>>();
                for (int start = 0; start < boxes.Count; start += across)
                {
                    boxRows.Add(boxes.Skip(start).Take(across).ToList());
                }
                frames.Add(new Frame(group, boxRows));
            }
            rows.Add(frames);
        }
        return rows;
    }
}
