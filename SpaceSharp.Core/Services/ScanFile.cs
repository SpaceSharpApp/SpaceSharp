using System.IO;
using System.IO.Compression;
using System.Text;
using SpaceSharp.Models;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>A saved scan's header, readable without loading the tree.</summary>
/// <param name="RootPath">The full path that was scanned, as the root node's name.</param>
/// <param name="ScannedUtc">When the scan finished, UTC.</param>
/// <param name="Method">"MFT" for a file-table scan or "folder walk", as the status bar shows it.</param>
/// <param name="FreeBytes">Free space on the drive at scan time; 0 for a folder scan.</param>
/// <param name="FileCount">Files in the tree, hard-link duplicates included.</param>
/// <param name="Bytes">Logical bytes in the tree, excluding the free-space node.</param>
/// <param name="Path">The saved scan file this header was read from.</param>
/// <param name="Top">The largest items directly under the root, largest first, for the start screen's small map; empty for a save from before they were stored.</param>
public sealed record ScanFileInfo(string RootPath, DateTime ScannedUtc, string Method, long FreeBytes, int FileCount, long Bytes, string Path, IReadOnlyList<ScanTopItem>? Top = null)
{
    /// <summary>The largest items directly under the root, largest first; empty when the save did not store them.</summary>
    public IReadOnlyList<ScanTopItem> Top { get; init; } = Top ?? [];
}

/// <summary>One of the largest items directly under a saved scan's root, as the header stores it.</summary>
/// <param name="Name">The file or folder name.</param>
/// <param name="IsDirectory">True for a folder.</param>
/// <param name="Size">Its logical size in bytes.</param>
/// <param name="Allocated">Its size on disk in bytes.</param>
public sealed record ScanTopItem(string Name, bool IsDirectory, long Size, long Allocated);

/// <summary>The automatic saves of one scan root: the current save, the previous one, and the older ones kept for the timeline.</summary>
/// <param name="RootPath">The scanned drive root or folder.</param>
/// <param name="ScannedUtc">When each save was scanned, newest first: the current one, the previous one, and the older ones kept for the timeline.</param>
/// <param name="Bytes">What the saves take on disk together.</param>
public sealed record SavedScanGroup(string RootPath, List<DateTime> ScannedUtc, long Bytes);

/// <summary>Saves and loads a scanned tree as a .sharpmap file; the .sscan files of versions before 3.0 hold the same format and still open.</summary>
/// <remarks>Format: gzip stream of a header followed by the tree in preorder, one record per item.</remarks>
public static class ScanFile
{
    /// <summary>The file extension of a saved scan, with its dot.</summary>
    public const string Extension = ".sharpmap";
    /// <summary>The extension saved scans had before 3.0. Never written; read wherever <see cref="Extension"/> is.</summary>
    public const string LegacyExtension = ".sscan";

