using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>The drive report's pages: what <see cref="DriveReportLayout"/> puts where, checked on the list of rectangles and text
/// lines it produces, with a stand-in for the fonts.</summary>
public class DriveReportLayoutTests
{
    private const long MB = 1024 * 1024;
    private const uint Graphite = 0x0D1117;

    /// <summary>Stands in for the fonts: every character is half the font size wide, so a width can be worked out by hand.</summary>
    private sealed class HalfWidth : IReportTextMeasure
    {
        public double Width(string text, ReportFont font, double size) => text.Length * size * 0.5;
    }

    private static readonly HalfWidth Measure = new();

    /// <summary>A report with every section filled: a drive, a map, four items, and as many largest files and notes as asked for.</summary>
    /// <param name="files">How many largest files to list.</param>
    /// <param name="notes">How many notes to list.</param>
    /// <param name="drive">False makes it a folder report, without the drive's size.</param>
    /// <param name="changes">False leaves the compared scan out.</param>
    /// <returns>The report.</returns>
    private static DriveReport Report(int files = 3, int notes = 2, bool drive = true, bool changes = true)
    {
        ReportRow[] items =
        {
            new("Users", 950 * MB, 0.59, 3), new("Windows", 300 * MB, 0.19, 1), new("pagefile.sys", 200 * MB, 0.13, 1), new("Windows.old", 150 * MB, 0.09, 1)
        };
        return new DriveReport
        {
            Title = drive ? "Local Disk (C:)" : "Projects",
            IsDrive = drive,
            RootPath = drive ? @"C:\" : @"C:\Users\User\Projects",
            Scanned = new DateTime(2026, 12, 8, 10, 42, 0),
            Method = "file table",
            AppVersion = "3.1.0",
            Bytes = 1600 * MB,
            Files = 6,
            Folders = 6,
            DriveTotal = drive ? 4096 * MB : null,
            DriveFree = drive ? 2496 * MB : null,
            FileSystem = drive ? "NTFS" : string.Empty,
            Headline = drive ? "Local Disk (C:) is 39% full." : "Projects holds 1.56 GB.",
            Lead = "1.56 GB of 4 GB is in use and 2.44 GB is free. More than half of it is in Users.",
            Figures = new[] { new ReportFigure("6", "files"), new ReportFigure("6", "folders"), new ReportFigure("600 MB", "largest file"), new ReportFigure("5", "file extensions") },
            Map = new[]
            {
                new ReportMapItem("Users", 950 * MB, new[] { new ReportMapItem("Videos", 800 * MB, Array.Empty<ReportMapItem>()), new ReportMapItem("Documents", 150 * MB, Array.Empty<ReportMapItem>()) }),
                new ReportMapItem("Windows", 300 * MB, Array.Empty<ReportMapItem>()),
                new ReportMapItem("pagefile.sys", 200 * MB, Array.Empty<ReportMapItem>()),
                new ReportMapItem("Windows.old", 150 * MB, Array.Empty<ReportMapItem>())
            },
            Items = items,
            Types = new[] { new ReportRow("Video", 800 * MB, 0.5, 2), new ReportRow("System", 650 * MB, 0.41, 3), new ReportRow("Documents", 150 * MB, 0.09, 1) },
            Extensions = new[] { new ReportRow(".mkv", 600 * MB, 0.38, 1), new ReportRow(".dll", 450 * MB, 0.28, 2) },
            Ages = new[] { new ReportRow("Past week", 200 * MB, 0.13, 1), new ReportRow("Past year", 800 * MB, 0.5, 2), new ReportRow("1 to 2 years ago", 600 * MB, 0.37, 3) },
            LargestFiles = Enumerable.Range(1, files).Select(index => new ReportFile($"file{index}.bin", @"Users\User\Videos", (files - index + 1) * MB, new DateTime(2026, 11, 1))).ToList(),
            Cleanup = new[]
            {
                new ReportCleanup("Windows.old", "The previous Windows, kept after an upgrade.", 150 * MB, ReportCleanupKind.Clearable),
                new ReportCleanup("Hibernation and paging files", "Windows manages them, so they are not counted.", 200 * MB, ReportCleanupKind.Managed)
            },
            ClearableBytes = 150 * MB,
            Changes = changes ? new ReportChanges(new DateTime(2026, 12, 5), 100 * MB, 0, new[] { new ReportChange(@"Users\User\Videos\film.mkv", "1 file grew", 100 * MB) }) : null,
            Notes = Enumerable.Range(1, notes).Select(index => new ReportNote("Keep", $@"Users\User\Folder{index}", "Not backed up anywhere else yet.", 10 * MB)).ToList()
        };
    }

