using SpaceSharp.Models;

namespace SpaceSharp.Services;

/// <summary>The parts of a drive report that can be left out. The opening page with the answer is always there.</summary>
[Flags]
public enum ReportSections
{
    /// <summary>The opening page only.</summary>
    None = 0,
    /// <summary>The map and the largest items directly under the root.</summary>
    Items = 1,
    /// <summary>File types and extensions.</summary>
    Types = 2,
    /// <summary>When the files were last changed.</summary>
    Ages = 4,
    /// <summary>The largest files.</summary>
    LargestFiles = 8,
    /// <summary>The places that are usually safe to clear.</summary>
    Cleanup = 16,
    /// <summary>What changed since the compared scan; empty without one.</summary>
    Changes = 32,
    /// <summary>The user's notes on the scanned place.</summary>
    Notes = 64,
    /// <summary>Every section.</summary>
    All = Items | Types | Ages | LargestFiles | Cleanup | Changes | Notes
}

/// <summary>The paper a report is laid out for.</summary>
public enum ReportPaper
{
    /// <summary>210 x 297 mm.</summary>
    A4,
    /// <summary>8.5 x 11 inches.</summary>
    Letter
}

/// <summary>What the user chose for a report.</summary>
/// <param name="Cover">True puts the dark cover page first.</param>
/// <param name="Paper">The paper size.</param>
/// <param name="Sections">The sections to include.</param>
public sealed record ReportOptions(bool Cover, ReportPaper Paper, ReportSections Sections)
{
    /// <summary>The cover, A4 and every section.</summary>
    public static readonly ReportOptions Default = new(true, ReportPaper.A4, ReportSections.All);
}

/// <summary>The drive a scanned place is on, as the operating system reports it.</summary>
/// <param name="Label">The volume label; null or empty when the drive has none.</param>
/// <param name="Total">The capacity in bytes.</param>
/// <param name="Free">The free bytes now.</param>
/// <param name="Format">The file system name, such as "NTFS"; may be empty.</param>
public sealed record ReportDrive(string? Label, long Total, long Free, string Format);

/// <summary>Everything a report is built from.</summary>
/// <param name="Root">The scan root.</param>
/// <param name="Measure">File size or size on disk, for every byte figure.</param>
/// <param name="ScannedUtc">When the scan finished, UTC.</param>
/// <param name="NowUtc">The moment ages are measured from, UTC.</param>
/// <param name="Method">The scan's method or its whole signature: one that starts with "MFT" is a file-table scan, anything else reads as a folder walk.</param>
/// <param name="Drive">The drive's capacity and free space; null for a place whose drive cannot be read.</param>
/// <param name="Comparison">The comparison with an older scan; null without one.</param>
/// <param name="ComparedUtc">When the older scan was made, UTC; null without one.</param>
/// <param name="Notes">The user's notes on the root or anything inside it, in the order they are to be listed.</param>
public sealed record ReportSource(
    FsNode Root,
    SizeMeasure Measure,
    DateTime ScannedUtc,
    DateTime NowUtc,
    string Method,
    ReportDrive? Drive,
    ScanComparison? Comparison,
    DateTime? ComparedUtc,
    IReadOnlyList<FolderNote> Notes);

/// <summary>One of the large figures on the opening page.</summary>
/// <param name="Value">The figure, already formatted.</param>
/// <param name="Label">What it counts, in lower case.</param>
public sealed record ReportFigure(string Value, string Label);

/// <summary>One line of a breakdown: a folder, a file type, an extension or an age class.</summary>
/// <param name="Name">What the line is about.</param>
/// <param name="Bytes">Its bytes in the report's measure.</param>
/// <param name="Share">Its part of the scan, 0 to 1.</param>
/// <param name="Files">How many files it holds.</param>
public sealed record ReportRow(string Name, long Bytes, double Share, int Files);

/// <summary>One box of the report's map.</summary>
/// <param name="Name">The folder or file name, or "12 more" for the small items folded together.</param>
/// <param name="Bytes">Its bytes in the report's measure.</param>
/// <param name="Children">The boxes drawn inside it; empty for a file, a folded box and a folder too small to open.</param>
public sealed record ReportMapItem(string Name, long Bytes, IReadOnlyList<ReportMapItem> Children);

/// <summary>One of the largest files.</summary>
/// <param name="Name">The file name.</param>
/// <param name="Folder">The folder it is in, below the scan root; empty for a file directly in the root.</param>
/// <param name="Bytes">Its bytes in the report's measure.</param>
/// <param name="Modified">When it was last written, local time; null when unknown.</param>
public sealed record ReportFile(string Name, string Folder, long Bytes, DateTime? Modified);

/// <summary>How far a cleanup line can be acted on.</summary>
public enum ReportCleanupKind
{
    /// <summary>Usually safe to clear; counted in the total.</summary>
    Clearable,
    /// <summary>The user's own files that are worth a look; not counted.</summary>
    Review,
    /// <summary>Managed by Windows; listed so the space is explained, not counted.</summary>
    Managed
}

/// <summary>One place that takes space without being something the user made.</summary>
/// <param name="Title">What it is.</param>
/// <param name="Why">One sentence on why it is there and what clearing it means.</param>
/// <param name="Bytes">Its bytes in the report's measure.</param>
/// <param name="Kind">Whether it counts toward the clearable total.</param>
public sealed record ReportCleanup(string Title, string Why, long Bytes, ReportCleanupKind Kind);

/// <summary>One thing that explains part of the change since the compared scan.</summary>
/// <param name="Path">The folder or file, below the scan root.</param>
/// <param name="Detail">What happened in it, such as "14 new files".</param>
/// <param name="Change">The change in bytes; negative for what shrank or went away.</param>
public sealed record ReportChange(string Path, string Detail, long Change);

