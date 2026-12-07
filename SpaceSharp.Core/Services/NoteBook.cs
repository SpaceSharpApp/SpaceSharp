using System.Globalization;
using System.Text;
using SpaceSharp.Models;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>What a note says about its folder or file, in one word.</summary>
public enum NoteTag
{
    /// <summary>Not to be deleted; deleting asks once more.</summary>
    Keep,
    /// <summary>Can be deleted when room is needed.</summary>
    CanGo,
    /// <summary>Someone has to be asked before it is touched.</summary>
    AskFirst
}

/// <summary>A note the user wrote on a folder or file.</summary>
/// <param name="Path">The item's full path, as scanned.</param>
/// <param name="Tag">What the note says in one word.</param>
/// <param name="Text">The note itself; may be empty.</param>
/// <param name="NotedUtc">When the note was written or last changed.</param>
public sealed record FolderNote(string Path, NoteTag Tag, string Text, DateTime NotedUtc);

/// <summary>The user's notes on folders and files: what they know about a drive that a scan cannot. A note is tied to a path, not
/// to a scan, so it comes back with every scan of the same place and outlives the scans themselves. The notes are kept as one line
/// each in a text file beside the settings.</summary>
public sealed class NoteBook
{
    private readonly List<FolderNote> _notes = new();