    /// <summary>Lays a report out on A4 with every section.</summary>
    /// <param name="report">The report.</param>
    /// <param name="cover">Whether the cover page is included.</param>
    /// <returns>The pages.</returns>
    private static ReportDocument Compose(DriveReport report, bool cover = false) =>
        DriveReportLayout.Compose(report, new ReportOptions(cover, ReportPaper.A4, ReportSections.All), Measure);

    /// <summary>Every line of text on a page.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The labels in drawing order.</returns>
    private static List<ReportLabel> Labels(ReportPage page) => page.Shapes.OfType<ReportLabel>().ToList();

    /// <summary>Whether any page of a document has a line with exactly this text.</summary>
    /// <param name="document">The document.</param>
    /// <param name="text">The text to look for.</param>
    /// <returns>True when a label says exactly that.</returns>
    private static bool Says(ReportDocument document, string text) => document.Pages.Any(page => Labels(page).Any(label => label.Text == text));

    [Fact]
    public void TheCoverIsAnExtraFirstPageOnTheBrandsDarkGround()
    {
        ReportDocument plain = Compose(Report());
        ReportDocument covered = Compose(Report(), cover: true);

        Assert.Equal(plain.Pages.Count + 1, covered.Pages.Count);
        var ground = Assert.IsType<ReportBox>(covered.Pages[0].Shapes[0]);
        Assert.Equal(Graphite, ground.Color);
        Assert.Equal((0.0, 0.0, covered.Pages[0].Width, covered.Pages[0].Height), (ground.X, ground.Y, ground.Width, ground.Height));
        Assert.Contains(Labels(covered.Pages[0]), label => label.Text == "DRIVE REPORT");
        Assert.DoesNotContain(Labels(covered.Pages[0]), label => label.Text.StartsWith("Page ", StringComparison.Ordinal));   // the cover has no number
    }

    [Theory]
    [InlineData(ReportPaper.A4, 595.28, 841.89)]
    [InlineData(ReportPaper.Letter, 612.0, 792.0)]
    public void EveryPageHasThePapersSize(ReportPaper paper, double width, double height)
    {
        ReportDocument document = DriveReportLayout.Compose(Report(), new ReportOptions(true, paper, ReportSections.All), Measure);

        Assert.NotEmpty(document.Pages);
        Assert.All(document.Pages, page => Assert.Equal((width, height), (page.Width, page.Height)));
    }

    [Fact]
    public void ContentPagesAreNumberedOutOfTheirCount()
    {
        ReportDocument document = Compose(Report(files: 60));

        Assert.True(document.Pages.Count >= 3);   // sixty files of two lines each do not fit on two pages
        for (int index = 0; index < document.Pages.Count; index++)
        {
            Assert.Contains(Labels(document.Pages[index]), label => label.Text == $"Page {index + 1} of {document.Pages.Count}");
        }
    }

    [Fact]
    public void NothingOnAContentPageIsOutsideTheMargins()
    {
        ReportDocument document = Compose(Report(files: 60, notes: 30));

        foreach (ReportPage page in document.Pages)
        {
            double right = page.Width - DriveReportLayout.Margin + 0.01;
            double bottom = page.Height - DriveReportLayout.Margin + 0.01;
            foreach (ReportLabel label in Labels(page))
            {
                Assert.True(label.X >= DriveReportLayout.Margin - 0.01, $"'{label.Text}' starts left of the margin");
                Assert.True(label.X + Measure.Width(label.Text, label.Font, label.Size) <= right, $"'{label.Text}' runs past the right margin");
                Assert.True(label.Baseline <= bottom, $"'{label.Text}' is below the bottom margin");
            }

            // The first box is the paper itself; every other one is inside the margins.
            foreach (ReportBox box in page.Shapes.OfType<ReportBox>().Skip(1))
            {
                Assert.True(box.X >= DriveReportLayout.Margin - 0.01 && box.X + box.Width <= right, "a box is outside the side margins");
                Assert.True(box.Y >= DriveReportLayout.Margin - 0.01 && box.Y + box.Height <= bottom, "a box is outside the top or bottom margin");
            }
        }
    }