    /// <summary>Whether a path is named as a saved scan, by today's extension or the old one.</summary>
    /// <param name="path">Any path; the file need not exist.</param>
    /// <returns>True when it ends in <see cref="Extension"/> or <see cref="LegacyExtension"/>, whatever the case.</returns>
    public static bool IsScanFile(string path) =>
        path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(LegacyExtension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gives the old extension's files in a folder today's extension, so the automatic saves of an earlier version are still
    /// found: "C.sscan" becomes "C.sharpmap" and "C.prev.sscan" becomes "C.prev.sharpmap".</summary>
    /// <param name="folder">The folder of automatic saves; only its own files are renamed, never a subfolder's.</param>
    /// <returns>How many files were renamed. A file whose new name is taken, or that is in use, is left as it is.</returns>
    public static int AdoptLegacyFiles(string folder)
    {
        int renamed = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(folder, "*" + LegacyExtension).ToList())
            {
                string adopted = Path.ChangeExtension(file, Extension);
                if (File.Exists(adopted))
                {
                    continue;
                }
                try
                {
                    File.Move(file, adopted);
                    renamed++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // In use or not ours to rename: it stays, and is picked up on a later start.
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An unreadable folder has nothing to adopt.
        }
        return renamed;
    }

    private static bool _legacyAdopted;
    private const uint Magic = 0x4E435353; // "SSCN"
    private const byte Version = 2;
    private const byte OldestReadable = 1;
    /// <summary>How many top-level items the header keeps for the start screen's small map.</summary>
    private const int TopCount = 16;

    private const byte KindFile = 0, KindDirectory = 1, KindHardLink = 2;

    /// <summary>%LocalAppData%\SpaceSharp\scans, created on demand.</summary>
    public static string Folder
    {
        get
        {
            string scansFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceSharp", "scans");
            Directory.CreateDirectory(scansFolder);
            if (!_legacyAdopted)
            {
                // Once per run: the saves of a version before 3.0 take the new extension.
                _legacyAdopted = true;
                AdoptLegacyFiles(scansFolder);
            }
            return scansFolder;
        }
    }

    /// <summary>The automatic save path for a scan root: drive letter for a drive, a hash for a folder.</summary>
    /// <param name="rootPath">The scanned drive root ("D:\") or folder; case and a trailing backslash do not change the result.</param>
    /// <returns>A path inside <see cref="Folder"/>, "D.sharpmap" for a drive or "folder-&lt;10 hex digits&gt;.sharpmap" for a folder.</returns>
    public static string AutoPathFor(string rootPath)
    {
        string trimmed = rootPath.TrimEnd('\\');
        bool isDrive = trimmed.Length <= 2 && trimmed.Length > 0 && char.IsLetter(trimmed[0]);

        string name;
        if (isDrive)
        {
            name = trimmed[..1].ToUpperInvariant();
        }
        else
        {
            // Case-insensitive so two spellings of one folder share a save file; SHA-1 is only a name here.
            byte[] pathBytes = Encoding.UTF8.GetBytes(trimmed.ToUpperInvariant());
            name = "folder-" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(pathBytes))[..10];
        }

        return Path.Combine(Folder, name + Extension);
    }

    /// <summary>The path of the previous automatic save, used as the comparison baseline.</summary>
    /// <param name="rootPath">The scanned drive root or folder, as for <see cref="AutoPathFor"/>.</param>
    /// <returns>The automatic save path with ".prev" before the extension; the file may not exist yet.</returns>
    public static string PreviousPathFor(string rootPath) => Path.ChangeExtension(AutoPathFor(rootPath), ".prev" + Extension);

