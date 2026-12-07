using SpaceSharp.Models;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>A deterministic in-memory sample PC for demos and screenshots (<c>--mock</c>).</summary>
public static class MockSystem
{
    private const long KB = 1024, MB = KB * 1024, GB = MB * 1024, TB = GB * 1024;

    /// <summary>A mock drive.</summary>
    /// <param name="Root">The drive root with its backslash, such as "C:\".</param>
    /// <param name="Label">The volume label shown on the start screen.</param>
    /// <param name="Used">Bytes in use.</param>
    /// <param name="Total">Capacity in bytes.</param>
    /// <param name="Kind">A DriveKind name ("Nvme", "Ssd", "Hdd", "Usb") that picks the start-screen icon.</param>
    /// <param name="Format">The file system name as Windows reports it ("NTFS", "exFAT", "FAT32").</param>
    public sealed record Drive(string Root, string Label, long Used, long Total, string Kind, string Format);

    /// <summary>The mock drives; Kind is a DriveKind name.</summary>
    public static IReadOnlyList<Drive> Drives
    {
        get;
    } = new[]
    {
        // C: is in use by what its tree comes to; the other drives' trees are sized to the figure given here.
        new Drive(@"C:\", "Local Disk", (long)(290.03 * GB), 1 * TB, "Nvme", "NTFS"),
        new Drive(@"D:\", "Data", (long)(1.52 * TB), (long)(1.82 * TB), "Hdd", "NTFS"),
        new Drive(@"E:\", "Games", (long)(3.31 * TB), (long)(3.64 * TB), "Ssd", "NTFS"),
        new Drive(@"F:\", "Backup", (long)(2.16 * TB), (long)(3.64 * TB), "Usb", "exFAT"),
        new Drive(@"G:\", "USB Drive", (long)(12.4 * GB), (long)(57.6 * GB), "Usb", "FAT32")
    };

    /// <summary>A mock saved scan for the start screen.</summary>
    /// <param name="Info">The header as a real saved scan would carry it; its Path is empty because no file exists.</param>
    /// <param name="IsDrive">True when the scan root is a drive, which shows the fill ring and the "changed since" nudge.</param>
    /// <param name="Label">The drive's volume label; null for a folder scan.</param>
    /// <param name="Free">The drive's free bytes now, for the nudge; 0 for a folder scan.</param>
    /// <param name="Total">The drive's capacity in bytes; 0 for a folder scan.</param>
    public sealed record RecentScan(ScanFileInfo Info, bool IsDrive, string? Label, long Free, long Total);

    /// <summary>Puts the settings that are a person's own, and would make one PC's pictures differ from another's, to what the pretend PC
    /// has: the interface at 100% in the app's own font, motion on, the looks' own contrast, no color vision adjustment, and no supporter
    /// key.</summary>
    /// <param name="settings">The settings to change in place; the caller keeps them from being saved.</param>
    internal static void UseNeutralSettings(AppSettings settings)
    {
        settings.TextScale = 100;
        settings.ReadingFont = "Default";
        settings.ReduceMotion = false;
        settings.HighContrast = false;
        settings.ColorVision = "Off";
        settings.SupporterKey = null;
    }

    /// <summary>The mock PC's achievements: an in-memory store with four of the mild ones unlocked at dates relative to now, so screenshots spoil nothing worth keeping secret.</summary>
    /// <returns>A store that is never written to disk.</returns>
    public static Achievements Achievements()
    {
        DateTime now = DateTime.UtcNow;
        var store = new Achievements();
        store.Pretend(Achievement.Speedrun, now - TimeSpan.FromDays(12));
        store.Pretend(Achievement.NightShift, now - TimeSpan.FromDays(9));
        store.Pretend(Achievement.Tourist, now - TimeSpan.FromDays(3));
        store.Pretend(Achievement.Regular, now - TimeSpan.FromDays(1));
        return store;
    }

    /// <summary>The folder the pretend PC has a saved folder scan of.</summary>
    public const string ProjectsFolder = @"C:\Users\User\Projects";

    /// <summary>The size the scan of <see cref="ProjectsFolder"/> comes to.</summary>
    private const long ProjectsBytes = (long)(38.2 * GB);

    /// <summary>How many files each place's tree holds, counted once: the trees are the same on every run, so the saved scans can say
    /// the number the map will show when one is opened.</summary>
    /// <summary>From this size up a file counts as large, and changes little from one day to the next.</summary>
    private const long LargeFile = 1L << 30;

    private static readonly Dictionary<string, int> FileCounts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The number of files in a place's tree.</summary>
    /// <param name="rootPath">A drive root from <see cref="Drives"/> or <see cref="ProjectsFolder"/>.</param>
    /// <returns>The count, built once and remembered.</returns>
    private static int FilesIn(string rootPath)
    {
        lock (FileCounts)
        {
            if (!FileCounts.TryGetValue(rootPath, out int files))
            {
                files = new Builder(DateTime.UtcNow).Tree(rootPath).FileCount;
                FileCounts[rootPath] = files;
            }
            return files;
        }
    }

    /// <summary>The history of a mock place: how full it was at nine scans over two weeks, ending with yesterday's scan and
    /// today's, so the Changes view has a timeline to draw.</summary>
    /// <param name="root">The place's tree from <see cref="Build"/>.</param>
    /// <param name="info">The header of the scan on screen.</param>
    /// <param name="baseline">The header of the scan it is compared with.</param>
    /// <returns>The scans, oldest first. The earlier ones climb unevenly toward yesterday's size, with one larger step, as a drive in use does.</returns>
    public static IReadOnlyList<ScanPoint> History(FsNode root, ScanFileInfo info, ScanFileInfo baseline)
    {
        long now = info.Bytes;
        long before = root.BaselineSize ?? now;
        long total = now + info.FreeBytes;
        // How far below yesterday each earlier scan was, in thousandths of yesterday's size, and how many days before it.
        (int Days, int Below)[] earlier = { (13, 46), (11, 43), (9, 41), (6, 14), (4, 11), (3, 13), (1, 4) };
        var points = new List<ScanPoint>();
        foreach ((int days, int below) in earlier)
        {
            long used = before - before / 1000 * below;
            points.Add(new ScanPoint(baseline.ScannedUtc.AddDays(-days).AddHours(-days % 5), used, info.FreeBytes == 0 ? 0 : total - used, info.FileCount));
        }
        points.Add(new ScanPoint(baseline.ScannedUtc, before, info.FreeBytes == 0 ? 0 : total - before, info.FileCount));
        points.Add(new ScanPoint(info.ScannedUtc, now, info.FreeBytes, info.FileCount));

        return points;
    }

    /// <summary>The pretend PC's notes: a handful on every drive, of all three kinds, so the side
    /// panel, its filter and the map's marks have something to show whichever sample scan is open.</summary>
    /// <returns>Notes on folders the sample drives have, written over the last months.</returns>
    public static NoteBook Notes()
    {
        DateTime now = DateTime.UtcNow;
        var book = new NoteBook();
        book.Set(new FolderNote(@"C:\Users\User\Videos\Recordings", NoteTag.Keep, "Raw footage. Not backed up anywhere else yet.", now.AddDays(-24)));
        book.Set(new FolderNote(@"C:\Games Library\common\Game One", NoteTag.CanGo, "Finished it. Uninstall when I need the room.", now.AddDays(-6)));
        book.Set(new FolderNote(@"C:\Windows.old", NoteTag.AskFirst, "Check that the upgrade went fine before this goes.", now.AddDays(-2)));
        book.Set(new FolderNote(@"C:\Users\User\Downloads", NoteTag.CanGo, "Mostly installers that have already been run. Sort through it first.", now.AddDays(-11)));
        book.Set(new FolderNote(@"C:\Users\User\Games", NoteTag.Keep, "Save files and mods. The games themselves are in Games Library.", now.AddDays(-40)));
        book.Set(new FolderNote(@"C:\Windows\Installer", NoteTag.Keep, "Looks like junk, but Windows needs it to repair and remove programs.", now.AddDays(-63)));
        book.Set(new FolderNote(@"C:\ProgramData\Package Cache", NoteTag.AskFirst, "Installers kept for repairs. Read up before clearing it.", now.AddDays(-17)));
        book.Set(new FolderNote(@"D:\Photos", NoteTag.Keep, "The only copy of these years.", now.AddDays(-120)));
        book.Set(new FolderNote(@"D:\Virtual Machines\Old Windows", NoteTag.CanGo, "Not started since the move to the new PC.", now.AddDays(-9)));
        book.Set(new FolderNote(@"D:\Archive\Old PC", NoteTag.AskFirst, "Look for the tax papers in here before it goes.", now.AddDays(-75)));
        book.Set(new FolderNote(@"D:\Installers", NoteTag.CanGo, "All of these can be downloaded again.", now.AddDays(-28)));
        book.Set(new FolderNote(@"E:\Library\shadercache", NoteTag.CanGo, "Rebuilds itself. The first start of each game is slower afterwards.", now.AddDays(-13)));
        book.Set(new FolderNote(@"E:\Mods\Saves Backup", NoteTag.Keep, "Years of save files.", now.AddDays(-52)));
        book.Set(new FolderNote(@"E:\Captures", NoteTag.AskFirst, "Pick out the clips worth keeping, then clear the rest.", now.AddDays(-5)));
        book.Set(new FolderNote(@"F:\Phone Backup", NoteTag.Keep, "The old phone is gone. This is all there is.", now.AddDays(-90)));
        book.Set(new FolderNote(@"F:\System Images\Image 01", NoteTag.CanGo, "The oldest image. The two newest are enough.", now.AddDays(-20)));
        book.Set(new FolderNote(@"F:\Old Laptop", NoteTag.AskFirst, "Photos in here are not backed up anywhere else yet.", now.AddDays(-66)));
        book.Set(new FolderNote(@"G:\Install Media", NoteTag.Keep, "Bootable. Needed if the PC will not start.", now.AddDays(-45)));
        book.Set(new FolderNote(@"G:\Photos to Print", NoteTag.CanGo, "Printed last month.", now.AddDays(-8)));

        return book;
    }

    /// <summary>The mock saved scans, newest first.</summary>
    /// <returns>Three drive scans and one folder scan with scan times relative to now, so the ages read naturally whenever the app runs.
    /// Two drives (D: and G:) have no saved scan, so the scan switcher has drives to offer under "Not scanned yet".</returns>
    public static IReadOnlyList<RecentScan> RecentScans()
    {
        DateTime now = DateTime.UtcNow;

        // filledSince is how much the drive filled after the scan, so the start screen's nudge has something to say; withTop gives the
        // newest scan the mock tree's largest top-level items, so the card's small map has something to draw.
        RecentScan DriveScan(Drive drive, TimeSpan ago, long filledSince = 0, bool withTop = false)
        {
            int files = FilesIn(drive.Root);
            List<ScanTopItem>? top = null;
            if (withTop)
            {
                FsNode tree = new Builder(now).Tree(drive.Root);
                top = tree.Children.Where(child => child.IsReal && child.Size > 0).OrderByDescending(child => child.Size).Take(16)
                    .Select(child => new ScanTopItem(child.Name, child.IsDirectory, child.Size, child.Allocated)).ToList();
            }
            var info = new ScanFileInfo(
                drive.Root,
                now - ago,
                "mock",
                drive.Total - drive.Used + filledSince,
                files,
                drive.Used - filledSince,
                string.Empty,
                top);
            return new RecentScan(info, true, drive.Label, drive.Total - drive.Used, drive.Total);
        }

        var folderScanInfo = new ScanFileInfo(
            ProjectsFolder, now - TimeSpan.FromDays(14), "mock", 0, FilesIn(ProjectsFolder), ProjectsBytes, string.Empty);

        return new[]
        {
            DriveScan(Drives[0], TimeSpan.FromHours(13), (long)(14.2 * GB), withTop: true),
            DriveScan(Drives[3], TimeSpan.FromDays(3)),
            DriveScan(Drives[2], TimeSpan.FromDays(7), (long)(61.5 * GB)),
            new RecentScan(folderScanInfo, false, null, 0, 0)
        };
    }

    /// <summary>Builds a place's mock tree with free space, a baseline from yesterday and the items gone since.</summary>
    /// <param name="rootPath">A drive root from <see cref="Drives"/>, each of which has a tree of its own, or <see cref="ProjectsFolder"/>;
    /// any other path gets the system drive's tree under that name.</param>
    /// <returns>The sorted tree, a header dated 13 hours ago, the same header dated a day ago as the baseline, and the gone items by
    /// folder. A drive's tree has a free-space node and the scan method its file system allows; a folder's has neither free space nor
    /// the file table.</returns>
    public static (FsNode Root, ScanFileInfo Info, ScanFileInfo Baseline, ScanComparison Comparison) Build(string rootPath = @"C:\")
    {
        DateTime now = DateTime.UtcNow;
        var builder = new Builder(now);
        FsNode root = builder.Tree(rootPath);
        root.SortBy(SizeMeasure.FileSize);

        var comparison = new ScanComparison();
        MarkBaseline(root, comparison);
        comparison.Sort();

        bool isFolder = string.Equals(rootPath, ProjectsFolder, StringComparison.OrdinalIgnoreCase);
        Drive drive = Drives.FirstOrDefault(candidate => string.Equals(candidate.Root, rootPath, StringComparison.OrdinalIgnoreCase))
                      ?? Drives[0];
        long free = 0;
        if (!isFolder)
        {
            free = Math.Max(0, drive.Total - root.Size);
            root.AddFreeSpace(free);
        }

        // Only NTFS has a file table to read; the exFAT and FAT32 drives, and a folder, were walked.
        string method = !isFolder && drive.Format == "NTFS" ? "MFT, links once" : "folder walk, links once";
        var info = new ScanFileInfo(
            rootPath, now.AddHours(-13), method, free, root.FileCount, root.Size - free, string.Empty);
        ScanFileInfo baseline = info with
        {
            ScannedUtc = now.AddDays(-1)
        };
        return (root, info, baseline, comparison);
    }

    // ------------------------------------------------------------------ the tree

    /// <summary>A canned duplicate search of the mock tree, since a real one reads bytes the pretend files do not have.</summary>
    /// <param name="root">A tree from <see cref="Build"/>.</param>
    /// <returns>The files the tree holds twice under the same name and size, as sets, biggest waste first, with made-up hashes.</returns>
    public static DuplicateResult Duplicates(FsNode root)
    {
        var groups = new List<DuplicateGroup>();
        foreach (IGrouping<(string, long), FsNode> same in root.DescendantFiles().GroupBy(file => (file.Name, file.Size)))
        {
            var files = same.OrderBy(file => file.FullPath, StringComparer.OrdinalIgnoreCase).ToList();
            if (files.Count > 1)
            {
                string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(same.Key.Item1 + same.Key.Item2))).ToLowerInvariant();
                groups.Add(new DuplicateGroup(same.Key.Item2, files, hash));
            }
        }
        groups = groups.OrderByDescending(group => group.Wasted).ToList();
        return new DuplicateResult(groups, groups.Sum(group => group.Files.Count), groups.Sum(group => group.Size * group.Files.Count));
    }

    /// <summary>Builds the fixed sample tree; one instance per tree so the random sequence starts over.</summary>
    private sealed class Builder
    {
        private readonly DateTime _now;
        private long _seed = 20260924;

        /// <summary>Creates a builder whose file dates are relative to the given moment.</summary>
        /// <param name="now">The reference time, UTC; files are dated months before it.</param>
        public Builder(DateTime now) => _now = now;

        /// <summary>The next value of a Lehmer sequence, 0 to 1; the fixed seed keeps every mock tree identical.</summary>
        /// <returns>A pseudo-random fraction in [0, 1); the sequence is the same on every run.</returns>
        private double NextRandom() => (_seed = _seed * 16807 % 2147483647) / 2147483647.0;

        /// <summary>Adds a file with its size rounded to whole bytes, its allocation rounded up to 4 KB and a stable date from its path.</summary>
        /// <param name="parent">The folder the file goes in; the file is appended to its children.</param>
        /// <param name="name">The file name with extension; the extension decides its category color.</param>
        /// <param name="bytes">The size in bytes, as a double so callers can write 1.3 * GB.</param>
        /// <returns>The new file node.</returns>
        private FsNode AddFile(FsNode parent, string name, double bytes)
        {
            var file = new FsNode(name, NodeKind.File, parent) { Size = (long)Math.Round(bytes) };
            file.Allocated = (file.Size + 4095) / 4096 * 4096;
            file.FileCount = 1;
            file.LastWriteUtc = _now.AddMonths(-MonthsAgo(file.FullPath)).AddDays(-3);
            parent.Children.Add(file);
            return file;
        }

        /// <summary>Adds an empty folder, to be filled by later calls.</summary>
        /// <param name="parent">The containing folder, or null for the root, which is then not attached anywhere.</param>
        /// <param name="name">The folder name, or the full root path when <paramref name="parent"/> is null.</param>
        /// <returns>The new folder node.</returns>
        private FsNode AddFolder(FsNode? parent, string name)
        {
            var folder = new FsNode(name, NodeKind.Directory, parent);
            parent?.Children.Add(folder);
            return folder;
        }

        /// <summary>Adds <paramref name="count"/> files named by the pattern ("#" is the number), skewed toward the small end.</summary>
        /// <param name="parent">The folder the files go in.</param>
        /// <param name="pattern">A name with "#" where the 1-based number goes, such as "clip_#.mp4".</param>
        /// <param name="count">How many files to add; each draws one value from the random sequence.</param>
        /// <param name="minMb">The smallest size, in megabytes.</param>
        /// <param name="maxMb">The largest size, in megabytes; most files land much nearer <paramref name="minMb"/>.</param>
        private void Many(FsNode parent, string pattern, int count, double minMb, double maxMb)
        {
            for (int i = 0; i < count; i++)
            {
                double megabytes = minMb + (maxMb - minMb) * Math.Pow(NextRandom(), 2.4);
                AddFile(parent, pattern.Replace("#", (i + 1).ToString()), megabytes * MB);
            }
        }

        /// <summary>Builds the tree of one place on the pretend PC.</summary>
        /// <param name="rootPath">A drive root from <see cref="Drives"/> or <see cref="ProjectsFolder"/>; anything else gets the system drive's tree.</param>
        /// <returns>The finished root with every folder summed; not yet sorted. Every place but the system drive is sized to what
        /// <see cref="Drives"/> says is in use, so the side panel and the map agree.</returns>
        public FsNode Tree(string rootPath)
        {
            if (string.Equals(rootPath, ProjectsFolder, StringComparison.OrdinalIgnoreCase))
            {
                return Sized(ProjectsTree(rootPath), ProjectsBytes);
            }
            Drive? drive = Drives.FirstOrDefault(candidate => string.Equals(candidate.Root, rootPath, StringComparison.OrdinalIgnoreCase));
            return drive?.Label switch
            {
                "Data" => Sized(DataTree(rootPath), drive.Used),
                "Games" => Sized(GamesTree(rootPath), drive.Used),
                "Backup" => Sized(BackupTree(rootPath), drive.Used),
                "USB Drive" => Sized(UsbTree(rootPath), drive.Used),
                _ => SystemTree(rootPath)
            };
        }

        /// <summary>Scales every file so the tree comes to a wanted size, then sums the folders.</summary>
        /// <param name="root">An unfinished tree whose file sizes are right in proportion.</param>
        /// <param name="bytes">The size the whole tree is to have.</param>
        /// <returns>The same root, finished; its size is within a few bytes per file of <paramref name="bytes"/>.</returns>
        private static FsNode Sized(FsNode root, long bytes)
        {
            var files = new List<FsNode>();
            Collect(root, files);
            long drawn = files.Sum(file => file.Size);
            double factor = drawn > 0 ? (double)bytes / drawn : 1;
            foreach (FsNode file in files)
            {
                file.Size = Math.Max(1, (long)Math.Round(file.Size * factor));
                file.Allocated = (file.Size + 4095) / 4096 * 4096;
            }
            Finish(root);
            return root;
        }

        /// <summary>Lists the files of an unfinished tree.</summary>
        /// <param name="folder">The subtree root.</param>
        /// <param name="files">Receives every file under it.</param>
        private static void Collect(FsNode folder, List<FsNode> files)
        {
            foreach (FsNode child in folder.Children)
            {
                if (child.IsDirectory)
                {
                    Collect(child, files);
                }
                else
                {
                    files.Add(child);
                }
            }
        }

        /// <summary>D: a hard disk of films, series, music, photos and old disk images.</summary>
        /// <param name="rootPath">The drive root.</param>
        /// <returns>The unfinished tree, in proportion; <see cref="Sized"/> gives it its size.</returns>
        private FsNode DataTree(string rootPath)
        {
            FsNode root = AddFolder(null, rootPath);

            FsNode media = AddFolder(root, "Media");
            Many(AddFolder(media, "Films"), "film_#.mkv", 46, 6_000, 52_000);
            FsNode series = AddFolder(media, "Series");
            foreach (string show in new[] { "Show One", "Show Two", "Show Three", "Show Four" })
            {
                FsNode showFolder = AddFolder(series, show);
                for (int season = 1; season <= 3; season++)
                {
                    Many(AddFolder(showFolder, $"Season {season}"), $"s{season:00}e#.mkv", 10, 900, 4_200);
                }
            }
            FsNode music = AddFolder(media, "Music");
            for (int album = 1; album <= 14; album++)
            {
                Many(AddFolder(music, $"Album {album:00}"), "track_#.flac", 11, 18, 60);
            }

            FsNode photos = AddFolder(root, "Photos");
            for (int year = 2019; year <= 2025; year++)
            {
                FsNode yearFolder = AddFolder(photos, year.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Many(yearFolder, "raw_#.cr3", 110, 22, 34);
                Many(yearFolder, "photo_#.jpg", 110, 3, 11);
            }

            FsNode machines = AddFolder(root, "Virtual Machines");
            AddFile(AddFolder(machines, "Test PC"), "Test PC.vhdx", 96 * GB);
            AddFile(AddFolder(machines, "Linux"), "Linux.vhdx", 58 * GB);
            AddFile(AddFolder(machines, "Old Windows"), "Old Windows.vmdk", 71 * GB);

            FsNode archive = AddFolder(root, "Archive");
            Many(AddFolder(archive, "Disk Images"), "disc_#.iso", 16, 700, 8_200);
            Many(AddFolder(archive, "Old PC"), "backup_#.7z", 12, 2_000, 24_000);
            Many(AddFolder(archive, "Scanned Papers"), "scan_#.pdf", 60, 1, 40);

            Many(AddFolder(root, "Installers"), "setup_#.exe", 34, 20, 2_400);
            FsNode documents = AddFolder(root, "Documents");
            Many(documents, "document_#.docx", 40, 0.05, 3);
            Many(documents, "sheet_#.xlsx", 24, 0.1, 9);
            AddFolder(root, "New folder");
            return root;
        }

        /// <summary>E: a solid-state drive of installed games.</summary>
        /// <param name="rootPath">The drive root.</param>
        /// <returns>The unfinished tree, in proportion.</returns>
        private FsNode GamesTree(string rootPath)
        {
            FsNode root = AddFolder(null, rootPath);
            FsNode library = AddFolder(root, "Library");
            FsNode common = AddFolder(library, "common");
            string[] titles =
            {
                "Racing Game", "Space Game", "Farming Game", "City Builder", "Flight Sim", "Strategy Game", "Fantasy RPG",
                "Survival Game", "Football Game", "Truck Sim", "Puzzle Game", "Shooter", "Platformer", "Card Game"
            };
            for (int index = 0; index < titles.Length; index++)
            {
                // The first titles are the giants, the last ones small, as a real library is.
                double weight = Math.Pow(0.80, index);
                FsNode game = AddFolder(common, titles[index]);
                FsNode data = AddFolder(game, "Data");
                Many(data, "pack_#.pak", 6 + (int)Math.Round(16 * weight), 900 * weight + 60, 16_000 * weight + 400);
                Many(AddFolder(data, "Audio"), "voice_#.pck", 8, 80 * weight + 10, 2_200 * weight + 60);
                Many(AddFolder(game, "Movies"), "cutscene_#.mp4", 6, 60 * weight + 10, 1_800 * weight + 80);
                Many(AddFolder(game, "bin"), "module_#.dll", 18, 0.2, 40);
                AddFile(game, titles[index].Replace(" ", string.Empty) + ".exe", (30 + 90 * weight) * MB);
            }
            Many(AddFolder(library, "shadercache"), "shaders_#.bin", 44, 40, 1_900);
            Many(AddFolder(library, "downloading"), "chunk_#.tmp", 30, 200, 2_400);
            FsNode workshop = AddFolder(AddFolder(library, "workshop"), "content");
            for (int mod = 1; mod <= 9; mod++)
            {
                Many(AddFolder(workshop, $"Mod {mod:00}"), "mod_#.pak", 7, 30, 2_600);
            }

            FsNode mods = AddFolder(root, "Mods");
            Many(AddFolder(mods, "Texture Packs"), "textures_#.zip", 18, 300, 9_000);
            Many(AddFolder(mods, "Saves Backup"), "saves_#.zip", 22, 5, 400);
            Many(AddFolder(root, "Captures"), "capture_#.mp4", 26, 200, 9_500);
            return root;
        }

        /// <summary>F: an external disk of backups.</summary>
        /// <param name="rootPath">The drive root.</param>
        /// <returns>The unfinished tree, in proportion.</returns>
        private FsNode BackupTree(string rootPath)
        {
            FsNode root = AddFolder(null, rootPath);

            FsNode images = AddFolder(root, "System Images");
            for (int image = 1; image <= 5; image++)
            {
                FsNode imageFolder = AddFolder(images, $"Image {image:00}");
                AddFile(imageFolder, "Disk C.vhdx", (150 + NextRandom() * 90) * GB);
                AddFile(imageFolder, "System Reserved.vhdx", 0.4 * GB);
                AddFile(imageFolder, "catalog.xml", 0.02 * MB);
            }

            FsNode history = AddFolder(AddFolder(AddFolder(root, "File History"), "User"), "Data");
            Many(AddFolder(history, "Documents"), "document_#.docx", 70, 0.05, 6);
            Many(AddFolder(history, "Pictures"), "photo_#.jpg", 150, 2, 12);
            Many(AddFolder(history, "Videos"), "video_#.mp4", 34, 300, 14_000);
            Many(AddFolder(history, "Music"), "song_#.mp3", 120, 3, 14);

            FsNode phone = AddFolder(AddFolder(root, "Phone Backup"), "DCIM");
            Many(phone, "IMG_#.jpg", 180, 2, 8);
            Many(phone, "VID_#.mp4", 44, 80, 5_200);

            FsNode laptop = AddFolder(AddFolder(AddFolder(root, "Old Laptop"), "Users"), "User");
            Many(AddFolder(laptop, "Desktop"), "file_#.pdf", 40, 0.2, 30);
            Many(AddFolder(laptop, "Downloads"), "download_#.zip", 46, 10, 3_800);
            Many(AddFolder(laptop, "Videos"), "holiday_#.mov", 20, 500, 16_000);

            Many(AddFolder(root, "Archives"), "archive_#.7z", 24, 2_000, 46_000);
            return root;
        }

        /// <summary>G: a FAT32 memory stick, where no file can reach 4 GB.</summary>
        /// <param name="rootPath">The drive root.</param>
        /// <returns>The unfinished tree, in proportion; the largest file stays well under the file system's limit after sizing.</returns>
        private FsNode UsbTree(string rootPath)
        {
            FsNode root = AddFolder(null, rootPath);

            FsNode sources = AddFolder(AddFolder(root, "Install Media"), "sources");
            AddFile(sources, "install.swm", 3.2 * GB);
            AddFile(sources, "install2.swm", 2.1 * GB);
            AddFile(sources, "boot.wim", 0.5 * GB);
            Many(sources, "package_#.cab", 30, 1, 60);

            FsNode apps = AddFolder(root, "Portable Apps");
            foreach (string app in new[] { "Editor", "Viewer", "Player", "Tools" })
            {
                Many(AddFolder(apps, app), "module_#.dll", 16, 0.2, 30);
            }
            Many(AddFolder(root, "Photos to Print"), "print_#.jpg", 70, 3, 14);
            Many(AddFolder(root, "Presentations"), "slides_#.pptx", 18, 4, 160);
            Many(AddFolder(root, "Music"), "song_#.mp3", 160, 3, 12);
            Many(AddFolder(root, "Videos"), "clip_#.mp4", 9, 60, 520);
            Many(root, "notes_#.txt", 6, 0.001, 0.02);
            return root;
        }

        /// <summary>The Projects folder scanned on its own: source trees with their packages, build output and data.</summary>
        /// <param name="rootPath">The folder's full path, which names the root.</param>
        /// <returns>The unfinished tree, in proportion.</returns>
        private FsNode ProjectsTree(string rootPath)
        {
            FsNode root = AddFolder(null, rootPath);
            foreach (string name in new[] { "Project A", "Project B", "Project C", "Project D", "Project E", "Project F" })
            {
                FsNode project = AddFolder(root, name);
                Many(AddFolder(project, "src"), "source_#.cs", 60, 0.004, 0.09);
                FsNode modules = AddFolder(project, "node_modules");
                foreach (string package in new[] { "package-one", "package-two", "package-three", "package-four", "package-five" })
                {
                    Many(AddFolder(modules, package), "index_#.js", 26, 0.01, 6);
                }
                Many(AddFolder(AddFolder(project, "bin"), "Debug"), "library_#.dll", 30, 0.1, 40);
                Many(AddFolder(AddFolder(AddFolder(project, ".git"), "objects"), "pack"), "pack_#.pack", 4, 20, 900);
                Many(AddFolder(project, "assets"), "image_#.png", 36, 0.2, 18);
            }
            FsNode data = AddFolder(root, "Datasets");
            Many(data, "table_#.parquet", 12, 200, 2_400);
            Many(data, "export_#.csv", 20, 5, 700);
            Many(AddFolder(root, "Containers"), "image_#.tar", 8, 300, 2_800);
            return root;
        }

        /// <summary>Builds the system drive: a user profile, a games library, Program Files, Windows, Windows.old and the page files.</summary>
        /// <param name="rootPath">The root node's name, normally a drive root.</param>
        /// <returns>The finished root with every folder summed; not yet sorted.</returns>
        private FsNode SystemTree(string rootPath)
        {
            FsNode root = AddFolder(null, rootPath);

            FsNode users = AddFolder(root, "Users");
            FsNode user = AddFolder(users, "User");
            FsNode games = AddFolder(user, "Games");
            FsNode example = AddFolder(games, "Example Game");
            FsNode exampleData = AddFolder(example, "data");
            for (int i = 1; i <= 12; i++)
            {
                AddFile(exampleData, $"level_{i:00}.pak", (1.3 + NextRandom() * 1.9) * GB);
            }

            for (int i = 1; i <= 6; i++)
            {
                AddFile(exampleData, $"cinematics_{i:00}.pak", (1.1 + NextRandom() * 0.9) * GB);
            }

            AddFile(exampleData, "intro.pak", 0.62 * GB);
            AddFile(exampleData, "ui.pak", 0.54 * GB);
            AddFile(exampleData, "scripts.pak", 0.21 * GB);
            Many(AddFolder(exampleData, "saves"), "save_#.sav", 30, 0.4, 3);
            Many(AddFolder(example, "bin"), "module_#.dll", 40, 0.1, 8);
            AddFile(example, "ExampleGame.exe", 0.2 * MB);
            FsNode sampleBuild = AddFolder(AddFolder(games, "Sample Game"), "Build");
            AddFile(sampleBuild, "game_data.pak", 3.4 * GB);
            AddFile(sampleBuild, "engine.dll", 31 * MB);
            Many(AddFolder(sampleBuild, "assets"), "asset_#.bundle", 28, 20, 180);

            FsNode recordings = AddFolder(AddFolder(user, "Videos"), "Recordings");
            AddFile(recordings, "recording_01.mp4", 4.3 * GB);
            AddFile(recordings, "recording_02.mp4", 3.2 * GB);
            AddFile(recordings, "recording_03.mp4", 2.6 * GB);
            Many(recordings, "clip_#.mp4", 14, 60, 900);
            FsNode downloads = AddFolder(user, "Downloads");
            AddFile(downloads, "os_installer.iso", 5.4 * GB);
            AddFile(downloads, "linux_image.iso", 5.7 * GB);
            AddFile(downloads, "setup.exe", 1.3 * GB);
            AddFile(downloads, "tools.zip", 0.18 * GB);
            Many(downloads, "archive_#.zip", 22, 2, 260);
            Many(downloads, "photo_#.jpg", 30, 1, 6);
            AddFolder(downloads, "New folder");
            FsNode pictures = AddFolder(user, "Pictures");
            Many(AddFolder(pictures, "Screenshots"), "screenshot_#.png", 120, 0.4, 5);
            FsNode camera = AddFolder(pictures, "Camera");
            Many(camera, "photo_#.jpg", 160, 2, 9);
            // Copies of the same files in two places, for the duplicate finder's scene; Duplicates() pairs them by name and size.
            FsNode holiday = AddFolder(pictures, "Holiday 2025");
            foreach (int i in new[] { 3, 7, 12, 18, 25 })
            {
                AddFile(holiday, $"photo_{i}.jpg", camera.Children[i - 1].Size);
            }
            FsNode documents = AddFolder(user, "Documents");
            FsNode backup = AddFolder(documents, "Backup");
            AddFile(backup, "recording_01.mp4", 4.3 * GB);
            AddFile(backup, "os_installer.iso", 5.4 * GB);
            AddFile(AddFolder(backup, "Old"), "tools.zip", 0.18 * GB);
            AddFolder(AddFolder(documents, "Drafts"), "2024");
            AddFolder(documents, "Scans");
            FsNode savedGames = AddFolder(documents, "Saved Games");
            Many(AddFolder(savedGames, "Game One"), "save_#.dat", 40, 2, 9);
            Many(AddFolder(savedGames, "Game Two"), "save_#.dat", 30, 8, 24);
            Many(documents, "document_#.docx", 18, 0.05, 2);
            Many(documents, "report_#.pdf", 12, 0.2, 6);
            FsNode projects = AddFolder(user, "Projects");
            AddFolder(AddFolder(AddFolder(projects, "Project D"), "bin"), "Debug");
            Many(AddFolder(projects, "Project A"), "source_#.cs", 16, 0.01, 0.06);
            Many(AddFolder(projects, "Project B"), "source_#.js", 60, 0.01, 0.2);
            Many(AddFolder(projects, "Project C"), "source_#.py", 30, 0.02, 0.5);
            FsNode local = AddFolder(AddFolder(user, "AppData"), "Local");
            Many(AddFolder(local, "Shader Cache"), "cache_#.bin", 40, 8, 90);
            Many(AddFolder(local, "Temp"), "temp_#.tmp", 80, 0.1, 40);
            FsNode browserCache = AddFolder(AddFolder(AddFolder(AddFolder(local, "Web Browser"), "User Data"), "Default"), "Cache");
            Many(browserCache, "f_#", 60, 2, 40);
            Many(AddFolder(local, "Code Editor"), "index_#.dat", 40, 5, 60);

            FsNode common = AddFolder(AddFolder(root, "Games Library"), "common");
            FsNode content = AddFolder(AddFolder(common, "Game One"), "content");
            for (int i = 1; i <= 14; i++)
            {
                AddFile(content, $"content_{i:00}.pak", (1.2 + NextRandom() * 4.2) * GB);
            }
            Many(content, "expansion_#.pak", 8, 800, 3600);
            FsNode two = AddFolder(AddFolder(common, "Game Two"), "Data");
            for (int i = 1; i <= 12; i++)
            {
                AddFile(two, $"textures_{i:00}.pak", (1.4 + NextRandom() * 2.6) * GB);
            }
            AddFile(two, "meshes.pak", 3.8 * GB);
            AddFile(two, "audio.pak", 4.9 * GB);
            AddFile(two, "world.dat", 0.46 * GB);
            FsNode three = AddFolder(AddFolder(common, "Game Three"), "Data");
            AddFile(three, "world.pak", 7.9 * GB);
            AddFile(three, "shared.pak", 3.1 * GB);
            AddFile(three, "textures.pak", 4.4 * GB);
            AddFile(three, "streaming.pak", 9.8 * GB);
            AddFile(three, "models.pak", 2.7 * GB);
            Many(three, "language_#.pak", 8, 100, 900);

            FsNode programs = AddFolder(root, "Program Files");
            FsNode editor = AddFolder(programs, "Code Editor");
            Many(AddFolder(editor, "lib"), "library_#.jar", 70, 2, 60);
            Many(AddFolder(editor, "plugins"), "plugin_#.jar", 90, 0.5, 30);
            Many(AddFolder(programs, "Graphics Driver"), "driver_#.dll", 40, 5, 120);
            Many(AddFolder(AddFolder(programs, "Office Suite"), "root"), "component_#.dll", 70, 1, 60);
            Many(AddFolder(AddFolder(programs, "Runtime"), "shared"), "library_#.dll", 90, 0.1, 12);

            FsNode windows = AddFolder(root, "Windows");
            Many(AddFolder(windows, "WinSxS"), "component_#", 260, 1, 80);
            Many(AddFolder(windows, "System32"), "driver_#.sys", 160, 0.1, 40);
            Many(AddFolder(windows, "Installer"), "package_#.msi", 30, 20, 400);
            Many(AddFolder(AddFolder(windows, "SoftwareDistribution"), "Download"), "update_#.cab", 24, 30, 700);

            FsNode old = AddFolder(root, "Windows.old");
            FsNode oldWindows = AddFolder(old, "Windows");
            Many(AddFolder(oldWindows, "WinSxS"), "component_#", 120, 1, 60);
            Many(AddFolder(oldWindows, "System32"), "driver_#.sys", 80, 0.1, 30);
            Many(AddFolder(AddFolder(old, "Users"), "User"), "file_#.dat", 40, 1, 200);

            FsNode programData = AddFolder(root, "ProgramData");
            Many(AddFolder(programData, "Package Cache"), "package_#.msi", 40, 5, 150);
            Many(AddFolder(programData, "Shared Data"), "data_#.bin", 40, 1, 80);
            Many(AddFolder(AddFolder(root, "$Recycle.Bin"), "S-1-5-21"), "$R#.tmp", 25, 5, 400);
            AddFile(root, "pagefile.sys", 16 * GB);
            AddFile(root, "hiberfil.sys", 12.7 * GB);
            AddFile(root, "swapfile.sys", 256 * MB);

            Finish(root);
            return root;
        }

        /// <summary>Finishes every folder bottom-up so sizes and counts are summed.</summary>
        /// <param name="folder">The subtree root; its subfolders are finished before it.</param>
        private static void Finish(FsNode folder)
        {
            foreach (FsNode child in folder.Children)
            {
                if (child.IsDirectory)
                {
                    Finish(child);
                }
            }

            folder.FinishDirectory();
        }

        /// <summary>A stable per-path age in months, 0 to 47, weighted toward recent.</summary>
        /// <param name="path">The file's full path; the same path always gives the same age.</param>
        /// <returns>Whole months, 0 to 47.</returns>
        private static int MonthsAgo(string path)
        {
            int hash = 7;
            foreach (char character in path)
            {
                hash = unchecked(hash * 31 + character);
            }

            double fraction = ((uint)hash % 1000) / 1000.0;
            return (int)Math.Floor(Math.Pow(fraction, 1.6) * 48);
        }
    }

    // ------------------------------------------------------------------ baseline

    /// <summary>Assigns a stable baseline to every node, a day's worth of change: about 3% new, 9% grew and 6% shrank, each by a few percent, the rest unchanged; a few folders also lost files.</summary>
    /// <param name="node">The subtree root; every descendant gets <see cref="FsNode.HasBaseline"/> and its baseline sizes.</param>
    /// <param name="comparison">Receives the gone items of the folders <see cref="GoneFrom"/> names.</param>
    /// <returns>The subtree's baseline size in bytes, gone items included, which becomes the folder's own baseline.</returns>
    private static long MarkBaseline(FsNode node, ScanComparison comparison)
    {
        node.HasBaseline = true;
        if (!node.IsDirectory)
        {
            long? before = BaselineOf(node);
            node.BaselineSize = before;
            node.BaselineAllocated = before is null ? null : (before.Value + 4095) / 4096 * 4096;
            return before ?? 0;
        }

        long baselineTotal = 0;
        foreach (FsNode child in node.Children)
        {
            if (child.IsReal)
            {
                baselineTotal += MarkBaseline(child, comparison);
            }
        }

        foreach (GoneEntry gone in GoneFrom(node))
        {
            comparison.Add(node, gone);
            baselineTotal += gone.Size;
        }

        node.BaselineSize = baselineTotal;
        node.BaselineAllocated = baselineTotal;
        return baselineTotal;
    }

    /// <summary>The items that were in a folder yesterday and are gone today.</summary>
    /// <param name="folder">Any folder of the mock tree; matched by name, and by parent name where the name repeats.</param>
    /// <returns>The gone entries for the folders that have any, a few on every drive; empty for every other folder.</returns>
    private static IEnumerable<GoneEntry> GoneFrom(FsNode folder)
    {
        static GoneEntry GoneFile(string name, double bytes) =>
            new(name, false, (long)bytes, ((long)bytes + 4095) / 4096 * 4096, 1);
        static GoneEntry GoneDir(string name, double bytes, int files) =>
            new(name, true, (long)bytes, ((long)bytes + 4095) / 4096 * 4096, files);

        switch (folder.Name)
        {
            case "Downloads":
                yield return GoneFile("old_installer.iso", 1.4 * GB);
                yield return GoneFile("archive_old.zip", 310 * MB);
                break;
            case "Download" when folder.Parent?.Name == "SoftwareDistribution":
                for (int i = 1; i <= 3; i++)
                {
                    yield return GoneFile($"update_old_{i:00}.cab", (120 + i * 95) * MB);
                }
                break;
            case "Recordings":
                yield return GoneFile("recording_00.mp4", 640 * MB);
                break;
            case "content" when folder.Parent?.Name == "Game One":
                yield return GoneFile("content_15.pak", 780 * MB);
                break;
            case "Temp":
                yield return GoneDir("installer_cache", 260 * MB, 212);
                break;
            case "Shader Cache":
                yield return GoneDir("old_driver", 340 * MB, 48);
                break;
            // ---- the other drives
            case "Films":
                yield return GoneFile("film_00.mkv", 4.7 * GB);
                break;
            case "Installers":
                yield return GoneFile("setup_old.exe", 1.6 * GB);
                yield return GoneFile("driver_pack.zip", 740 * MB);
                break;
            case "downloading":
                yield return GoneDir("finished_update", 2.6 * GB, 96);
                break;
            case "shadercache":
                yield return GoneDir("old_shaders", 900 * MB, 310);
                break;
            case "System Images":
                yield return GoneDir("Image 00", 12 * GB, 3);
                break;
            case "Photos to Print":
                yield return GoneFile("print_00.jpg", 9 * MB);
                break;
            case "Containers":
                yield return GoneFile("image_old.tar", 420 * MB);
                break;
        }
    }

    /// <summary>The size a file had in the baseline, decided by a hash of its name so the same name always changes the same way.
    /// The changes are what one ordinary day leaves behind: most files are untouched, a few small ones are new, some grew or shrank
    /// by a few percent, and a file of a gigabyte or more at most grew a little, since nobody gains a 10 GB file overnight.</summary>
    /// <param name="file">A file node with its current <see cref="FsNode.Size"/> set.</param>
    /// <returns>Null for a file that is new since the baseline, a smaller size for one that grew, a larger size for one that shrank, or the current size.</returns>
    private static long? BaselineOf(FsNode file)
    {
        int hash = 0;
        foreach (char character in file.Name)
        {
            hash = unchecked(hash * 31 + character);
        }

        double fraction = ((uint)hash % 100) / 100.0;
        if (file.Size >= LargeFile)
        {
            // A large file only ever grew, by up to half a percent: a log, a database, a game's data after a patch.
            return fraction < 0.10 ? file.Size - (long)Math.Round(file.Size * (0.001 + fraction * 0.04)) : file.Size;
        }

        if (fraction < 0.03)
        {
            return null;   // new since the baseline
        }

        if (fraction < 0.12)
        {
            return file.Size - (long)Math.Round(file.Size * (fraction - 0.02) * 0.8);   // grew, by 1 to 8 percent
        }

        if (fraction < 0.18)
        {
            return file.Size + (long)Math.Round(file.Size * (fraction - 0.11) * 0.7);   // shrank, by 1 to 5 percent
        }

        return file.Size;
    }
}
