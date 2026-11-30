using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>Finding files with identical contents, against real temporary files.</summary>
public class DuplicateFinderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "SpaceSharpDup_" + Guid.NewGuid().ToString("N"));
    private readonly FsNode _root;

    public DuplicateFinderTests()
    {
        Directory.CreateDirectory(_dir);
        _root = new FsNode(_dir, NodeKind.Directory, null);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
            if (!OperatingSystem.IsWindows())
            {
                // Node paths join with a backslash, so on Linux the files land beside the folder under a name that contains one.
                foreach (string stray in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dir) + "\\*"))
                {
                    File.Delete(stray);
                }
            }
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Adds a node under the root and writes the file where the node says it is.</summary>
    /// <param name="name">The file name.</param>
    /// <param name="content">The bytes to write.</param>
    /// <returns>The node.</returns>
    private FsNode Add(string name, byte[] content)
    {
        FsNode node = TestTree.File(_root, name, content.Length);
        File.WriteAllBytes(node.FullPath, content);
        return node;
    }

    /// <summary>Deterministic bytes of a length, seeded so two calls with the same seed match.</summary>
    /// <param name="length">How many bytes.</param>
    /// <param name="seed">The seed.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Bytes(int length, int seed)
    {
        byte[] data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    [Fact]
    public void IdenticalFilesFormASetAndDifferentOnesOfTheSameSizeDoNot()
    {
        byte[] same = Bytes(200_000, 1);
        FsNode a = Add("a.bin", same);
        FsNode b = Add("b.bin", same);
        Add("c.bin", Bytes(200_000, 2));
        TestTree.Finish(_root);

        DuplicateResult result = DuplicateFinder.Find(_root, 0, null, CancellationToken.None);

        DuplicateGroup group = Assert.Single(result.Groups);
        Assert.Equal(new[] { a, b }, group.Files);
        Assert.Equal(200_000, group.Size);
        Assert.Equal(200_000, group.Wasted);
        Assert.Equal(3, result.Candidates);
        Assert.Equal(64, group.Hash.Length);
    }

    [Fact]
    public void FilesThatOnlyDifferAfterTheFirstBytesAreToldApart()
    {
        byte[] first = Bytes(100_000, 3);
        byte[] second = (byte[])first.Clone();
        second[99_000] ^= 0xFF;
        Add("x.bin", first);
        Add("y.bin", second);
        TestTree.Finish(_root);

        DuplicateResult result = DuplicateFinder.Find(_root, 0, null, CancellationToken.None);

        Assert.Equal(2, result.Candidates);   // same size, so both were looked at
        Assert.Empty(result.Groups);
    }

    [Fact]
    public void FilesThatOnlyDifferBetweenTheSamplesAreToldApart()
    {
        // The samples are the first, middle and last 16 KB; byte 50,000 of 200,000 is in none of them, so only the whole read sees it.
        byte[] first = Bytes(200_000, 7);
        byte[] second = (byte[])first.Clone();
        second[50_000] ^= 0xFF;
        Add("s1.bin", first);
        Add("s2.bin", second);
        TestTree.Finish(_root);

        DuplicateResult result = DuplicateFinder.Find(_root, 0, null, CancellationToken.None);

        Assert.Equal(2, result.Candidates);
        Assert.Empty(result.Groups);
        // The samples matched, so each file was read twice: three 16 KB samples, then all of it.
        Assert.Equal(2L * ((3 * 16 * 1024) + first.Length), result.BytesRead);
    }

    [Fact]
    public void BigFilesAreReadSideBySideAndOnlyTrueCopiesFormASet()
    {
        // Over the 4 MB chunk, so the set is read side by side; the odd one differs in the second chunk, outside every sample.
        byte[] same = Bytes(9_000_000, 8);
        byte[] odd = (byte[])same.Clone();
        odd[6_000_000] ^= 0xFF;
        FsNode a = Add("big-a.bin", same);
        FsNode b = Add("big-b.bin", same);
        Add("big-c.bin", odd);
        TestTree.Finish(_root);

        DuplicateResult result = DuplicateFinder.Find(_root, 0, null, CancellationToken.None);

        DuplicateGroup group = Assert.Single(result.Groups);
        Assert.Equal(new[] { a, b }, group.Files);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(same)).ToLowerInvariant(), group.Hash);
        Assert.True(result.BytesRead < 3L * same.Length);   // the odd file was dropped before its end
    }

    [Fact]
    public void AFileThatChangedSizeSinceTheScanIsLeftOut()
    {
        byte[] same = Bytes(120_000, 9);
        Add("k1.bin", same);
        FsNode changed = Add("k2.bin", same);
        File.WriteAllBytes(changed.FullPath, Bytes(130_000, 9));   // longer now than the scan recorded, with the same first 120,000 bytes
        TestTree.Finish(_root);

        DuplicateResult result = DuplicateFinder.Find(_root, 0, null, CancellationToken.None);

        Assert.Equal(2, result.Candidates);   // the scan says they are the same size
        Assert.Empty(result.Groups);
    }

    [Theory]
    [InlineData(999, 0)]       // one byte under the minimum: not looked at
    [InlineData(1_000, 1)]     // the minimum itself is large enough
    public void FilesUnderTheMinimumSizeAreSkipped(int length, int groups)
    {
        byte[] same = Bytes(length, 4);
        Add("t1.bin", same);
        Add("t2.bin", same);
        TestTree.Finish(_root);

        DuplicateResult result = DuplicateFinder.Find(_root, minimumSize: 1_000, null, CancellationToken.None);

        Assert.Equal(groups, result.Groups.Count);
        Assert.Equal(groups * 2, result.Candidates);
    }

    [Fact]
    public void ASecondNameForTheSameFileIsNotACopy()
    {
        // A hard link is one file under two names: deleting one frees nothing, so it is never offered as a duplicate.
        byte[] same = Bytes(5_000, 5);
        Add("first-name.bin", same);
        FsNode link = Add("second-name.bin", same);
        link.IsHardLinkDuplicate = true;
        TestTree.Finish(_root);

        DuplicateResult result = DuplicateFinder.Find(_root, 0, null, CancellationToken.None);

        Assert.Empty(result.Groups);
        Assert.Equal(0, result.Candidates);
    }

    [Fact]
    public void ProgressReportsEveryStageInOrder()
    {
        byte[] same = Bytes(70_000, 6);
        Add("p.bin", same);
        Add("q.bin", same);
        TestTree.Finish(_root);
        var stages = new List<int>();
        var progress = new SyncProgress(report => stages.Add(report.Stage));

        DuplicateFinder.Find(_root, 0, progress, CancellationToken.None);

        Assert.Equal(new[] { 1, 2, 3 }, stages.Distinct());        // sizes, samples, whole files
        Assert.Equal(stages.OrderBy(stage => stage), stages);       // and never back to an earlier stage
    }

    [Fact]
    public void ACancelledSearchThrows()
    {
        byte[] same = Bytes(70_000, 6);
        Add("p.bin", same);
        Add("q.bin", same);
        TestTree.Finish(_root);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.Throws<OperationCanceledException>(() => DuplicateFinder.Find(_root, 0, null, cancelled.Token));
    }

    /// <summary>Reports on the calling thread, so a test sees every report before Find returns.</summary>
    private sealed class SyncProgress : IProgress<DuplicateProgress>
    {
        private readonly Action<DuplicateProgress> _handler;

        /// <summary>Wraps a handler.</summary>
        /// <param name="handler">Called with each report.</param>
        public SyncProgress(Action<DuplicateProgress> handler)
        {
            _handler = handler;
        }

        public void Report(DuplicateProgress value) => _handler(value);
    }
}
