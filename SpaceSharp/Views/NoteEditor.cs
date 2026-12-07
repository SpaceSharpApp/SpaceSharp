using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Views;

/// <summary>How the note editor was closed.</summary>
internal enum NoteEdit
{
    Cancel, Save, Remove
}

/// <summary>The window a note is written in: the item with its size on top, the three tags as large choices that each say what they
/// do, the words under them, and the buttons. The badge and the chosen tag's frame take the tag's color, the one its mark has on the map.</summary>
internal sealed class NoteEditor : Window
{
    /// <summary>The most characters a note holds.</summary>
    private const int MostWords = 600;

    private readonly Dictionary<NoteTag, (Border Frame, Border Tint, Ellipse Dot)> _choices = new();
    private readonly Border _badgeTint = new() { CornerRadius = new CornerRadius(8), Opacity = 0.18 };
    private readonly Icon _badgeIcon;
    private readonly TextBox _words;
    private readonly TextBlock _count = new() { FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 0, 0, 0), Classes = { "dim" } };

    /// <summary>What the user did; Cancel until a button says otherwise.</summary>
    public NoteEdit Outcome { get; private set; } = NoteEdit.Cancel;

    /// <summary>The chosen tag.</summary>
    public NoteTag Chosen { get; private set; }

    /// <summary>The words as they stand in the box.</summary>
    public string Words => _words.Text ?? string.Empty;

    /// <summary>Builds the editor for one item.</summary>
    /// <param name="name">The item's name, the heading.</param>
    /// <param name="path">The item's full path, shown whole under the heading.</param>
    /// <param name="size">The item's size as text; null when the scan does not hold the item.</param>
    /// <param name="share">The item's share of the scan as text, such as "4.7% of C:"; null for none.</param>
    /// <param name="existing">The note the item has; null for a new one, which starts on Keep and has no Remove button.</param>
    public NoteEditor(string name, string path, string? size, string? share, FolderNote? existing)
    {
        Title = Strings.Format("Notes_EditTitle", name);
        Width = 580;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        TitleBarTheme.Attach(this);
        Chosen = existing?.Tag ?? NoteTag.Keep;

        _badgeIcon = Icons.Make("Notes", 22);
        _badgeIcon.HorizontalAlignment = HorizontalAlignment.Center;
        _badgeIcon.VerticalAlignment = VerticalAlignment.Center;
        _words = new TextBox
        {
            Text = existing?.Text ?? string.Empty,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 96,
            MaxLength = MostWords,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            PlaceholderText = Strings.Get("Notes_Placeholder")
        };
        _words.TextChanged += (_, _) => ShowCount();

        var all = new StackPanel();
        all.Children.Add(BuildHead(name, size, share));
        all.Children.Add(new TextBlock { Text = path, FontSize = FontSizes.Small, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(24, 10, 24, 16), Classes = { "dim" } });
        all.Children.Add(Line());
        all.Children.Add(BuildBody());
        all.Children.Add(Line());
        all.Children.Add(BuildButtons(existing is not null));
        Content = all;

        ShowTag();
        ShowCount();
        Opened += (_, _) =>
        {
            _words.Focus();
            _words.CaretIndex = Words.Length;
        };
    }

    /// <summary>The top row: the badge, the item's name, and its size with its share of the scan.</summary>
    /// <param name="name">The item's name.</param>
    /// <param name="size">The size as text; null leaves the right side out.</param>
    /// <param name="share">The share as text; null for none.</param>
    /// <returns>The row.</returns>
    private Grid BuildHead(string name, string? size, string? share)
    {
        var badge = new Grid { Width = 44, Height = 44, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 14, 0) };
        badge.Children.Add(_badgeTint);
        badge.Children.Add(_badgeIcon);

        var title = new TextBlock { Text = name, FontSize = FontSizes.Title, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(24, 20, 24, 0) };
        head.Children.Add(badge);
        Grid.SetColumn(title, 1);
        head.Children.Add(title);
        if (size is not null)
        {
            var facts = new StackPanel { Spacing = 3, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            facts.Children.Add(new TextBlock { Text = size, FontSize = FontSizes.Title, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Right });
            if (share is not null)
            {
                facts.Children.Add(new TextBlock { Text = share, FontSize = FontSizes.Small, HorizontalAlignment = HorizontalAlignment.Right, Classes = { "dim" } });
            }
            Grid.SetColumn(facts, 2);
            head.Children.Add(facts);
        }
        return head;
    }

    /// <summary>The middle: the three tags side by side, then the box for the words with its count.</summary>
    /// <returns>The panel.</returns>
    private StackPanel BuildBody()
    {
        var tags = new Grid { ColumnDefinitions = new ColumnDefinitions("*,10,*,10,*") };
        int column = 0;
        foreach (NoteTag tag in new[] { NoteTag.Keep, NoteTag.CanGo, NoteTag.AskFirst })
        {
            Border choice = BuildChoice(tag);
            Grid.SetColumn(choice, column);
            tags.Children.Add(choice);
            column += 2;
        }

        var foot = new DockPanel();
        DockPanel.SetDock(_count, Dock.Right);
        foot.Children.Add(_count);
        foot.Children.Add(new TextBlock { Text = Strings.Get("Notes_Where"), FontSize = FontSizes.Small, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } });

        var body = new StackPanel { Spacing = 12, Margin = new Thickness(24, 16, 24, 18) };
        body.Children.Add(Caption("Notes_What"));
        body.Children.Add(tags);
        body.Children.Add(Caption("Notes_Why"));
        body.Children.Add(_words);
        body.Children.Add(foot);
        return body;
    }

    /// <summary>One tag as a choice: a ring that fills when chosen, the tag's name in its color, and a line on what the tag does.</summary>
    /// <param name="tag">The tag.</param>
    /// <returns>The framed choice; the frame takes the tag's color while it is the chosen one.</returns>
    private Border BuildChoice(NoteTag tag)
    {
        var color = new SolidColorBrush(TreemapControl.NoteColor(tag));
        var ring = new Ellipse { Width = 16, Height = 16, Stroke = color, StrokeThickness = 2 };
        var dot = new Ellipse { Width = 8, Height = 8, Fill = color };
        var mark = new Grid { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        mark.Children.Add(ring);
        mark.Children.Add(dot);

        var name = new StackPanel { Orientation = Orientation.Horizontal };
        name.Children.Add(mark);
        name.Children.Add(new TextBlock { Text = Label(tag), FontSize = FontSizes.Subheading, FontWeight = FontWeight.Bold, Foreground = color, VerticalAlignment = VerticalAlignment.Center });

        var lines = new StackPanel { Spacing = 6 };
        lines.Children.Add(name);
        lines.Children.Add(new TextBlock { Text = What(tag), FontSize = FontSizes.Small, TextWrapping = TextWrapping.Wrap, LineHeight = 17, Classes = { "dim" } });

        var button = new Button
        {
            Content = lines,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 10),
            CornerRadius = new CornerRadius(6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Top
        };
        button.Click += (_, _) =>
        {
            Chosen = tag;
            ShowTag();
        };

        var tint = new Border { CornerRadius = new CornerRadius(6), Background = color, Opacity = 0 };
        var layers = new Grid();
        layers.Children.Add(tint);
        layers.Children.Add(button);
        // The frame is two wide either way, so choosing a tag does not move anything.
        var frame = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(2), Child = layers };
        _choices[tag] = (frame, tint, dot);
        return frame;
    }

    /// <summary>The bottom row: Remove on the left for a note that exists, Cancel and Save on the right.</summary>
    /// <param name="canRemove">True adds the Remove button.</param>
    /// <returns>The row.</returns>
    private DockPanel BuildButtons(bool canRemove)
    {
        var row = new DockPanel { Margin = new Thickness(24, 14, 24, 16), LastChildFill = false };
        var save = new Button { Content = Strings.Get("Notes_Save"), Classes = { "primary" }, IsDefault = true, MinWidth = 96 };
        save.Click += (_, _) => CloseWith(NoteEdit.Save);
        var cancel = new Button { Content = Strings.Get("Main_Cancel"), Classes = { "tool" }, IsCancel = true, MinWidth = 88, Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => CloseWith(NoteEdit.Cancel);
        DockPanel.SetDock(save, Dock.Right);
        DockPanel.SetDock(cancel, Dock.Right);
        row.Children.Add(save);
        row.Children.Add(cancel);
        if (canRemove)
        {
            var remove = new Button { Content = Icons.WithText("Delete", Strings.Get("Notes_RemoveNote"), 14), Classes = { "tool" } };
            remove.Click += (_, _) => CloseWith(NoteEdit.Remove);
            DockPanel.SetDock(remove, Dock.Left);
            row.Children.Add(remove);
        }
        return row;
    }

    /// <summary>Closes the window with an outcome.</summary>
    /// <param name="outcome">What the user chose.</param>
    private void CloseWith(NoteEdit outcome)
    {
        Outcome = outcome;
        Close();
    }

    /// <summary>Lights the chosen tag's frame, ring and tint, dims the others, and gives the badge the tag's color.</summary>
    private void ShowTag()
    {
        foreach ((NoteTag tag, (Border frame, Border tint, Ellipse dot)) in _choices)
        {
            bool chosen = tag == Chosen;
            dot.IsVisible = chosen;
            tint.Opacity = chosen ? 0.1 : 0;
            if (chosen)
            {
                frame.BorderBrush = new SolidColorBrush(TreemapControl.NoteColor(tag));
            }
            else
            {
                frame.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
            }
        }
        var color = new SolidColorBrush(TreemapControl.NoteColor(Chosen));
        _badgeTint.Background = color;
        _badgeIcon.Foreground = color;
    }

    /// <summary>Writes how many of the allowed characters are used.</summary>
    private void ShowCount()
    {
        _count.Text = Strings.Format("Notes_Count", Words.Length.ToString("N0", CultureInfo.CurrentCulture), MostWords.ToString("N0", CultureInfo.CurrentCulture));
    }

    /// <summary>A small heading in capitals over a part of the editor.</summary>
    /// <param name="key">The heading's string key.</param>
    /// <returns>The heading.</returns>
    private static TextBlock Caption(string key) => new()
    {
        Text = Strings.Get(key).ToUpper(CultureInfo.CurrentCulture),
        FontSize = FontSizes.Caption,
        FontWeight = FontWeight.SemiBold,
        LetterSpacing = 0.6,
        Classes = { "dim" }
    };

    /// <summary>A thin line across the window between its parts.</summary>
    /// <returns>The line.</returns>
    private Border Line()
    {
        var line = new Border { Height = 1 };
        line.Bind(Border.BackgroundProperty, this.GetResourceObservable("Stroke"));
        return line;
    }

    /// <summary>A tag's name.</summary>
    /// <param name="tag">The tag.</param>
    /// <returns>The localized word.</returns>
    private static string Label(NoteTag tag) => tag switch
    {
        NoteTag.Keep => Strings.Get("Notes_Keep"),
        NoteTag.CanGo => Strings.Get("Notes_CanGo"),
        _ => Strings.Get("Notes_AskFirst")
    };

    /// <summary>What a tag does, in one line.</summary>
    /// <param name="tag">The tag.</param>
    /// <returns>The localized line.</returns>
    private static string What(NoteTag tag) => tag switch
    {
        NoteTag.Keep => Strings.Get("Notes_KeepWhat"),
        NoteTag.CanGo => Strings.Get("Notes_CanGoWhat"),
        _ => Strings.Get("Notes_AskFirstWhat")
    };
}
