using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;
using SpaceSharp.Views;

namespace SpaceSharp;

/// <summary>The side panel's notes: what the user has written down about folders and files. A note says in one word whether the
/// item is to keep, can go, or needs asking about, and in a sentence why. It is tied to the path, so it is there again after every
/// scan; the item is marked on the map, and deleting something marked Keep asks once more.</summary>
public partial class MainWindow
{
    private NoteBook? _noteBook;
    /// <summary>The tag the panel is filtered to; null shows every note.</summary>
    private NoteTag? _noteFilter;
    /// <summary>True while the panel shows the notes section, which it does only for a scan that has notes.</summary>
    private bool _notesShown;

    /// <summary>When the notes file was last written as of the last read or save here; a different time on disk means something
    /// else wrote it, which the Visual Studio Code extension does.</summary>
    private DateTime _notesStamp;

    /// <summary>The user's notes, read on first use and again whenever the file has changed on disk since, so a note written in
    /// Visual Studio Code is there and is not lost to the next save. The pretend PC has a few of its own, which are never written to disk.</summary>
    private NoteBook Notes
    {
        get
        {
            if (_mock)
            {
                return _noteBook ??= MockSystem.Notes();
            }
            DateTime stamp = NoteBook.StampOf(NoteBook.DefaultPath);
            if (_noteBook is null || stamp != _notesStamp)
            {
                _noteBook = NoteBook.Load(NoteBook.DefaultPath);
                _notesStamp = stamp;
            }

            return _noteBook;
        }
    }

    /// <summary>Shows the notes again when the file changed while the window was in the background: a note written in Visual Studio
    /// Code is on the panel and the map as soon as the window is back in front.</summary>
    private void ReloadNotesIfChanged()
    {
        if (!_mock && _noteBook is not null && NoteBook.StampOf(NoteBook.DefaultPath) != _notesStamp)
        {
            RefreshTopList();
        }
    }

    /// <summary>A tag's name.</summary>
    /// <param name="tag">The tag.</param>
    /// <returns>The localized word.</returns>
    private static string TagText(NoteTag tag) => tag switch
    {
        NoteTag.Keep => Strings.Get("Notes_Keep"),
        NoteTag.CanGo => Strings.Get("Notes_CanGo"),
        _ => Strings.Get("Notes_AskFirst")
    };

    /// <summary>Rebuilds the side panel's notes for the scan on screen: the hint, the filter by tag, a card per note and the button
    /// that writes a new one, and marks the noted items on the map. Before a scan, and for a scan with no notes, the whole section
    /// stays hidden and the drive list takes the panel. It keeps the name the panel's list had, since every place that refreshed that list refreshes this one.</summary>
    private void RefreshTopList()
    {
        TopList.Children.Clear();
        NoteFilters.Children.Clear();
        List<FolderNote> notes = _root is null ? [] : Notes.Under(_root.FullPath);
        // A scan with no notes has no notes section: the drives keep the panel, and the first note is written from the menu.
        _notesShown = notes.Count > 0;
        DriveResizeHandle.IsVisible = _notesShown;
        ListsTitle.IsVisible = _notesShown;
        NoteFilters.IsVisible = _notesShown;
        ListHint.IsVisible = _notesShown;
        TopListScroller.IsVisible = _notesShown;
        SizeDriveList();
        if (_root is null || !_notesShown)
        {
            _noteFilter = null;
            Treemap.SetNotes(new Dictionary<FsNode, NoteTag>());
            return;
        }

        FsNode root = _root;
        if (_noteFilter is { } filter && notes.All(note => note.Tag != filter))
        {
            // The last note of the tag the list was filtered to is gone.
            _noteFilter = null;
        }
        ListHint.Text = Strings.Format("Notes_Hint", DisplayName(root.FullPath));

        // The marks on the map: every note whose item this scan holds.
        var marks = new Dictionary<FsNode, NoteTag>();
        var found = new Dictionary<FolderNote, FsNode?>();
        foreach (FolderNote note in notes)
        {
            FsNode? node = NoteBook.Find(root, note.Path);
            found[note] = node;
            if (node is not null && !ReferenceEquals(node, root))
            {
                marks[node] = note.Tag;
            }
        }
        Treemap.SetNotes(marks);

        AddNoteFilter(null, Strings.Get("Notes_All"), notes.Count);
        foreach (NoteTag tag in new[] { NoteTag.Keep, NoteTag.CanGo, NoteTag.AskFirst })
        {
            int count = notes.Count(note => note.Tag == tag);
            if (count > 0)
            {
                AddNoteFilter(tag, TagText(tag), count);
            }
        }

        var addButton = new Button
        {
            Content = Icons.WithText("Add", Strings.Get("Notes_Add"), 14),
            Classes = { "tool" },
            Height = 32,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(6, 2, 6, 8)
        };
        addButton.Click += (_, _) => WriteNoteOnSelection();
        TopList.Children.Add(addButton);

        foreach (FolderNote note in notes.Where(note => _noteFilter is null || note.Tag == _noteFilter))
        {
            TopList.Children.Add(NoteCard(note, found[note]));
        }
    }

