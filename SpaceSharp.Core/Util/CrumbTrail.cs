namespace SpaceSharp.Util;

/// <summary>Which steps of a path are shown as breadcrumbs when there are more than there is room for.</summary>
public static class CrumbTrail
{
    /// <summary>The most steps shown by default: the root, and the three nearest the folder on screen.</summary>
    public const int DefaultMost = 4;

    /// <summary>Picks the steps to show: all of them while they fit, otherwise the root, a gap, and the last ones.</summary>
    /// <param name="count">How many steps the path has, the root included.</param>
    /// <param name="most">The most steps to show, not counting the gap; at least 2, so the root and the folder on screen are always there.</param>
    /// <returns>The indexes of the shown steps in order, with null where steps are left out; empty for a path without steps.</returns>
    public static IReadOnlyList<int?> Shown(int count, int most = DefaultMost)
    {
        var shown = new List<int?>();
        if (count <= 0)
        {
            return shown;
        }
        int limit = Math.Max(2, most);
        if (count <= limit)
        {
            for (int index = 0; index < count; index++)
            {
                shown.Add(index);
            }
            return shown;
        }

        shown.Add(0);
        shown.Add(null);
        for (int index = count - (limit - 1); index < count; index++)
        {
            shown.Add(index);
        }
        return shown;
    }
}