    /// <summary>Where the notes are kept: beside the settings, since they are the user's own words and not a cache.</summary>
    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.Name, "notes.txt");

    /// <summary>Every note, in the order they were written.</summary>
    public IReadOnlyList<FolderNote> All => _notes;

    /// <summary>A path without the separator at its end, except for a drive root, so two spellings of one folder compare equal.</summary>
    /// <param name="path">Any path.</param>
    /// <returns>The path to compare with.</returns>
    public static string Normalize(string path)
    {
        string trimmed = path.Trim();
        while (trimmed.Length > 3 && (trimmed.EndsWith('\\') || trimmed.EndsWith('/')))
        {
            trimmed = trimmed[..^1];
        }

        return trimmed;
    }

    /// <summary>Whether an item lies inside a folder, at any depth.</summary>
    /// <param name="path">The item's path.</param>
    /// <param name="folder">The folder's path.</param>
    /// <returns>True when the item is below the folder; false for the folder itself.</returns>
    public static bool IsInside(string path, string folder)
    {
        string inner = Normalize(path);
        string outer = Normalize(folder);
        if (inner.Length <= outer.Length || !inner.StartsWith(outer, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // "C:\Users2" is not inside "C:\Users": the next character has to be a separator, unless the folder is a root that ends in one.
        return outer.EndsWith('\\') || outer.EndsWith('/') || inner[outer.Length] is '\\' or '/';
    }

    /// <summary>The note on an item.</summary>
    /// <param name="path">The item's full path; letter case and a trailing separator do not matter.</param>
    /// <returns>The note, or null when there is none.</returns>
    public FolderNote? For(string path)
    {
        string wanted = Normalize(path);
        return _notes.FirstOrDefault(note => string.Equals(Normalize(note.Path), wanted, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Writes a note, in place of the one the item already had.</summary>
    /// <param name="note">The note.</param>
    public void Set(FolderNote note)
    {
        Remove(note.Path);
        _notes.Add(note with { Path = Normalize(note.Path), Text = note.Text.Trim() });
    }

    /// <summary>Takes the note off an item.</summary>
    /// <param name="path">The item's full path.</param>
    /// <returns>True when there was a note to remove.</returns>
    public bool Remove(string path)
    {
        string wanted = Normalize(path);
        return _notes.RemoveAll(note => string.Equals(Normalize(note.Path), wanted, StringComparison.OrdinalIgnoreCase)) > 0;
    }

    /// <summary>The notes that belong to a scan: on its root or on anything inside it.</summary>
    /// <param name="rootPath">The scanned drive root or folder.</param>
    /// <returns>The notes, newest first.</returns>
    public List<FolderNote> Under(string rootPath) => _notes
        .Where(note => IsInside(note.Path, rootPath) || string.Equals(Normalize(note.Path), Normalize(rootPath), StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(note => note.NotedUtc)
        .ToList();

    /// <summary>The Keep note that stands in the way of deleting an item: on the item itself, on a folder it is in, or on
    /// something inside it.</summary>
    /// <param name="path">The path of the item about to be deleted.</param>
    /// <returns>The nearest such note, the item's own first; null when deleting it touches nothing marked Keep.</returns>
    public FolderNote? Guarding(string path)
    {
        var keeps = _notes.Where(note => note.Tag == NoteTag.Keep).ToList();
        string wanted = Normalize(path);

        return keeps.FirstOrDefault(note => string.Equals(Normalize(note.Path), wanted, StringComparison.OrdinalIgnoreCase))
            ?? keeps.Where(note => IsInside(path, note.Path)).OrderByDescending(note => note.Path.Length).FirstOrDefault()
            ?? keeps.FirstOrDefault(note => IsInside(note.Path, path));
    }

    /// <summary>Finds the item a note is on in a scan.</summary>
    /// <param name="root">The scan root.</param>
    /// <param name="path">The noted path.</param>
    /// <returns>The node, or null when the scan does not hold it: it was deleted, renamed, or is on another drive.</returns>
    public static FsNode? Find(FsNode root, string path)
    {
        string wanted = Normalize(path);
        string rootPath = Normalize(root.FullPath);
        if (string.Equals(wanted, rootPath, StringComparison.OrdinalIgnoreCase))
        {
            return root;
        }
        if (!IsInside(wanted, rootPath))
        {
            return null;
        }

        FsNode current = root;
        string rest = wanted[rootPath.Length..];
        foreach (string name in rest.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries))
        {
            FsNode? next = current.Children.FirstOrDefault(child => child.IsReal && string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase));
            if (next is null)
            {
                return null;
            }
            current = next;
        }

        return current;
    }

    /// <summary>Writes a note as one line: the time in ticks, the tag, the path and the text, separated by tabs. Tabs, line breaks
    /// and backslashes in the path and the text are escaped, so a note of several lines is still one line.</summary>
    /// <param name="note">The note.</param>
    /// <returns>The line.</returns>
    public static string Line(FolderNote note) => string.Join(
        '\t', note.NotedUtc.Ticks.ToString(CultureInfo.InvariantCulture), note.Tag.ToString(), Escape(note.Path), Escape(note.Text));

    /// <summary>Reads the notes from their lines; a line that cannot be read is skipped.</summary>
    /// <param name="lines">The file's lines.</param>
    /// <returns>The notes.</returns>
    public static NoteBook Parse(IEnumerable<string> lines)
    {
        var book = new NoteBook();
        foreach (string line in lines)
        {
            string[] parts = line.Split('\t');
            if (parts.Length >= 3
                && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks)
                && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks
                && Enum.TryParse(parts[1], out NoteTag tag) && Enum.IsDefined(tag)
                && Unescape(parts[2]).Trim().Length > 0)
            {
                book.Set(new FolderNote(Unescape(parts[2]), tag, parts.Length > 3 ? Unescape(parts[3]) : string.Empty, new DateTime(ticks, DateTimeKind.Utc)));
            }
        }

        return book;
    }

    /// <summary>When the notes file was last written, so a reader can tell that something else has changed it since: the Visual
    /// Studio Code extension writes notes to the same file.</summary>
    /// <param name="path">The notes file.</param>
    /// <returns>The file's last write time in UTC; <see cref="DateTime.MinValue"/> when there is no file or it cannot be asked.</returns>
    public static DateTime StampOf(string path)
    {
        try
        {
            return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            return DateTime.MinValue;
        }
    }

    /// <summary>Reads the notes from a file.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The notes; none when the file is missing or cannot be read.</returns>
    public static NoteBook Load(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadLines(path)) : new NoteBook();
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            return new NoteBook();
        }
    }

    /// <summary>Writes the notes to a file, through a temporary file so a crash mid-write leaves the old notes intact.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True when the notes were written.</returns>
    public bool Save(string path)
    {
        try
        {
            if (System.IO.Path.GetDirectoryName(path) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }
            string temp = path + ".tmp";
            File.WriteAllLines(temp, _notes.Select(Line));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            return false;
        }
    }

    /// <summary>Makes a text safe to put between tabs on one line.</summary>
    /// <param name="text">Any text.</param>
    /// <returns>The text with backslashes, tabs and line breaks escaped.</returns>
    private static string Escape(string text) => text
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("\t", "\\t", StringComparison.Ordinal)
        .Replace("\r\n", "\\n", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal)
        .Replace("\r", "\\n", StringComparison.Ordinal);

    /// <summary>Turns an escaped text back.</summary>
    /// <param name="text">A text as <see cref="Escape"/> wrote it.</param>
    /// <returns>The original text, with line breaks as "\n".</returns>
    private static string Unescape(string text)
    {
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\' || i == text.Length - 1)
            {
                result.Append(text[i]);
                continue;
            }
            i++;
            result.Append(text[i] switch
            {
                't' => '\t',
                'n' => '\n',
                _ => text[i]
            });
        }

        return result.ToString();
    }
}
