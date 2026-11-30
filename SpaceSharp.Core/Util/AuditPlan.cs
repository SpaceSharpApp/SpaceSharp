namespace SpaceSharp.Util;

/// <summary>What the layout audit covers in one run.</summary>
public static class AuditPlan
{
    /// <summary>The longest wait between posing a screen and measuring it in a normal run. The audit measures layout, which is done
    /// as soon as the dispatcher has drained; only pictures need the zoom and fade animations to finish.</summary>
    public const int QuickSettleMilliseconds = 40;

    /// <summary>The reading directions to pose every screen in.</summary>
    /// <param name="languageIsRightToLeft">True when the language the audit runs in is written right to left.</param>
    /// <param name="thorough">True for both directions, whatever the language.</param>
    /// <returns>
    /// Each entry is true for mirrored, false for left to right. A normal run has the one direction the language is shown in, since
    /// nobody sees German mirrored or Arabic unmirrored; a thorough run has both, left to right first.
    /// </returns>
    public static IReadOnlyList<bool> Directions(bool languageIsRightToLeft, bool thorough) =>
        thorough ? [false, true] : [languageIsRightToLeft];

    /// <summary>How long to wait before measuring.</summary>
    /// <param name="asked">The wait the scene asks for, in milliseconds, sized for a screenshot.</param>
    /// <param name="thorough">True keeps the full wait.</param>
    /// <returns>The wait to use: the asked one in a thorough run, otherwise at most <see cref="QuickSettleMilliseconds"/>.</returns>
    public static int SettleMilliseconds(int asked, bool thorough) => thorough ? asked : Math.Min(asked, QuickSettleMilliseconds);
}