    /// <summary>The automatic saves, newest first, excluding ".prev" copies.</summary>
    /// <param name="max">How many to return at most; pass int.MaxValue for all.</param>
    /// <returns>The readable saves ordered by scan time descending; empty when the folder is missing or unreadable.</returns>
    public static List<ScanFileInfo> RecentAutoSaves(int max = 5)
    {
        var saves = new List<ScanFileInfo>();
        try
        {
            foreach (string file in Directory.EnumerateFiles(Folder, "*" + Extension))
            {
                if (file.EndsWith(".prev" + Extension, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (Peek(file) is { } info)
                {
                    saves.Add(info);
                }
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // An unreadable scans folder shows as no recent scans.
        }

        return saves.OrderByDescending(info => info.ScannedUtc).Take(max).ToList();
    }

    /// <summary>Deletes automatic saves older than the given days (0 keeps all) and returns the count removed.</summary>
    /// <param name="olderThanDays">The age limit in days, judged by the scan time in the header or the file's write time when the header is unreadable; 0 or less prunes nothing.</param>
    /// <returns>How many files were deleted; locked files are left and not counted.</returns>
    public static int Prune(int olderThanDays)
    {
        if (olderThanDays <= 0)
        {
            return 0;
        }
        DateTime cutoff = DateTime.UtcNow.AddDays(-olderThanDays);
        int removed = 0;
        try
        {
            // ToList so deleting does not disturb the enumeration.
            foreach (string file in Directory.EnumerateFiles(Folder, "*" + Extension).ToList())
            {
                DateTime scannedUtc = Peek(file)?.ScannedUtc ?? File.GetLastWriteTimeUtc(file);
                if (scannedUtc >= cutoff)
                {
                    continue;
                }

                try
                {
                    File.Delete(file);
                    removed++;
                }
                catch (Exception ex) when (ex.IsFileSystemFailure())
                {
                    // A file in use or locked is left for the next prune.
                }
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // An unreadable scans folder has nothing to prune.
        }
        DropOrphanHistories();
        ScanArchive.Prune(Folder, cutoff);

        return removed;
    }

    /// <summary>The automatic saves grouped by scan root, newest root first, for the delete confirmation.</summary>
    /// <returns>One group per root with the save's and its ".prev" copy's scan times, newest first, and their size on disk together; empty when there are none.</returns>
    public static List<SavedScanGroup> AutoSaveGroups()
    {
        var groups = new List<SavedScanGroup>();
        foreach (ScanFileInfo save in RecentAutoSaves(int.MaxValue))
        {
            var scannedUtc = new List<DateTime> { save.ScannedUtc };
            long bytes = FileLength(save.Path);

            string previousPath = PreviousPathFor(save.RootPath);
            if (File.Exists(previousPath))
            {
                bytes += FileLength(previousPath);
                if (Peek(previousPath) is { } previous)
                {
                    scannedUtc.Add(previous.ScannedUtc);
                }
            }
            // The older scans kept for the timeline belong to the same group.
            List<KeptScan> older = ScanArchive.For(save.Path);
            scannedUtc.AddRange(older.Select(scan => scan.ScannedUtc));
            bytes += ScanArchive.BytesFor(save.Path);
            groups.Add(new SavedScanGroup(save.RootPath, scannedUtc, bytes));
        }
        return groups;
    }

    /// <summary>The size of a file, or 0 when it cannot be read.</summary>
    /// <param name="path">The file to measure.</param>
    /// <returns>Its length in bytes; 0 for a missing or unreadable file.</returns>
    private static long FileLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            return 0;
        }
    }

    /// <summary>Deletes the histories whose save is gone, so a drive that is no longer kept leaves no trace of how full it was.</summary>
    private static void DropOrphanHistories()
    {
        try
        {
            foreach (string history in Directory.EnumerateFiles(Folder, "*" + ScanHistory.Extension).ToList())
            {
                if (!File.Exists(Path.ChangeExtension(history, Extension)))
                {
                    File.Delete(history);
                }
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // Left for the next prune.
        }
    }

    /// <summary>Deletes every automatic save, with the ".prev" copies, the older scans and the histories.</summary>
    /// <returns>How many files were deleted and how many bytes they took; locked files are left and not counted.</returns>
    public static (int Files, long Bytes) DeleteAll()
    {
        int removed = 0;
        long bytes = 0;
        try
        {
            // ToList so deleting does not disturb the enumeration.
            // The histories go with the saves: they say how full each drive was, scan by scan.
            foreach (string file in Directory.EnumerateFiles(Folder, "*" + Extension).Concat(Directory.EnumerateFiles(Folder, "*" + ScanHistory.Extension)).ToList())
            {
                long length = FileLength(file);
                try
                {
                    File.Delete(file);
                    removed++;
                    bytes += length;
                }
                catch (Exception ex) when (ex.IsFileSystemFailure())
                {
                    // A file in use or locked is skipped; the count tells the caller how many went.
                }
            }
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            // An unreadable scans folder has nothing to delete.
        }
        (int olderFiles, long olderBytes) = ScanArchive.DeleteAll(Folder);

        return (removed + olderFiles, bytes + olderBytes);
    }

    /// <summary>The ".prev" copy that belongs to a save: the scan before it, kept as the comparison baseline.</summary>
    /// <param name="savePath">The save's own path.</param>
    /// <returns>The copy's path next to the save; the file may not exist.</returns>
    public static string PreviousOf(string savePath) =>
        Path.ChangeExtension(savePath, ".prev" + (savePath.EndsWith(LegacyExtension, StringComparison.OrdinalIgnoreCase) ? LegacyExtension : Extension));

    /// <summary>Deletes one save, the ".prev" copy that belongs to it, the older scans kept of it, and the history of the same drive.</summary>
    /// <param name="savePath">The save's path; anything that is not a scan file is refused.</param>
    /// <returns>How many files were deleted, how many bytes they took, and how many were in use and left.</returns>
    public static (int Files, long Bytes, int Left) Delete(string savePath)
    {
        int removed = 0;
        long bytes = 0;
        int left = 0;
        if (!IsScanFile(savePath))
        {
            return (removed, bytes, left);
        }

        // The history of the same drive goes with its save.
        foreach (string file in new[] { savePath, PreviousOf(savePath), Path.ChangeExtension(savePath, ScanHistory.Extension) })
        {
            if (!File.Exists(file))
            {
                continue;
            }

            long length = FileLength(file);
            try
            {
                File.Delete(file);
                removed++;
                bytes += length;
            }
            catch (Exception ex) when (ex.IsFileSystemFailure())
            {
                left++;
            }
        }
        (int olderFiles, long olderBytes) = ScanArchive.DeleteFor(savePath);

        return (removed + olderFiles, bytes + olderBytes, left);
    }

    /// <summary>What deleting a save would take off the disk.</summary>
    /// <param name="savePath">The save's path.</param>
    /// <returns>The size of the save and its ".prev" copy together, and when that copy was scanned; null when there is no readable copy.</returns>
    public static (long Bytes, DateTime? PreviousScannedUtc) Weigh(string savePath)
    {
        string previous = PreviousOf(savePath);
        bool hasPrevious = File.Exists(previous);
        long bytes = FileLength(savePath) + (hasPrevious ? FileLength(previous) : 0) + ScanArchive.BytesFor(savePath);
        return (bytes, hasPrevious ? Peek(previous)?.ScannedUtc : null);
    }

    // ------------------------------------------------------------------ write

    /// <summary>Writes the tree to a file through a temporary file, so a crash mid-write leaves the old file intact.</summary>
    /// <param name="root">The finished tree; free-space and group nodes are not written.</param>
    /// <param name="path">The destination .sharpmap path, replaced if it exists.</param>
    /// <param name="scannedUtc">When the scan finished, stored in the header; pass UTC.</param>
    /// <param name="method">"MFT" or "folder walk", stored in the header for the start screen.</param>
    public static void Save(FsNode root, string path, DateTime scannedUtc, string method)
    {
        string temp = path + ".tmp";
        using (FileStream file = File.Create(temp))
        {
            Write(root, file, scannedUtc, method);
        }

        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Writes the tree to a stream in the scan-file format.</summary>
    /// <param name="root">The finished tree; its full path, free bytes, file count and size fill the header.</param>
    /// <param name="stream">Receives the gzip data; left open afterwards.</param>
    /// <param name="scannedUtc">When the scan finished; its ticks are stored.</param>
    /// <param name="method">The scan method label for the header.</param>
    public static void Write(FsNode root, Stream stream, DateTime scannedUtc, string method)
    {
        using (var gzip = new GZipStream(stream, CompressionLevel.Fastest, leaveOpen: true))
        using (var writer = new BinaryWriter(gzip, Encoding.UTF8, leaveOpen: true))
        {
            // Header, as ScanFileInfo reads it back.
            writer.Write(Magic);
            writer.Write(Version);
            writer.Write(root.FullPath);
            writer.Write(scannedUtc.Ticks);
            writer.Write(method);
            writer.Write(root.FreeBytes);
            writer.Write(root.FileCount);
            writer.Write(root.Size - (root.FreeSpaceVisible ? root.FreeBytes : 0));

            // Version 2: the largest top-level items, so the start screen can draw the root without loading the tree.
            var top = root.Children.Where(child => child.IsReal && child.Size > 0).OrderByDescending(child => child.Size).Take(TopCount).ToList();
            writer.Write((byte)top.Count);
            foreach (FsNode item in top)
            {
                writer.Write(item.Name);
                writer.Write(item.IsDirectory);
                writer.Write(item.Size);
                writer.Write(item.Allocated);
            }

            // The save runs in the background while the window may still re-sort the tree (free space toggled, measure changed), so
            // each list is copied before it is walked. Order does not matter: Load sorts again.
            foreach (FsNode child in root.Children.ToArray())
            {
                WriteNode(writer, child);
            }

            writer.Write(byte.MaxValue); // end marker
        }
    }

    /// <summary>Writes one node and, for a folder, its children followed by an end marker.</summary>
    /// <param name="writer">The gzip-backed writer positioned after the previous record.</param>
    /// <param name="node">A real file or folder; free-space and group nodes are skipped.</param>
    private static void WriteNode(BinaryWriter writer, FsNode node)
    {
        // Free space and group boxes are display-only and are rebuilt on load.
        if (node.IsFreeSpace || node.IsGroup)
        {
            return;
        }

        if (node.IsDirectory)
        {
            writer.Write(KindDirectory);
            writer.Write(node.Name);
            writer.Write(node.LastWriteUtc.Ticks);
            writer.Write(node.AccessDenied);
            foreach (FsNode child in node.Children.ToArray())
            {
                WriteNode(writer, child);
            }

            writer.Write(byte.MaxValue);
        }
        else
        {
            // A hard-link duplicate stores the linked size so the load can rebuild both fields.
            writer.Write(node.IsHardLinkDuplicate ? KindHardLink : KindFile);
            writer.Write(node.Name);
            writer.Write(node.IsHardLinkDuplicate ? node.LinkedSize : node.Size);
            writer.Write(node.Allocated);
            writer.Write(node.LastWriteUtc.Ticks);
        }
    }

    // ------------------------------------------------------------------ read

    /// <summary>Reads only the header of a saved scan.</summary>
    /// <param name="path">A file expected to be a saved scan.</param>
    /// <returns>The header, or null when the file cannot be opened, is not a scan file or has another format version.</returns>
    public static ScanFileInfo? Peek(string path)
    {
        try
        {
            using FileStream file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new BinaryReader(gzip, Encoding.UTF8);
            if (reader.ReadUInt32() != Magic)
            {
                return null;
            }
            byte version = reader.ReadByte();
            if (version is < OldestReadable or > Version)
            {
                return null;
            }
            return ReadHeader(reader, version, path);
        }
        catch (Exception ex) when (ex.IsFileSystemFailure() || ex is InvalidDataException)
        {
            // A file that is not a readable scan is simply not listed.
            return null;
        }
    }

    /// <summary>Loads a saved scan from disk.</summary>
    /// <param name="path">The saved scan; I/O errors propagate.</param>
    /// <param name="addFreeSpace">True appends a free-space node sized from the header when the saved scan was of a drive; false leaves the tree as scanned, which comparison needs.</param>
    /// <param name="onFiles">Told how many files have been read so far, every few thousand and at the end, on the reading thread; null for no reports.</param>
    /// <param name="cancel">Stops the read; an <see cref="OperationCanceledException"/> is thrown at the next report.</param>
    /// <returns>The rebuilt tree with every folder finished, and the header; throws InvalidDataException for a file that is not a scan or is from a newer version.</returns>
    public static (FsNode Root, ScanFileInfo Info) Load(string path, bool addFreeSpace = true, Action<int>? onFiles = null, CancellationToken cancel = default)
    {
        using FileStream file = File.OpenRead(path);
        return Read(file, path, addFreeSpace, onFiles, cancel);
    }

    /// <summary>How many files are read between two progress reports.</summary>
    private const int ReportEvery = 4096;

    /// <summary>What a read carries along: the count so far, who to tell, and whether to stop.</summary>
    private sealed class ReadState
    {
        public int Files;
        public Action<int>? OnFiles;
        public CancellationToken Cancel;
    }

    /// <summary>Reads a tree in the scan-file format from any stream.</summary>
    /// <param name="stream">Gzip data as written by <see cref="Write"/>; left open afterwards.</param>
    /// <param name="path">Recorded in the returned header as the file's location; not opened.</param>
    /// <param name="addFreeSpace">True appends a free-space node when the header's free bytes are positive.</param>
    /// <param name="onFiles">Told how many files have been read so far, every few thousand and at the end; null for no reports.</param>
    /// <param name="cancel">Stops the read; an <see cref="OperationCanceledException"/> is thrown at the next report.</param>
    /// <returns>The rebuilt tree and its header; throws InvalidDataException when the magic number or format version does not match.</returns>
    public static (FsNode Root, ScanFileInfo Info) Read(Stream stream, string path, bool addFreeSpace = true, Action<int>? onFiles = null, CancellationToken cancel = default)
    {
        using var gzip = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
        using var reader = new BinaryReader(gzip, Encoding.UTF8, leaveOpen: true);
        if (reader.ReadUInt32() != Magic)
        {
            throw new InvalidDataException(Strings.Get("ScanFile_NotAScan"));
        }

        byte version = reader.ReadByte();
        if (version is < OldestReadable or > Version)
        {
            throw new InvalidDataException(Strings.Get("ScanFile_Newer"));
        }

        ScanFileInfo info = ReadHeader(reader, version, path);
        var root = new FsNode(info.RootPath, NodeKind.Directory, null);
        var state = new ReadState { OnFiles = onFiles, Cancel = cancel };
        ReadChildren(reader, root, state);
        onFiles?.Invoke(state.Files);
        root.FinishDirectory();
        if (addFreeSpace && info.FreeBytes > 0)
        {
            root.AddFreeSpace(info.FreeBytes);
        }

        return (root, info);
    }

    /// <summary>Reads the header fields after the magic number and version, leaving the reader at the first node record.</summary>
    /// <param name="reader">The gzip-backed reader positioned after the version byte.</param>
    /// <param name="version">The format version read; 1 has no top-level items.</param>
    /// <param name="path">Recorded in the header as the file's location.</param>
    /// <returns>The header.</returns>
    private static ScanFileInfo ReadHeader(BinaryReader reader, byte version, string path)
    {
        string rootPath = reader.ReadString();
        var scannedUtc = new DateTime(reader.ReadInt64(), DateTimeKind.Utc);
        string method = reader.ReadString();
        long freeBytes = reader.ReadInt64();
        int fileCount = reader.ReadInt32();
        long bytes = reader.ReadInt64();
        var top = new List<ScanTopItem>();
        if (version >= 2)
        {
            int count = reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                string name = reader.ReadString();
                bool isDirectory = reader.ReadBoolean();
                long size = reader.ReadInt64();
                long allocated = reader.ReadInt64();
                top.Add(new ScanTopItem(name, isDirectory, size, allocated));
            }
        }
        return new ScanFileInfo(rootPath, scannedUtc, method, freeBytes, fileCount, bytes, path, top);
    }

    /// <summary>Reads records into a folder until its end marker, recursing into subfolders and finishing each.</summary>
    /// <param name="reader">The gzip-backed reader positioned at the folder's first child record.</param>
    /// <param name="folder">The folder node the records belong to; its children are added in file order.</param>
    /// <param name="state">The read's count and its listener.</param>
    private static void ReadChildren(BinaryReader reader, FsNode folder, ReadState state)
    {
        while (true)
        {
            byte kind = reader.ReadByte();
            if (kind == byte.MaxValue)
            {
                return;
            }

            string name = reader.ReadString();
            if (kind == KindDirectory)
            {
                var directory = new FsNode(name, NodeKind.Directory, folder)
                {
                    LastWriteUtc = new DateTime(reader.ReadInt64(), DateTimeKind.Utc),
                    AccessDenied = reader.ReadBoolean()
                };
                folder.Children.Add(directory);
                ReadChildren(reader, directory, state);
                directory.FinishDirectory();
            }
            else
            {
                long size = reader.ReadInt64();
                long allocated = reader.ReadInt64();
                long lastWriteTicks = reader.ReadInt64();
                bool isHardLinkDuplicate = kind == KindHardLink;

                folder.Children.Add(new FsNode(name, NodeKind.File, folder)
                {
                    Size = isHardLinkDuplicate ? 0 : size,
                    Allocated = isHardLinkDuplicate ? 0 : allocated,
                    LinkedSize = isHardLinkDuplicate ? size : 0,
                    IsHardLinkDuplicate = isHardLinkDuplicate,
                    FileCount = 1,
                    LastWriteUtc = new DateTime(lastWriteTicks, DateTimeKind.Utc)
                });
                if (++state.Files % ReportEvery == 0)
                {
                    state.Cancel.ThrowIfCancellationRequested();
                    state.OnFiles?.Invoke(state.Files);
                }
            }
        }
    }
}