    /// <summary>Adds one button to the filter above the notes.</summary>
    /// <param name="tag">The tag the button filters to; null for all.</param>
    /// <param name="label">The button's word.</param>
    /// <param name="count">How many notes it stands for, shown after the word.</param>
    private void AddNoteFilter(NoteTag? tag, string label, int count)
    {
        var button = new Button
        {
            Content = label + " " + count.ToString("N0", CultureInfo.CurrentCulture),
            Classes = { "segment" },
            Height = 28,
            Margin = new Thickness(0, 0, 6, 6)
        };
        button.Classes.Set("active", _noteFilter == tag);
        button.Click += (_, _) =>
        {
            _noteFilter = tag;
            RefreshTopList();
        };
        NoteFilters.Children.Add(button);
    }

    /// <summary>One note: the item's name with its tag, the words, the item's size and when the note was written, and the buttons
    /// that change or remove it. A click on the card goes to the item on the map.</summary>
    /// <param name="note">The note.</param>
    /// <param name="node">The item in this scan; null when the scan does not hold it any more.</param>
    /// <returns>The card.</returns>
    private Border NoteCard(FolderNote note, FsNode? node)
    {
        var name = new TextBlock
        {
            Text = node is null ? System.IO.Path.GetFileName(NoteBook.Normalize(note.Path)) : DisplayName(node.FullPath),
            FontSize = FontSizes.Large,
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var tag = new TextBlock
        {
            Text = TagText(note.Tag).ToUpper(CultureInfo.CurrentCulture),
            FontSize = FontSizes.Caption,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(TreemapControl.NoteColor(note.Tag)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        };
        var head = new DockPanel();
        DockPanel.SetDock(tag, Dock.Right);
        head.Children.Add(tag);
        head.Children.Add(name);
        ToolTip.SetTip(head, note.Path);

        var lines = new StackPanel { Spacing = 5 };
        lines.Children.Add(head);
        if (note.Text.Length > 0)
        {
            lines.Children.Add(new TextBlock { Text = note.Text, FontSize = FontSizes.Body, TextWrapping = TextWrapping.Wrap });
        }

        string noted = note.NotedUtc.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture);
        string facts = node is null
            ? Strings.Get("Notes_NotHere")
            : Strings.Format("Notes_Noted", SizeFormatter.Format(node.SizeFor(Treemap.SizeMode)), noted);
        var foot = new DockPanel();
        var remove = new Button { Content = Strings.Get("Notes_Remove"), Classes = { "tool" }, Height = 24, FontSize = FontSizes.Small, Padding = new Thickness(8, 0), Margin = new Thickness(4, 0, 0, 0) };
        remove.Click += (_, _) => RemoveNote(note);
        var edit = new Button { Content = Strings.Get("Notes_Edit"), Classes = { "tool" }, Height = 24, FontSize = FontSizes.Small, Padding = new Thickness(8, 0) };
        edit.Click += (_, _) => EditNoteAsync(note.Path, node is null ? System.IO.Path.GetFileName(NoteBook.Normalize(note.Path)) : DisplayName(node.FullPath)).Detach();
        DockPanel.SetDock(remove, Dock.Right);
        DockPanel.SetDock(edit, Dock.Right);
        foot.Children.Add(remove);
        foot.Children.Add(edit);
        foot.Children.Add(new TextBlock { Text = facts, FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Classes = { "dim" } });
        lines.Children.Add(foot);

        var card = new Border { Padding = new Thickness(12, 10, 10, 10), Margin = new Thickness(6, 0, 6, 6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Child = lines };
        card.Bind(Border.BackgroundProperty, this.GetResourceObservable("Window"));
        card.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
        if (node is not null)
        {
            // The name goes to the item; the whole card would swallow the presses meant for its two buttons.
            ViewParts.Clickable(head, () => ShowOnMap(node));
        }

        return card;
    }

    /// <summary>Opens the editor for a note on the item selected on the map, or says to select one first.</summary>
    private void WriteNoteOnSelection()
    {
        if (Treemap.SelectedNode is not { IsReal: true } node)
        {
            StatusText.Text = Strings.Get("Notes_SelectFirst");
            return;
        }
        EditNoteAsync(node.FullPath, DisplayName(node.FullPath)).Detach();
    }

    /// <summary>Asks for a note's tag and words and saves it; the item's own note, when it has one, is what the editor opens with.</summary>
    /// <param name="path">The item's full path.</param>
    /// <param name="name">The item's name, for the editor's title.</param>
    private async Task EditNoteAsync(string path, string name)
    {
        FolderNote? existing = Notes.For(path);
        FsNode? node = _root is null ? null : NoteBook.Find(_root, path);
        string? size = null;
        string? share = null;
        if (node is not null && _root is not null)
        {
            long bytes = node.SizeFor(Treemap.SizeMode);
            long whole = _root.SizeFor(Treemap.SizeMode);
            size = SizeFormatter.Format(bytes);
            if (whole > 0 && !ReferenceEquals(node, _root))
            {
                share = Strings.Format("Menu_ShareOf", Percent((double)bytes / whole), DisplayName(_root.FullPath));
            }
        }

        var editor = new NoteEditor(name, path, size, share, existing);
        await editor.ShowModal(this);
        if (editor.Outcome == NoteEdit.Remove && existing is not null)
        {
            RemoveNote(existing);
            return;
        }
        if (editor.Outcome != NoteEdit.Save)
        {
            return;
        }
        Notes.Set(new FolderNote(path, editor.Chosen, editor.Words.Trim(), DateTime.UtcNow));
        SaveNotes();
        RefreshTopList();
    }

    /// <summary>Takes a note away.</summary>
    /// <param name="note">The note.</param>
    private void RemoveNote(FolderNote note)
    {
        Notes.Remove(note.Path);
        SaveNotes();
        RefreshTopList();
    }

    /// <summary>Writes the notes to disk; the pretend PC's are left in memory.</summary>
    private void SaveNotes()
    {
        if (!_mock && _noteBook is not null)
        {
            // The book in hand, not a fresh read: the change just made is in it.
            _noteBook.Save(NoteBook.DefaultPath);
            _notesStamp = NoteBook.StampOf(NoteBook.DefaultPath);
        }
    }

    /// <summary>Asks once more before something marked Keep is deleted: the item itself, a folder it is in, or something inside it.</summary>
    /// <param name="items">The items about to be deleted.</param>
    /// <returns>True to go on to the usual question; false when the user changed their mind.</returns>
    private async Task<bool> ConfirmKeepNotesAsync(IReadOnlyList<FsNode> items)
    {
        foreach (FsNode item in items)
        {
            if (Notes.Guarding(item.FullPath) is not { } note)
            {
                continue;
            }
            string noted = System.IO.Path.GetFileName(NoteBook.Normalize(note.Path));
            string message = note.Text.Length > 0
                ? Strings.Format("Notes_KeepAsk", noted.Length > 0 ? noted : note.Path, note.Text)
                : Strings.Format("Notes_KeepAskPlain", noted.Length > 0 ? noted : note.Path);
            if (!await Dialog.Confirm(this, Strings.Get("Notes_KeepTitle"), message, Strings.Get("Notes_DeleteAnyway"), Strings.Get("Dialog_Cancel"), danger: true))
            {
                return false;
            }
        }

        return true;
    }
}
