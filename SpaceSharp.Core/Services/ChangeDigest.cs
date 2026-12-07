using SpaceSharp.Models;

namespace SpaceSharp.Services;

/// <summary>One thing that explains part of a change between two scans: a folder, a file, or an item that is gone.</summary>
/// <param name="Node">The folder or file in the current scan; null for an item that is gone.</param>
/// <param name="Gone">The gone item; null for a node of the current scan.</param>
/// <param name="Folder">The folder it is in, or was in.</param>
/// <param name="Change">The change in bytes: positive for what grew, negative for what shrank or went away. For a folder it is
/// everything inside that moved that way, so a folder where one file grew and another went away is on both lists.</param>
/// <param name="NewFiles">Files in it that are new since the older scan; 1 for a new file.</param>
/// <param name="GrewFiles">Files in it that were there before and grew.</param>
/// <param name="ShrankFiles">Files in it that were there before and shrank.</param>
/// <param name="GoneFiles">Files that were in it and are gone; the files a gone item held.</param>
public sealed record ChangeDriver(FsNode? Node, GoneEntry? Gone, FsNode Folder, long Change, int NewFiles, int GrewFiles, int ShrankFiles, int GoneFiles)
{
    /// <summary>The item's name.</summary>
    public string Name => Gone?.Name ?? Node?.Name ?? string.Empty;
}

/// <summary>The answer the Changes view opens with: the few things that explain where the space went and what left.</summary>
/// <param name="Grew">What grew, largest first.</param>
/// <param name="Shrank">What shrank or went away, largest first.</param>
/// <param name="Totals">Everything that grew and shrank across the scan.</param>
/// <param name="GrewRest">The growth the listed items do not account for; 0 or more.</param>
/// <param name="ShrankRest">The shrinkage the listed items do not account for; 0 or more.</param>
/// <param name="UnchangedFiles">Files that are the same size in both scans.</param>
public sealed record ChangeSummary(
    IReadOnlyList<ChangeDriver> Grew, IReadOnlyList<ChangeDriver> Shrank, ChangeTotals Totals, long GrewRest, long ShrankRest, int UnchangedFiles);

/// <summary>Finds what is responsible for a change. A drive's top-level folders rarely say much ("Users grew"), so each change is
/// followed down the tree for as long as one item, or a few, explain it, and it stops at the folder where the change turns into
/// many small ones. Growth and shrinkage are followed apart, so a deleted file does not hide the growth next to it.</summary>
public static class ChangeDigest
{
    /// <summary>One item explains a folder's change when it accounts for at least this share of it.</summary>
    private const double Dominant = 0.8;
    /// <summary>A folder's change is split between its items when this many of them, or fewer, account for the dominant share.</summary>
    private const int FewItems = 4;
    /// <summary>An item under this share of its folder's change is not followed on its own.</summary>
    private const double Notable = 0.05;

    /// <summary>One candidate inside a folder: a child node or a gone item, with its change.</summary>
    private readonly record struct Candidate(FsNode? Node, GoneEntry? Gone, long Change);

    /// <summary>Builds the summary of a compared scan.</summary>
    /// <param name="root">The scan root, with baselines set by a comparison.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="comparison">The gone items; null leaves them out.</param>
    /// <param name="most">How many items to list on each side.</param>
    /// <returns>The items that grew and shrank most, what they leave unexplained, and the totals; empty lists without a baseline.</returns>
    public static ChangeSummary Summarize(FsNode root, SizeMeasure measure, ScanComparison? comparison, int most = 4)
    {
        ChangeTotals totals = DriveInsights.Changes(root, measure, comparison);
        if (!root.HasBaseline)
        {
            return new ChangeSummary(Array.Empty<ChangeDriver>(), Array.Empty<ChangeDriver>(), totals, 0, 0, 0);
        }

        var moved = new Dictionary<FsNode, (long Grew, long Shrank)>(ReferenceEqualityComparer.Instance);
        Weigh(root, measure, comparison, moved);
        List<ChangeDriver> grew = Side(root, measure, comparison, moved, 1, most);
        List<ChangeDriver> shrank = Side(root, measure, comparison, moved, -1, most);
        int unchanged = root.DescendantFiles().Count(file => file.IsReal && file.BaselineSize is not null && file.ChangeFor(measure) == 0);

        return new ChangeSummary(
            grew, shrank, totals,
            Math.Max(0, totals.Grew - grew.Sum(driver => driver.Change)),
            Math.Max(0, totals.Shrank + shrank.Sum(driver => driver.Change)),
            unchanged);
    }

