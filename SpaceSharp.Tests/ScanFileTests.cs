using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>Saved scans: writing a tree to a .sharpmap file and reading it back, and deleting a save with its earlier copy.</summary>
public class ScanFileTests
{
    private static FsNode SampleDrive()
    {
        FsNode root = TestTree.Dir(@"C:\");
        FsNode videos = TestTree.Dir("Videos", root);
        TestTree.File(videos, "a.mp4", 300, modified: new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc));
        TestTree.File(videos, "b.mkv", 200, allocated: 256);
        FsNode docs = TestTree.Dir("Docs", root);
        TestTree.File(docs, "notes.txt", 50);
        FsNode link = TestTree.File(docs, "link.txt", 0);
        link.IsHardLinkDuplicate = true;
        link.LinkedSize = 77;
        TestTree.File(root, "readme.md", 10);
        TestTree.Finish(root);
        root.AddFreeSpace(1000);
        return root;
    }

    [Fact]
    public void RoundTripsTheTree()
    {
        FsNode root = SampleDrive();
        string path = Path.Combine(Path.GetTempPath(), $"spacesharp-{Guid.NewGuid():N}.sharpmap");
        try
        {
            ScanFile.Save(root, path, new DateTime(2026, 9, 28, 10, 0, 0, DateTimeKind.Utc), "MFT");

            ScanFileInfo? info = ScanFile.Peek(path);
            Assert.NotNull(info);
            Assert.Equal(@"C:\", info!.RootPath);
            Assert.Equal("MFT", info.Method);
            Assert.Equal(1000, info.FreeBytes);
            Assert.Equal(5, info.FileCount);
            Assert.Equal(560, info.Bytes);
            // The header keeps the largest top-level items, largest first, for the start screen's small map.
            Assert.Equal(["Videos", "Docs", "readme.md"], info.Top.Select(item => item.Name));
            Assert.True(info.Top[0].IsDirectory);
            Assert.Equal(500, info.Top[0].Size);
            Assert.Equal(556, info.Top[0].Allocated);
            Assert.False(info.Top[2].IsDirectory);

            (FsNode? loaded, ScanFileInfo _) = ScanFile.Load(path);
            Assert.Equal(root.Size, loaded.Size);
            Assert.Equal(root.FileCount, loaded.FileCount);
            Assert.Equal(1000, loaded.FreeBytes);
            FsNode? videos = loaded.FindDescendant(@"C:\Videos");
            Assert.NotNull(videos);
            Assert.Equal(500, videos!.Size);
            Assert.Equal(556, videos.Allocated);
            FsNode a = videos.Children.Single(c => c.Name == "a.mp4");
            Assert.Equal(new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc), a.LastWriteUtc);
            FsNode link = loaded.FindDescendant(@"C:\Docs")!.Children.Single(c => c.Name == "link.txt");
            Assert.True(link.IsHardLinkDuplicate);
            Assert.Equal(77, link.LinkedSize);
            Assert.Equal(0, link.Size);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(@"D:\")]
    [InlineData("D:")]
    [InlineData(@"d:\")]
    public void ADrivesAutomaticSaveIsNamedByItsLetter(string root)
    {
        Assert.Equal(Path.Combine(ScanFile.Folder, "D.sharpmap"), ScanFile.AutoPathFor(root));
    }

    [Fact]
    public void AFoldersAutomaticSaveIsNamedByAHashOfItsPathWithoutCaseOrTrailingBackslash()
    {
        string save = ScanFile.AutoPathFor(@"D:\Games\Library");

        Assert.Matches(@"^folder-[0-9A-F]{10}\.sharpmap$", Path.GetFileName(save));
        Assert.Equal(ScanFile.Folder, Path.GetDirectoryName(save));
        Assert.Equal(save, ScanFile.AutoPathFor(@"d:\games\LIBRARY\"));
        Assert.NotEqual(save, ScanFile.AutoPathFor(@"D:\Games\Library2"));
        Assert.StartsWith("folder-", Path.GetFileName(ScanFile.AutoPathFor(@"D:\a")));   // the shortest folder path there is
    }

    [Fact]
    public void DeletingASaveTakesItsEarlierCopyAndNothingElse()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"spacesharp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            string save = Path.Combine(folder, "D.sharpmap");
            string other = Path.Combine(folder, "E.sharpmap");
            ScanFile.Save(SampleDrive(), save, new DateTime(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc), "MFT");
            ScanFile.Save(SampleDrive(), ScanFile.PreviousOf(save), new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc), "MFT");
            ScanFile.Save(SampleDrive(), other, new DateTime(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc), "MFT");

            (long weight, DateTime? earlier) = ScanFile.Weigh(save);
            Assert.Equal(new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc), earlier);

            (int files, long bytes, int left) = ScanFile.Delete(save);

            Assert.Equal(2, files);
            Assert.Equal(weight, bytes);
            Assert.Equal(0, left);
            Assert.False(File.Exists(save));
            Assert.False(File.Exists(ScanFile.PreviousOf(save)));
            Assert.True(File.Exists(other));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void DeletingRefusesAFileThatIsNotAScan()
    {
        string path = Path.Combine(Path.GetTempPath(), $"spacesharp-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, "keep me");
        try
        {
            Assert.Equal((0, 0L, 0), ScanFile.Delete(path));
            Assert.True(File.Exists(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(@"C:\scans\C.sharpmap", true)]
    [InlineData(@"C:\scans\C.PREV.SHARPMAP", true)]
    [InlineData(@"D:\old\laptop.sscan", true)]
    [InlineData(@"D:\old\notes.txt", false)]
    [InlineData(@"D:\old\sharpmap", false)]
    public void BothExtensionsNameASavedScan(string path, bool expected)
    {
        Assert.Equal(expected, ScanFile.IsScanFile(path));
    }

    [Fact]
    public void TheEarlierCopyKeepsTheSavesOwnExtension()
    {
        Assert.EndsWith("C.prev.sharpmap", ScanFile.PreviousOf(Path.Combine("scans", "C.sharpmap")));
        Assert.EndsWith(".prev.sscan", ScanFile.PreviousOf(Path.Combine("old", "laptop.sscan")));
    }

    [Fact]
    public void SavesFromBefore3TakeTheNewExtension()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"spacesharp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "C.sscan"), "last");
            File.WriteAllText(Path.Combine(folder, "C.prev.sscan"), "before");
            File.WriteAllText(Path.Combine(folder, "D.sscan"), "old");
            File.WriteAllText(Path.Combine(folder, "D.sharpmap"), "new");
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "kept");

            int renamed = ScanFile.AdoptLegacyFiles(folder);

            Assert.Equal(2, renamed);
            Assert.Equal("last", File.ReadAllText(Path.Combine(folder, "C.sharpmap")));
            Assert.Equal("before", File.ReadAllText(Path.Combine(folder, "C.prev.sharpmap")));
            Assert.Equal("new", File.ReadAllText(Path.Combine(folder, "D.sharpmap")));
            Assert.True(File.Exists(Path.Combine(folder, "D.sscan")));
            Assert.True(File.Exists(Path.Combine(folder, "notes.txt")));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AdoptingFromAFolderThatIsNotThereRenamesNothing()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"spacesharp-{Guid.NewGuid():N}", "missing");

        Assert.Equal(0, ScanFile.AdoptLegacyFiles(missing));
    }
}