/// <summary>The change since the compared scan.</summary>
/// <param name="Compared">When the older scan was made, local time.</param>
/// <param name="Grew">Everything that grew, in bytes.</param>
/// <param name="Shrank">Everything that shrank or went away, in bytes, as a positive number.</param>
/// <param name="Rows">What grew most, then what shrank most.</param>
public sealed record ReportChanges(DateTime Compared, long Grew, long Shrank, IReadOnlyList<ReportChange> Rows)
{
    /// <summary>Grew minus shrank; negative when the scan got smaller.</summary>
    public long Net => Grew - Shrank;
}

/// <summary>One of the user's notes.</summary>
/// <param name="Tag">"Keep", "Can go" or "Ask first".</param>
/// <param name="Path">The item the note is on, below the scan root; the root's own path for a note on the root.</param>
/// <param name="Text">The user's words; may be empty.</param>
/// <param name="Bytes">The item's bytes in this scan; null when the scan no longer has it.</param>
public sealed record ReportNote(string Tag, string Path, string Text, long? Bytes);

/// <summary>A drive report as plain facts and English text, ready to be laid out. Built by <see cref="DriveReportBuilder"/>.</summary>
public sealed class DriveReport
{
    /// <summary>What the report is about: "Local Disk (C:)" for a drive, the folder's name for a folder.</summary>
    public required string Title { get; init; }
    /// <summary>True when the scanned place is a whole drive, false for a folder.</summary>
    public bool IsDrive { get; init; }
    /// <summary>What the document calls itself: "Drive report" or "Folder report".</summary>
    public string Kind => IsDrive ? "Drive report" : "Folder report";
    /// <summary>The scanned path in full.</summary>
    public required string RootPath { get; init; }
    /// <summary>When the scan finished, local time.</summary>
    public required DateTime Scanned { get; init; }
    /// <summary>How the scan was made: "file table" or "folder walk".</summary>
    public required string Method { get; init; }
    /// <summary>The app version that wrote the report.</summary>
    public required string AppVersion { get; init; }
    /// <summary>What the scan holds, free space left out.</summary>
    public required long Bytes { get; init; }
    /// <summary>How many files the scan has.</summary>
    public required int Files { get; init; }
    /// <summary>How many folders the scan has, the root not counted.</summary>
    public required int Folders { get; init; }
    /// <summary>The drive's capacity; null for a folder scan or an unreadable drive.</summary>
    public long? DriveTotal { get; init; }
    /// <summary>The drive's free bytes; null when <see cref="DriveTotal"/> is.</summary>
    public long? DriveFree { get; init; }
    /// <summary>The file system and nothing else, such as "NTFS"; empty when unknown.</summary>
    public string FileSystem { get; init; } = string.Empty;
    /// <summary>True when part of the scanned place could not be read.</summary>
    public bool Unreadable { get; init; }
    /// <summary>The one sentence the report opens with.</summary>
    public required string Headline { get; init; }
    /// <summary>The few sentences under the headline.</summary>
    public required string Lead { get; init; }
    /// <summary>The large figures on the opening page, at most four.</summary>
    public IReadOnlyList<ReportFigure> Figures { get; init; } = Array.Empty<ReportFigure>();
    /// <summary>The map's boxes: the largest items directly under the root, each with its own largest items.</summary>
    public IReadOnlyList<ReportMapItem> Map { get; init; } = Array.Empty<ReportMapItem>();
    /// <summary>The largest items directly under the root, largest first, the small ones folded into a last line.</summary>
    public IReadOnlyList<ReportRow> Items { get; init; } = Array.Empty<ReportRow>();
    /// <summary>The file types, largest first.</summary>
    public IReadOnlyList<ReportRow> Types { get; init; } = Array.Empty<ReportRow>();
    /// <summary>The largest extensions, largest first.</summary>
    public IReadOnlyList<ReportRow> Extensions { get; init; } = Array.Empty<ReportRow>();
    /// <summary>The seven age classes, youngest first.</summary>
    public IReadOnlyList<ReportRow> Ages { get; init; } = Array.Empty<ReportRow>();
    /// <summary>The largest files, largest first.</summary>
    public IReadOnlyList<ReportFile> LargestFiles { get; init; } = Array.Empty<ReportFile>();
    /// <summary>The cleanup lines: the ones counted as clearable first, then the ones that are only explained, each group largest first.</summary>
    public IReadOnlyList<ReportCleanup> Cleanup { get; init; } = Array.Empty<ReportCleanup>();
    /// <summary>The sum of the cleanup lines that are usually safe to clear.</summary>
    public long ClearableBytes { get; init; }
    /// <summary>The change since the compared scan; null without one.</summary>
    public ReportChanges? Changes { get; init; }
    /// <summary>The user's notes, at most <see cref="DriveReportBuilder.MostNotes"/>.</summary>
    public IReadOnlyList<ReportNote> Notes { get; init; } = Array.Empty<ReportNote>();
    /// <summary>How many notes were left out because the list is capped.</summary>
    public int NotesLeftOut { get; init; }

    /// <summary>The used part of the drive, 0 to 1; null without a drive.</summary>
    public double? FullShare => DriveTotal is > 0 && DriveFree is { } free ? Math.Clamp(1 - (double)free / DriveTotal.Value, 0, 1) : null;

    /// <summary>The used part of the drive once everything clearable is gone, 0 to 1; null without a drive.</summary>
    public double? FullShareAfterClearing =>
        DriveTotal is > 0 && DriveFree is { } free ? Math.Clamp(1 - (double)(free + ClearableBytes) / DriveTotal.Value, 0, 1) : null;
}
