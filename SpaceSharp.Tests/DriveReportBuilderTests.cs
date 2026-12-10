using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>What a drive report says: the facts and sentences <see cref="DriveReportBuilder"/> takes from a scan.</summary>
public class DriveReportBuilderTests
{
    private const long MB = 1024 * 1024;
    private static readonly DateTime Now = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Scanned = new(2026, 12, 8, 8, 42, 0, DateTimeKind.Utc);

    /// <summary>A small system drive of 1600 MB: Users 950 (Videos 800, Documents 150), Windows 300, pagefile.sys 200, Windows.old 150.</summary>
    /// <returns>The root, summed up.</returns>
    private static FsNode Drive()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode user = TestTree.Dir("User", TestTree.Dir("Users", root));
        FsNode videos = TestTree.Dir("Videos", user);
        TestTree.File(videos, "film.mkv", 600 * MB, modified: Now.AddDays(-10));
        TestTree.File(videos, "clip.mp4", 200 * MB, modified: Now.AddDays(-40));
        TestTree.File(TestTree.Dir("Documents", user), "report.docx", 150 * MB, modified: Now.AddDays(-400));
        TestTree.File(TestTree.Dir("Windows", root), "system.dll", 300 * MB, modified: Now.AddDays(-800));
        TestTree.File(TestTree.Dir("Windows.old", root), "old.dll", 150 * MB, modified: Now.AddDays(-900));
        TestTree.File(root, "pagefile.sys", 200 * MB, modified: Now.AddDays(-1));
        return TestTree.Finish(root);
    }

    /// <summary>What a report on a tree is built from: a 4 GB drive called Local Disk with 2496 MB free, so the 1600 MB in use is 39% of it.</summary>
    /// <param name="root">The scan root.</param>
    /// <param name="label">The drive's volume label.</param>
    /// <returns>The source, with no comparison and no notes.</returns>
    private static ReportSource Source(FsNode root, string? label = "Local Disk") =>
        new(root, SizeMeasure.FileSize, Scanned, Now, "MFT", new ReportDrive(label, 4096 * MB, 2496 * MB, "NTFS"), null, null, Array.Empty<FolderNote>());

    /// <summary>The report on <see cref="Drive"/>, with dates in UTC.</summary>
    /// <returns>The report.</returns>
    private static DriveReport DriveReportOf() => DriveReportBuilder.Build(Source(Drive()), TimeZoneInfo.Utc);

    [Theory]
    [InlineData(@"C:\", true)]
    [InlineData("d:", true)]
    [InlineData(@"C:\Users", false)]
    [InlineData(@"\\server\share", false)]
    [InlineData("", false)]
    public void ADriveRootIsALetterAndAColon(string path, bool expected)
    {
        Assert.Equal(expected, DriveReportBuilder.IsDriveRoot(path));
    }

    [Fact]
    public void ADriveIsCalledByItsLabelAndLetter()
    {
        Assert.Equal("Local Disk (C:)", DriveReportOf().Title);
        Assert.Equal("Drive C:", DriveReportBuilder.Build(Source(Drive(), label: null), TimeZoneInfo.Utc).Title);
    }

    [Fact]
    public void AFolderIsCalledByItsOwnNameAndSaysWhatItHolds()
    {
        FsNode root = TestTree.Dir(@"C:\Users\User\Projects");
        TestTree.File(root, "a.bin", 300 * MB);
        TestTree.File(TestTree.Dir("Old", root), "b.bin", 200 * MB);
        TestTree.Finish(root);

        DriveReport report = DriveReportBuilder.Build(Source(root), TimeZoneInfo.Utc);

        Assert.Equal("Projects", report.Title);
        Assert.False(report.IsDrive);
        Assert.Equal("Folder report", report.Kind);
        Assert.Equal("Projects holds 500 MB.", report.Headline);
        Assert.Null(report.DriveTotal);          // the drive's size says nothing about a folder
        Assert.Null(report.FullShare);
        Assert.Equal("It has 2 files in 1 folder. More than half of it is in a.bin.", report.Lead);   // 300 of 500 MB is 60%
    }

    [Fact]
    public void TheHeadlineSaysHowFullTheDriveIs()
    {
        DriveReport report = DriveReportOf();

        Assert.Equal("Local Disk (C:) is 39% full.", report.Headline);   // 1600 of 4096 MB in use
        Assert.Equal(0.390625, report.FullShare!.Value, 6);
        Assert.Equal("Drive report", report.Kind);
    }

    [Fact]
    public void TheLeadGivesTheTotalsWhereMostOfItIsAndWhatCouldGo()
    {
        // 1600 MB is 1.56 GB, 2496 MB is 2.44 GB; Users holds 950 of 1600 MB, 59%; Windows.old is the one clearable place.
        Assert.Equal(
            "1.56 GB of 4 GB is in use and 2.44 GB is free. More than half of it is in Users. About 150 MB is in places that are usually safe to clear.",
            DriveReportOf().Lead);
    }

    [Fact]
    public void TheFiguresCountFilesFoldersTheLargestFileAndExtensions()
    {
        IReadOnlyList<ReportFigure> figures = DriveReportOf().Figures;

        Assert.Equal(
            new[] { ("6", "files"), ("6", "folders"), ("600 MB", "largest file"), ("5", "file extensions") },
            figures.Select(figure => (figure.Value, figure.Label)).ToArray());
    }

    [Fact]
    public void FreeSpaceIsNotPartOfWhatTheScanHolds()
    {
        FsNode root = Drive();
        root.AddFreeSpace(2496 * MB);

        DriveReport report = DriveReportBuilder.Build(Source(root), TimeZoneInfo.Utc);

        Assert.Equal(1600 * MB, report.Bytes);
        Assert.Equal(4, report.Items.Count);     // the free-space box is not an item
        Assert.DoesNotContain(report.Map, box => box.Bytes == 2496 * MB);
    }

    [Fact]
    public void ItemsAreLargestFirstWithTheirShare()
    {
        IReadOnlyList<ReportRow> items = DriveReportOf().Items;

        Assert.Equal(new[] { "Users", "Windows", "pagefile.sys", "Windows.old" }, items.Select(item => item.Name).ToArray());
        Assert.Equal(950 * MB, items[0].Bytes);
        Assert.Equal(950.0 / 1600, items[0].Share, 6);
        Assert.Equal(3, items[0].Files);
    }

    [Fact]
    public void ItemsBeyondTheEighthAreFoldedIntoOneLine()
    {
        FsNode root = TestTree.Dir(@"C:\");
        for (int size = 10; size >= 1; size--)
        {
            TestTree.File(TestTree.Dir("Folder" + size, root), "data.bin", size * MB);
        }
        TestTree.Finish(root);

        IReadOnlyList<ReportRow> items = DriveReportBuilder.Build(Source(root), TimeZoneInfo.Utc).Items;

        Assert.Equal(DriveReportBuilder.MostItems + 1, items.Count);
        Assert.Equal("Folder3", items[7].Name);
        Assert.Equal("2 smaller items", items[8].Name);
        Assert.Equal(3 * MB, items[8].Bytes);    // the folders of 2 MB and 1 MB
        Assert.Equal(2, items[8].Files);
    }

    [Fact]
    public void TheLargestFilesComeWithTheirFolderBelowTheRoot()
    {
        IReadOnlyList<ReportFile> files = DriveReportOf().LargestFiles;

        // Equal sizes are listed by name, so the order is the same on every run.
        Assert.Equal(new[] { "film.mkv", "system.dll", "clip.mp4", "pagefile.sys", "old.dll", "report.docx" }, files.Select(file => file.Name).ToArray());
        Assert.Equal(@"Users\User\Videos", files[0].Folder);
        Assert.Equal(string.Empty, files[3].Folder);              // pagefile.sys is directly in the root
        Assert.Equal(Now.AddDays(-10), files[0].Modified);
    }

    [Fact]
    public void TheLargestFilesAreCappedAndSkipEmptyFiles()
    {
        FsNode root = TestTree.Dir(@"C:\");
        for (int size = 0; size <= DriveReportBuilder.MostFiles + 4; size++)
        {
            TestTree.File(root, $"file{size}.bin", size * MB);
        }
        TestTree.Finish(root);

        IReadOnlyList<ReportFile> files = DriveReportBuilder.Build(Source(root), TimeZoneInfo.Utc).LargestFiles;

        Assert.Equal(DriveReportBuilder.MostFiles, files.Count);
        Assert.Equal("file19.bin", files[0].Name);
        Assert.Equal("file5.bin", files[^1].Name);   // 19 down to 5 is fifteen files
    }

    [Fact]
    public void TheMapOpensTheFolderInsideAWrapper()
    {
        ReportMapItem users = DriveReportOf().Map[0];

        // Users holds nothing but User, so the boxes are User's folders; Videos is 84% of it, under the 90% that makes a wrapper.
        Assert.Equal("Users", users.Name);
        Assert.Equal(new[] { "Videos", "Documents" }, users.Children.Select(child => child.Name).ToArray());
    }

    [Fact]
    public void TheMapFoldsTheSmallItemsIntoOneBox()
    {
        FsNode root = TestTree.Dir(@"C:\");
        TestTree.File(TestTree.Dir("Big", root), "big.bin", 1000 * MB);
        for (int index = 0; index < 5; index++)
        {
            TestTree.File(root, $"small{index}.bin", 2 * MB);   // each 0.2% of the scan, under the 1.2% a box needs
        }
        TestTree.Finish(root);

        IReadOnlyList<ReportMapItem> map = DriveReportBuilder.Build(Source(root), TimeZoneInfo.Utc).Map;

        Assert.Equal(new[] { "Big", "5 more" }, map.Select(box => box.Name).ToArray());
        Assert.Equal(10 * MB, map[1].Bytes);
        Assert.Empty(map[1].Children);
    }

    [Fact]
    public void OnlyWhatIsSafeToClearIsCounted()
    {
        DriveReport report = DriveReportOf();

        // Windows.old can go; the page file is Windows' own and is only explained. The counted line comes first though it is smaller.
        Assert.Equal(new[] { "Windows.old", "Hibernation and paging files" }, report.Cleanup.Select(line => line.Title).ToArray());
        Assert.Equal(new[] { ReportCleanupKind.Clearable, ReportCleanupKind.Managed }, report.Cleanup.Select(line => line.Kind).ToArray());
        Assert.Equal(150 * MB, report.ClearableBytes);
        Assert.Equal(1 - (2496.0 + 150) / 4096, report.FullShareAfterClearing!.Value, 6);
        Assert.All(report.Cleanup, line => Assert.NotEqual(string.Empty, line.Why));
    }

    [Fact]
    public void WithoutAComparedScanThereAreNoChanges()
    {
        Assert.Null(DriveReportOf().Changes);
    }

    [Fact]
    public void ChangesComeFromTheComparedScan()
    {
        FsNode then = Drive();
        FsNode now = Drive();
        now.FindDescendant(@"C:\Users\User\Videos")!.Children.Single(file => file.Name == "film.mkv").Size = 700 * MB;   // grew by 100 MB
        TestTree.Finish(now);
        ScanComparison comparison = ScanCompare.Apply(now, then);
        ReportSource source = Source(now) with { Comparison = comparison, ComparedUtc = Scanned.AddDays(-3) };

        DriveReport report = DriveReportBuilder.Build(source, TimeZoneInfo.Utc);

        Assert.NotNull(report.Changes);
        Assert.Equal(100 * MB, report.Changes!.Net);
        Assert.Equal(Scanned.AddDays(-3), report.Changes.Compared);
        ReportChange change = Assert.Single(report.Changes.Rows);
        Assert.Equal(@"Users\User\Videos\film.mkv", change.Path);
        Assert.Equal("1 file grew", change.Detail);
        Assert.Equal(100 * MB, change.Change);
        Assert.Equal(new ReportFigure("+100 MB", "since 5 Dec 2026"), report.Figures[^1]);   // takes the place of the extension count
    }

    [Fact]
    public void NotesComeWithTheItemsSizeAndAShortPath()
    {
        var notes = new[]
        {
            new FolderNote(@"C:\Users\User\Videos", NoteTag.Keep, " Raw footage. ", Now),
            new FolderNote(@"C:\Gone", NoteTag.CanGo, "Was here once.", Now),
            new FolderNote(@"C:\Windows.old", NoteTag.AskFirst, string.Empty, Now)
        };

        IReadOnlyList<ReportNote> lines = DriveReportBuilder.Build(Source(Drive()) with { Notes = notes }, TimeZoneInfo.Utc).Notes;

        Assert.Equal(new ReportNote("Keep", @"Users\User\Videos", "Raw footage.", 800 * MB), lines[0]);
        Assert.Equal(new ReportNote("Can go", @"C:\Gone", "Was here once.", null), lines[1]);   // not in this scan: the full path, no size
        Assert.Equal(new ReportNote("Ask first", "Windows.old", string.Empty, 150 * MB), lines[2]);
    }

    [Fact]
    public void NotesBeyondTheCapAreCountedNotListed()
    {
        var notes = Enumerable.Range(0, DriveReportBuilder.MostNotes + 3)
            .Select(index => new FolderNote($@"C:\Folder{index}", NoteTag.Keep, "note", Now))
            .ToList();

        DriveReport report = DriveReportBuilder.Build(Source(Drive()) with { Notes = notes }, TimeZoneInfo.Utc);

        Assert.Equal(DriveReportBuilder.MostNotes, report.Notes.Count);
        Assert.Equal(3, report.NotesLeftOut);
    }

    [Fact]
    public void DatesAreInTheReadersTimeZone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("two ahead", TimeSpan.FromHours(2), "two ahead", "two ahead");

        DriveReport report = DriveReportBuilder.Build(Source(Drive()), zone);

        Assert.Equal(new DateTime(2026, 12, 8, 10, 42, 0), report.Scanned);
        Assert.Equal("file table", report.Method);   // "MFT" is the app's word, not a reader's
    }

    [Fact]
    public void TypesExtensionsAndAgesAddUpToTheScan()
    {
        DriveReport report = DriveReportOf();

        Assert.Equal(1600 * MB, report.Types.Sum(row => row.Bytes));
        Assert.Equal(1600 * MB, report.Ages.Sum(row => row.Bytes));
        Assert.Equal(7, report.Ages.Count);
        Assert.Equal("Past 24 hours", report.Ages[0].Name);
        Assert.Equal(0, report.Ages[0].Files);                        // the page file was written a day ago to the minute, which is the past week
        Assert.Equal(".mkv", report.Extensions[0].Name);
        Assert.Equal(600 * MB, report.Extensions[0].Bytes);
    }
}
