using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

public class ChangeDigestTests
{
    private static readonly string[] Places = { @"C:\", @"D:\", @"E:\", @"F:\", @"G:\", MockSystem.ProjectsFolder };

    private static (FsNode Root, ScanComparison Comparison, ChangeSummary Summary) Summarized(string place, int most = 4)
    {
        (FsNode root, ScanFileInfo _, ScanFileInfo _, ScanComparison comparison) = MockSystem.Build(place);
        return (root, comparison, ChangeDigest.Summarize(root, SizeMeasure.FileSize, comparison, most));
    }

    private static bool IsInside(FsNode node, FsNode folder)
    {
        for (FsNode? parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (ReferenceEquals(parent, folder))
            {
                return true;
            }
        }
        return false;
    }

    [Fact]
    public void TheListsAndWhatTheyLeaveOutAddUpToTheTotals()
    {
        foreach (string place in Places)
        {
            ChangeSummary summary = Summarized(place).Summary;
            Assert.Equal(summary.Totals.Grew, summary.Grew.Sum(driver => driver.Change) + summary.GrewRest);
            Assert.Equal(summary.Totals.Shrank, -summary.Shrank.Sum(driver => driver.Change) + summary.ShrankRest);
            Assert.True(summary.GrewRest >= 0 && summary.ShrankRest >= 0);
        }
    }

    [Fact]
    public void EachListIsLargestFirstAndNoLongerThanAsked()
    {
        foreach (string place in Places)
        {
            ChangeSummary summary = Summarized(place, most: 3).Summary;
            Assert.True(summary.Grew.Count <= 3 && summary.Shrank.Count <= 3);
            Assert.Equal(summary.Grew.OrderByDescending(driver => driver.Change).ToList(), summary.Grew.ToList());
            Assert.Equal(summary.Shrank.OrderBy(driver => driver.Change).ToList(), summary.Shrank.ToList());
            Assert.True(summary.Grew.All(driver => driver.Change > 0));
            Assert.True(summary.Shrank.All(driver => driver.Change < 0));
        }
    }

    [Fact]
    public void TheDriveItselfAndItsFreeSpaceAreNeverAnAnswer()
    {
        foreach (string place in Places)
        {
            (FsNode root, ScanComparison _, ChangeSummary summary) = Summarized(place);
            foreach (ChangeDriver driver in summary.Grew.Concat(summary.Shrank))
            {
                Assert.False(ReferenceEquals(driver.Node, root));
                Assert.True(driver.Node is null || driver.Node.IsReal);
                Assert.True(driver.Node is null != driver.Gone is null);
            }
        }
    }

    [Fact]
    public void NoAnswerIsInsideAnotherOnTheSameList()
    {
        foreach (string place in Places)
        {
            ChangeSummary summary = Summarized(place, most: 12).Summary;
            foreach (IReadOnlyList<ChangeDriver> list in new[] { summary.Grew, summary.Shrank })
            {
                var nodes = list.Where(driver => driver.Node is not null).Select(driver => driver.Node!).ToList();
                Assert.True(nodes.All(node => nodes.All(other => !IsInside(node, other))));
            }
        }
    }

    [Fact]
    public void ADeletedFileDoesNotHideTheGrowthNextToIt()
    {
        // The sample system drive is smaller than yesterday on balance, and still has things that grew.
        (FsNode root, ScanComparison _, ChangeSummary summary) = Summarized(@"C:\");
        Assert.True((root.BaselineSize ?? 0) > root.Size - (root.FreeSpaceNode?.Size ?? 0));
        Assert.True(summary.Grew.Count > 0);
        Assert.True(summary.Totals.Grew > 0);
    }

    [Fact]
    public void AGoneItemIsNamedWithTheFolderItWasIn()
    {
        ChangeSummary summary = Summarized(@"C:\").Summary;
        ChangeDriver gone = summary.Shrank.First(driver => driver.Gone is not null && driver.Name == "old_installer.iso");
        Assert.Equal("Downloads", gone.Folder.Name);
        Assert.Null(gone.Node);
        Assert.Equal(1, gone.GoneFiles);
    }

    [Fact]
    public void AnAnswerGoesBelowTheTopLevelWhenOneThingExplainsIt()
    {
        (FsNode root, ScanComparison _, ChangeSummary summary) = Summarized(@"C:\");
        Assert.Contains(summary.Grew.Concat(summary.Shrank), driver => !ReferenceEquals(driver.Folder, root));
    }

    [Fact]
    public void AFileSaysWhetherItIsNewOrGrew()
    {
        foreach (string place in Places)
        {
            foreach (ChangeDriver driver in Summarized(place, most: 12).Summary.Grew.Where(driver => driver.Node is { IsDirectory: false }))
            {
                Assert.Equal(1, driver.NewFiles + driver.GrewFiles);
                Assert.Equal(driver.Node!.BaselineSize is null, driver.NewFiles == 1);
            }
        }
    }

    [Fact]
    public void TheFilesThatDidNotChangeAreCounted()
    {
        (FsNode root, ScanComparison _, ChangeSummary summary) = Summarized(@"G:\");
        Assert.Equal(root.DescendantFiles().Count(file => file.IsReal && file.BaselineSize == file.Size), summary.UnchangedFiles);
    }
}