    [Fact]
    public void ASectionThatIsLeftOutHasNoHeading()
    {
        ReportDocument all = Compose(Report());
        ReportDocument none = DriveReportLayout.Compose(Report(), new ReportOptions(false, ReportPaper.A4, ReportSections.None), Measure);

        foreach (string heading in new[] { "Where the space is", "What it is made of", "How old it is", "Largest files", "What could be cleared", "Since the last scan", "Notes" })
        {
            Assert.True(Says(all, heading), heading + " is missing from the full report");
            Assert.False(Says(none, heading), heading + " is in a report without sections");
        }
        Assert.True(Says(none, "Local Disk (C:) is 39% full."));   // the answer is always there
        Assert.Single(none.Pages);
    }

    [Fact]
    public void ASectionWithNothingToSayIsSkipped()
    {
        ReportDocument document = Compose(Report(notes: 0, changes: false));

        Assert.False(Says(document, "Since the last scan"));
        Assert.False(Says(document, "Notes"));
        Assert.True(Says(document, "Largest files"));
    }

    [Fact]
    public void ATableThatRunsOverContinuesUnderItsHeadOnTheNextPage()
    {
        ReportDocument document = Compose(Report(files: 60));

        // "File" is the first column's heading; it is repeated on every page the table reaches.
        int pagesWithHead = document.Pages.Count(page => Labels(page).Any(label => label.Text == "File" && label.Font == ReportFont.SemiBold));
        Assert.True(pagesWithHead >= 2);
        for (int index = 1; index <= 60; index++)
        {
            Assert.True(Says(document, $"file{index}.bin"), $"file{index}.bin is missing");
        }
    }

    [Fact]
    public void ANameTooLongForItsColumnKeepsBothEnds()
    {
        string name = "start-" + new string('x', 400) + "-end.bin";
        var file = new ReportFile(name, "Folder", 5 * MB, null);
        DriveReport report = Report();
        var withLongName = new DriveReport
        {
            Title = report.Title, RootPath = report.RootPath, Scanned = report.Scanned, Method = report.Method, AppVersion = report.AppVersion,
            Bytes = report.Bytes, Files = report.Files, Folders = report.Folders, Headline = report.Headline, Lead = report.Lead,
            LargestFiles = new[] { file }
        };

        ReportDocument document = Compose(withLongName);

        Assert.False(Says(document, name));
        ReportLabel shortened = document.Pages.SelectMany(Labels).Single(label => label.Text.StartsWith("start-", StringComparison.Ordinal));
        Assert.Contains("…", shortened.Text);
        Assert.EndsWith("-end.bin", shortened.Text);
    }

    [Fact]
    public void ALongNoteWrapsAndKeepsEveryWord()
    {
        string[] words = Enumerable.Range(1, 60).Select(index => "word" + index).ToArray();
        DriveReport report = Report();
        var withLongNote = new DriveReport
        {
            Title = report.Title, RootPath = report.RootPath, Scanned = report.Scanned, Method = report.Method, AppVersion = report.AppVersion,
            Bytes = report.Bytes, Files = report.Files, Folders = report.Folders, Headline = report.Headline, Lead = report.Lead,
            Notes = new[] { new ReportNote("Keep", "Folder", string.Join(" ", words), 5 * MB) }
        };

        ReportDocument document = Compose(withLongNote);

        List<string> lines = document.Pages.SelectMany(Labels).Where(label => label.Text.StartsWith("word", StringComparison.Ordinal)).Select(label => label.Text).ToList();
        Assert.True(lines.Count > 1);
        Assert.Equal(words, string.Join(" ", lines).Split(' '));
    }

    [Fact]
    public void TheMapNamesAnOpenedFolderAndWhatIsInside()
    {
        List<ReportLabel> labels = Labels(Compose(Report()).Pages[0]);

        Assert.Contains(labels, label => label.Text == "Users" && label.Font == ReportFont.Bold && label.Size == 9);       // the folder's title strip
        Assert.Contains(labels, label => label.Text == "Videos" && label.Font == ReportFont.SemiBold && label.Size == 9);  // a box inside it
    }

    [Fact]
    public void AFolderReportSaysSoAndHasNoDriveGauge()
    {
        ReportDocument drive = Compose(Report());
        ReportDocument folder = Compose(Report(drive: false));

        Assert.Equal("Drive report: Local Disk (C:)", drive.Title);
        Assert.Equal("Folder report: Projects", folder.Title);
        Assert.True(Says(drive, "used"));        // the word after the used bytes, under the gauge
        Assert.False(Says(folder, "used"));
        Assert.Contains(Labels(folder.Pages[0]), label => label.Text.StartsWith("Folder report", StringComparison.Ordinal));
    }
}