    /// <summary>The items responsible for one side of the change.</summary>
    /// <param name="root">The scan root.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="comparison">The gone items; null leaves them out.</param>
    /// <param name="moved">What grew and shrank inside each folder, from <see cref="Weigh"/>.</param>
    /// <param name="sign">1 for what grew, -1 for what shrank or went away.</param>
    /// <param name="most">How many items to return.</param>
    /// <returns>The items, largest change first.</returns>
    private static List<ChangeDriver> Side(
        FsNode root, SizeMeasure measure, ScanComparison? comparison, Dictionary<FsNode, (long Grew, long Shrank)> moved, int sign, int most)
    {
        var found = new List<Candidate>();
        Explain(root, root, measure, comparison, moved, sign, found);

        return found
            .OrderByDescending(candidate => Math.Abs(candidate.Change))
            .Take(most)
            .Select(candidate => Describe(candidate, root, measure, comparison))
            .ToList();
    }

    /// <summary>Follows a folder's change down: into the one item that explains it, or into the few that do; a folder whose change
    /// is spread over many items is itself the answer.</summary>
    /// <param name="folder">The folder to explain.</param>
    /// <param name="root">The scan root, which is never an answer itself.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="comparison">The gone items; null leaves them out.</param>
    /// <param name="moved">What grew and shrank inside each folder, from <see cref="Weigh"/>.</param>
    /// <param name="sign">1 for what grew, -1 for what shrank or went away.</param>
    /// <param name="found">Receives the answers.</param>
    private static void Explain(
        FsNode folder, FsNode root, SizeMeasure measure, ScanComparison? comparison, Dictionary<FsNode, (long Grew, long Shrank)> moved, int sign,
        List<Candidate> found)
    {
        List<Candidate> candidates = Candidates(folder, measure, comparison, moved, sign);
        long total = candidates.Sum(candidate => Math.Abs(candidate.Change));
        bool isRoot = ReferenceEquals(folder, root);
        if (candidates.Count == 0 || total == 0)
        {
            if (!isRoot)
            {
                found.Add(new Candidate(folder, null, Moved(folder, measure, moved, sign)));
            }
            return;
        }

        // How many of the largest items it takes to account for the dominant share.
        long covered = 0;
        int needed = 0;
        while (needed < candidates.Count && covered < total * Dominant)
        {
            covered += Math.Abs(candidates[needed].Change);
            needed++;
        }
        if (!isRoot && needed > FewItems)
        {
            found.Add(new Candidate(folder, null, Moved(folder, measure, moved, sign)));
            return;
        }

        // The root is always split, into everything of note; a folder into the few that explain it.
        IEnumerable<Candidate> followed = isRoot
            ? candidates.Where(candidate => Math.Abs(candidate.Change) >= total * Notable)
            : candidates.Take(needed);
        foreach (Candidate candidate in followed)
        {
            if (candidate.Node is { IsDirectory: true } inner)
            {
                Explain(inner, root, measure, comparison, moved, sign, found);
            }
            else
            {
                found.Add(candidate);
            }
        }
    }

    /// <summary>What grew and what shrank inside every folder, each counted apart: the growth is the new files and the files that
    /// grew, the shrinkage the files that shrank and the items that are gone.</summary>
    /// <param name="folder">The folder to weigh, with everything under it.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="comparison">The gone items; null leaves them out.</param>
    /// <param name="moved">Receives one entry per folder.</param>
    /// <returns>The folder's own two sums, both 0 or more.</returns>
    private static (long Grew, long Shrank) Weigh(FsNode folder, SizeMeasure measure, ScanComparison? comparison, Dictionary<FsNode, (long Grew, long Shrank)> moved)
    {
        long grew = 0;
        long shrank = 0;
        foreach (FsNode child in folder.Children)
        {
            if (!child.IsReal)
            {
                continue;
            }
            if (child.IsDirectory)
            {
                (long innerGrew, long innerShrank) = Weigh(child, measure, comparison, moved);
                grew += innerGrew;
                shrank += innerShrank;
                continue;
            }
            long change = child.ChangeFor(measure);
            if (change > 0)
            {
                grew += change;
            }
            else
            {
                shrank -= change;
            }
        }
        if (comparison is not null)
        {
            shrank += comparison.GoneIn(folder).Where(gone => !gone.Unseen).Sum(gone => gone.SizeFor(measure));
        }
        moved[folder] = (grew, shrank);

        return (grew, shrank);
    }

    /// <summary>How much an item moved in one direction: a file's own change, or everything inside a folder that moved that way.</summary>
    /// <param name="node">A file or folder.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="moved">What grew and shrank inside each folder, from <see cref="Weigh"/>.</param>
    /// <param name="sign">1 for what grew, -1 for what shrank or went away.</param>
    /// <returns>The change with its sign: 0 or more for growth, 0 or less for shrinkage.</returns>
    private static long Moved(FsNode node, SizeMeasure measure, Dictionary<FsNode, (long Grew, long Shrank)> moved, int sign)
    {
        if (node.IsDirectory)
        {
            (long grew, long shrank) = moved.GetValueOrDefault(node);
            return sign > 0 ? grew : -shrank;
        }
        long change = node.ChangeFor(measure);

        return change * sign > 0 ? change : 0;
    }

