using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

public class NoteBookTests
{
    private static readonly DateTime When = new(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc);

    private static FolderNote Note(string path, NoteTag tag = NoteTag.Keep, string text = "") => new(path, tag, text, When);

    [Fact]
    public void ANoteIsFoundWhateverTheCaseOrTheTrailingSeparator()
    {
        var book = new NoteBook();
        book.Set(Note(@"C:\Users\you\Models\", NoteTag.Keep, "Took two days to download."));

        Assert.Equal("Took two days to download.", book.For(@"c:\users\YOU\models")?.Text);
        Assert.Null(book.For(@"C:\Users\you"));
    }

    [Fact]
    public void ASecondNoteOnTheSameItemReplacesTheFirst()
    {
        var book = new NoteBook();
        book.Set(Note(@"C:\Games", NoteTag.Keep, "first"));
        book.Set(Note(@"c:\games\", NoteTag.CanGo, "second"));

        Assert.Single(book.All);
        Assert.Equal(NoteTag.CanGo, book.All[0].Tag);
        Assert.Equal("second", book.All[0].Text);
    }

    [Fact]
    public void RemovingANoteSaysWhetherThereWasOne()
    {
        var book = new NoteBook();
        book.Set(Note(@"C:\Games"));

        Assert.True(book.Remove(@"C:\GAMES\"));
        Assert.False(book.Remove(@"C:\Games"));
        Assert.Empty(book.All);
    }

    [Fact]
    public void AFolderWithALongerNameIsNotInsideTheShorterOne()
    {
        Assert.True(NoteBook.IsInside(@"C:\Users\you", @"C:\Users"));
        Assert.True(NoteBook.IsInside(@"C:\Users", @"C:\"));
        Assert.False(NoteBook.IsInside(@"C:\Users2\you", @"C:\Users"));
        Assert.False(NoteBook.IsInside(@"C:\Users", @"C:\Users"));
        Assert.False(NoteBook.IsInside(@"D:\Users\you", @"C:\Users"));
    }

    [Fact]
    public void AScanGetsTheNotesOnItsOwnDriveNewestFirst()
    {
        var book = new NoteBook();
        book.Set(new FolderNote(@"C:\Old", NoteTag.Keep, "", When.AddDays(-5)));
        book.Set(new FolderNote(@"C:\New", NoteTag.Keep, "", When));
        book.Set(new FolderNote(@"D:\Other", NoteTag.Keep, "", When));

        Assert.Equal(new[] { @"C:\New", @"C:\Old" }, book.Under(@"C:\").Select(note => note.Path));
        Assert.Equal(new[] { @"C:\Old" }, book.Under(@"C:\Old").Select(note => note.Path));
    }

    [Fact]
    public void AKeepNoteGuardsItsItemWhatIsInsideItAndWhatHoldsIt()
    {
        var book = new NoteBook();
        book.Set(Note(@"C:\Users\you\Models", NoteTag.Keep, "keep me"));
        book.Set(Note(@"C:\Users\you\Temp", NoteTag.CanGo));

        Assert.Equal("keep me", book.Guarding(@"C:\Users\you\Models")?.Text);
        Assert.Equal("keep me", book.Guarding(@"C:\Users\you\Models\big.bin")?.Text);
        Assert.Equal("keep me", book.Guarding(@"C:\Users")?.Text);
        Assert.Null(book.Guarding(@"C:\Users\you\Temp"));
        Assert.Null(book.Guarding(@"C:\Windows"));
    }

    [Fact]
    public void OnlyKeepNotesGuard()
    {
        var book = new NoteBook();
        book.Set(Note(@"C:\A", NoteTag.CanGo));
        book.Set(Note(@"C:\B", NoteTag.AskFirst));

        Assert.Null(book.Guarding(@"C:\A"));
        Assert.Null(book.Guarding(@"C:\B"));
    }

    [Fact]
    public void ANoteOfSeveralLinesIsOneLineInTheFileAndReadsBackTheSame()
    {
        var note = new FolderNote(@"C:\Users\you\Tabs	and\more", NoteTag.AskFirst, "First line.\nSecond line with a tab\tand a back\\slash.", When);
        string line = NoteBook.Line(note);

        Assert.DoesNotContain('\n', line);
        Assert.Equal(new[] { note }, NoteBook.Parse(new[] { line }).All);
    }

    [Fact]
    public void ALineThatCannotBeReadIsSkipped()
    {
        string good = NoteBook.Line(Note(@"C:\Games", NoteTag.CanGo, "ok"));
        NoteBook book = NoteBook.Parse(new[] { "", "nonsense", "1\tKeep", "x\tKeep\tC:\\\\A\ttext", "5\tSometimes\tC:\\\\A\ttext", "5\tKeep\t\ttext", good });

        Assert.Single(book.All);
        Assert.Equal(@"C:\Games", book.All[0].Path);
    }

    [Fact]
    public void NotesAreWrittenToAFileAndReadBack()
    {
        string folder = Path.Combine(Path.GetTempPath(), "spacesharp-notes-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder, "notes.txt");
        try
        {
            Assert.Empty(NoteBook.Load(path).All);
            var book = new NoteBook();
            book.Set(Note(@"C:\Games", NoteTag.CanGo, "Finished it."));
            book.Set(Note(@"C:\Photos", NoteTag.Keep, "Only copy."));

            Assert.True(book.Save(path));
            Assert.Equal(book.All, NoteBook.Load(path).All);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void ANoteFindsItsItemInAScanAndNothingWhenTheItemIsGone()
    {
        (FsNode root, ScanFileInfo _, ScanFileInfo _, ScanComparison _) = MockSystem.Build(@"C:\");

        Assert.Equal("Recordings", NoteBook.Find(root, @"c:\users\user\videos\recordings\")?.Name);
        Assert.Same(root, NoteBook.Find(root, @"C:\"));
        Assert.Null(NoteBook.Find(root, @"C:\Users\User\No Such Folder"));
        Assert.Null(NoteBook.Find(root, @"D:\Media"));
    }

    [Fact]
    public void TheSampleNotesAreAllOnThingsTheSampleDrivesHave()
    {
        NoteBook book = MockSystem.Notes();
        int found = 0;
        foreach (string drive in new[] { @"C:\", @"D:\", @"E:\", @"F:\", @"G:\" })
        {
            (FsNode root, ScanFileInfo _, ScanFileInfo _, ScanComparison _) = MockSystem.Build(drive);
            List<FolderNote> here = book.Under(root.FullPath);
            Assert.True(here.Count >= 2);
            Assert.True(here.All(note => NoteBook.Find(root, note.Path) is { IsDirectory: true }));
            found += here.Count;
        }

        Assert.Equal(book.All.Count, found);
        Assert.Equal(3, book.All.Select(note => note.Tag).Distinct().Count());
    }

    [Fact]
    public void TheStampChangesWhenTheFileIsWrittenAndIsEmptyWithoutAFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "spacesharp-notes-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            Assert.Equal(DateTime.MinValue, NoteBook.StampOf(path));

            var book = new NoteBook();
            book.Set(new FolderNote(@"C:\Data", NoteTag.Keep, "First", DateTime.UtcNow));
            Assert.True(book.Save(path));
            DateTime first = NoteBook.StampOf(path);
            Assert.NotEqual(DateTime.MinValue, first);
            Assert.Equal(first, NoteBook.StampOf(path));

            File.SetLastWriteTimeUtc(path, first.AddSeconds(5));
            Assert.NotEqual(first, NoteBook.StampOf(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