    /// <summary>The items in a folder that moved in one direction, largest first; gone items count as shrinkage.</summary>
    /// <param name="folder">The folder to look in.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="comparison">The gone items; null leaves them out.</param>
    /// <param name="moved">What grew and shrank inside each folder, from <see cref="Weigh"/>.</param>
    /// <param name="sign">1 for what grew, -1 for what shrank or went away.</param>
    /// <returns>The children and gone items with a change in that direction.</returns>
    private static List<Candidate> Candidates(
        FsNode folder, SizeMeasure measure, ScanComparison? comparison, Dictionary<FsNode, (long Grew, long Shrank)> moved, int sign)
    {
        var candidates = new List<Candidate>();
        foreach (FsNode child in folder.Children)
        {
            if (!child.IsReal)
            {
                continue;
            }
            long change = Moved(child, measure, moved, sign);
            if (change != 0)
            {
                candidates.Add(new Candidate(child, null, change));
            }
        }
        if (sign < 0 && comparison is not null)
        {
            foreach (GoneEntry gone in comparison.GoneIn(folder))
            {
                if (!gone.Unseen && gone.SizeFor(measure) > 0)
                {
                    candidates.Add(new Candidate(null, gone, -gone.SizeFor(measure)));
                }
            }
        }
        candidates.Sort((first, second) => Math.Abs(second.Change).CompareTo(Math.Abs(first.Change)));

        return candidates;
    }

    /// <summary>Counts what happened inside an answer, for the line that says why it changed.</summary>
    /// <param name="candidate">The answer.</param>
    /// <param name="root">The scan root.</param>
    /// <param name="measure">File size or size on disk.</param>
    /// <param name="comparison">The gone items; null leaves them out.</param>
    /// <returns>The answer with its counts.</returns>
    private static ChangeDriver Describe(Candidate candidate, FsNode root, SizeMeasure measure, ScanComparison? comparison)
    {
        if (candidate.Gone is { } gone)
        {
            return new ChangeDriver(null, gone, FolderOf(gone, root, comparison), candidate.Change, 0, 0, 0, Math.Max(1, gone.Files));
        }

        FsNode node = candidate.Node!;
        FsNode folder = node.Parent ?? root;
        if (!node.IsDirectory)
        {
            bool isNew = node.BaselineSize is null;
            return new ChangeDriver(node, null, folder, candidate.Change, isNew ? 1 : 0, !isNew && candidate.Change > 0 ? 1 : 0, candidate.Change < 0 ? 1 : 0, 0);
        }

        int newFiles = 0;
        int grewFiles = 0;
        int shrankFiles = 0;
        int goneFiles = 0;
        var open = new Stack<FsNode>();
        open.Push(node);
        while (open.Count > 0)
        {
            FsNode current = open.Pop();
            if (comparison is not null)
            {
                goneFiles += comparison.GoneIn(current).Where(entry => !entry.Unseen).Sum(entry => Math.Max(1, entry.Files));
            }
            foreach (FsNode child in current.Children)
            {
                if (!child.IsReal)
                {
                    continue;
                }
                if (child.IsDirectory)
                {
                    open.Push(child);
                    continue;
                }
                long change = child.ChangeFor(measure);
                if (child.BaselineSize is null)
                {
                    newFiles++;
                }
                else if (change > 0)
                {
                    grewFiles++;
                }
                else if (change < 0)
                {
                    shrankFiles++;
                }
            }
        }

        return new ChangeDriver(node, null, folder, candidate.Change, newFiles, grewFiles, shrankFiles, goneFiles);
    }

    /// <summary>The folder a gone item was in: the one whose gone list holds it.</summary>
    /// <param name="gone">The gone item.</param>
    /// <param name="root">The scan root, where the search starts.</param>
    /// <param name="comparison">The gone items.</param>
    /// <returns>The folder; the root when the item is in no list.</returns>
    private static FsNode FolderOf(GoneEntry gone, FsNode root, ScanComparison? comparison)
    {
        if (comparison is null)
        {
            return root;
        }
        var open = new Stack<FsNode>();
        open.Push(root);
        while (open.Count > 0)
        {
            FsNode current = open.Pop();
            if (comparison.GoneIn(current).Any(entry => ReferenceEquals(entry, gone)))
            {
                return current;
            }
            foreach (FsNode child in current.Children)
            {
                if (child.IsReal && child.IsDirectory)
                {
                    open.Push(child);
                }
            }
        }

        return root;
    }
}
