using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>The Achievements window as a journal: what was unlocked down a dated line, newest first, beside a panel of the ones still
/// out there, drawn as a small map: a frame for each kind of achievement and a box for each locked one, the larger the more it
/// asks for. A click on a box turns it amber and shows its hint under the map; a second click puts it back.</summary>
public sealed class AchievementsWindow : Window
{
    /// <summary>The map's width; with the window's width this leaves the journal room for its lines.</summary>
    private const double MapWidth = 548;
    /// <summary>The window's left and right margin, and the padding of the panel around the map.</summary>
    private const double SidePadding = 24, PanelPadding = 16;
    /// <summary>What a box takes beside its name: its padding on both sides, the lock and the gap after it.</summary>
    private const double BoxChrome = 9 + 9 + 12 + 7;

    /// <summary>The text on a box, which is fixed with the box colors of the theme: light on the dark themes' boxes, dark on the light theme's.</summary>
    private readonly IBrush _boxInk = new SolidColorBrush(App.IsDark ? Color.Parse("#E6EDF3") : Color.Parse("#1F2328"));

    private readonly Border _peekMark = new() { Width = 12, Height = 12, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 4, 10, 0), VerticalAlignment = VerticalAlignment.Top, IsVisible = false };
    private readonly TextBlock _peekName = new() { FontSize = FontSizes.Emphasis, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, IsVisible = false };
    private readonly TextBlock _peekText = new() { FontSize = FontSizes.Body, LineHeight = 17, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } };
    private readonly Dictionary<Achievement, Border> _boxes = new();
    private readonly string _restingHint;
    private Achievement? _peeked;

    /// <summary>Builds the window from the achievement store as it is now.</summary>
    public AchievementsWindow()
    {
        Title = Strings.Get("Ach_Title");
        TitleBarTheme.Attach(this);
        Width = 1040;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        Achievements store = Achievements.Current;
        Achievement[] all = Enum.GetValues<Achievement>();
        List<(Achievement Achievement, DateTime Utc)> unlocked = all
            .Where(store.IsUnlocked)
            .Select(achievement => (achievement, store.UnlockedAt.TryGetValue(achievement, out DateTime when) ? when : DateTime.MinValue))
            .OrderByDescending(entry => entry.Item2)
            .ToList();
        // Collector goes last: it is the one the others lead to.
        var locked = all.Where(achievement => !store.IsUnlocked(achievement)).OrderBy(achievement => achievement == Achievement.Collector).ToList();
        _restingHint = locked.Count > 0
            ? Strings.Format("Ach_StillOutHint", MainWindow.AchievementName(Achievement.Collector), Strings.Get("Theme_GoldName"))
            : Strings.Get("Ach_AllFound");
        _peekText.Text = _restingHint;

        var closeButton = new Button { Content = Strings.Get("Main_Close"), Classes = { "primary" }, IsDefault = true, IsCancel = true, MinWidth = 88, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        closeButton.Click += (_, _) => Close();

        StackPanel journal = Journal(unlocked, all.Length);
        Border stillOut = StillOut(locked);
        if (unlocked.Count == 0)
        {
            // With nothing unlocked there is no journal to show, so the window is one column as wide as the map: the count over the map.
            Width = MapWidth + 2 * (PanelPadding + SidePadding) + 2;
            journal.Margin = new Thickness(0, 0, 0, 16);
            Content = new StackPanel { Margin = new Thickness(SidePadding, 20, SidePadding, 16), Children = { journal, stillOut, closeButton } };
            return;
        }

        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 24 };   // the panel is as wide as its map
        columns.Children.Add(journal);
        Grid.SetColumn(stillOut, 1);
        columns.Children.Add(stillOut);
        Content = new StackPanel { Margin = new Thickness(SidePadding, 20, SidePadding, 16), Children = { columns, closeButton } };
    }

    /// <summary>The left column: the count, the intro line, and one dated entry per unlocked achievement.</summary>
    /// <param name="unlocked">The unlocked achievements with when each was earned, newest first.</param>
    /// <param name="total">How many achievements there are in all.</param>
    /// <returns>The column.</returns>
    private StackPanel Journal(List<(Achievement Achievement, DateTime Utc)> unlocked, int total)
    {
        var header = new DockPanel();
        if (unlocked.Count > 1)
        {
            var order = new TextBlock { Text = Strings.Get("Ach_NewestFirst"), FontSize = FontSizes.Body, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 0, 2), Classes = { "dim" } };
            DockPanel.SetDock(order, Dock.Right);
            header.Children.Add(order);
        }
        header.Children.Add(new TextBlock { Text = Strings.Format("Ach_Count", unlocked.Count, total), FontSize = FontSizes.Display, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });

        var intro = new TextBlock { Text = Strings.Get("Ach_Intro"), FontSize = FontSizes.Body, LineHeight = 17, Margin = new Thickness(0, 4, 0, 14), TextWrapping = TextWrapping.Wrap, Classes = { "dim" } };
        var column = new StackPanel { Children = { header, intro } };
        if (unlocked.Count == 0)
        {
            column.Children.Add(new TextBlock { Text = Strings.Get("Ach_NoneYet"), FontSize = FontSizes.Emphasis, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } });
            return column;
        }

        // One shared date column, so the line runs straight whatever the longest date is in this language.
        var entries = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };   // clear of the scrollbar
        Grid.SetIsSharedSizeScope(entries, true);
        for (int i = 0; i < unlocked.Count; i++)
        {
            entries.Children.Add(Entry(unlocked[i].Achievement, unlocked[i].Utc, last: i == unlocked.Count - 1));
        }
        column.Children.Add(new ScrollViewer
        {
            Content = entries,
            MaxHeight = 540,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            AllowAutoHide = true
        });
        return column;
    }

    /// <summary>One journal entry: the date, a marker on the line, and the name over what earned it.</summary>
    /// <param name="achievement">The unlocked achievement.</param>
    /// <param name="unlockedUtc">When it was earned, in UTC.</param>
    /// <param name="last">True for the oldest entry, where the line ends at the marker.</param>
    /// <returns>The entry's row.</returns>
    private Grid Entry(Achievement achievement, DateTime unlockedUtc, bool last)
    {
        var grid = new Grid { ColumnSpacing = 10, MinHeight = 54 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "When" });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });

        grid.Children.Add(new TextBlock
        {
            Text = unlockedUtc.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture),
            FontSize = FontSizes.Small,
            Margin = new Thickness(0, 2, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            Classes = { "dim" }
        });

        var line = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        var marker = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 3, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        marker.Bind(Border.BackgroundProperty, this.GetResourceObservable("Accent"));
        line.Children.Add(marker);
        if (!last)
        {
            var stem = new Border { Width = 2, HorizontalAlignment = HorizontalAlignment.Center };
            stem.Bind(Border.BackgroundProperty, this.GetResourceObservable("Stroke"));
            Grid.SetRow(stem, 1);
            line.Children.Add(stem);
        }
        Grid.SetColumn(line, 1);
        grid.Children.Add(line);

        var words = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        words.Children.Add(new TextBlock { Text = MainWindow.AchievementName(achievement), FontSize = FontSizes.Lead, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        words.Children.Add(new TextBlock { Text = MainWindow.AchievementHint(achievement), FontSize = FontSizes.Body, LineHeight = 17, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap, Classes = { "dim" } });
        Grid.SetColumn(words, 2);
        grid.Children.Add(words);
        return grid;
    }

    /// <summary>The right panel: the locked achievements as a map, over the line that shows a hint.</summary>
    /// <param name="locked">The locked achievements.</param>
    /// <returns>The panel.</returns>
    private Border StillOut(List<Achievement> locked)
    {
        var header = new DockPanel();
        var count = new TextBlock { Text = locked.Count.ToString(CultureInfo.CurrentCulture), FontSize = FontSizes.Emphasis, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 0, 1), Classes = { "dim" } };
        DockPanel.SetDock(count, Dock.Right);
        header.Children.Add(count);
        header.Children.Add(new TextBlock { Text = Strings.Get("Ach_StillOut"), FontSize = FontSizes.Subheading, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });

        var panel = new StackPanel { Spacing = 12, Width = MapWidth, Children = { header } };
        if (locked.Count > 0)
        {
            panel.Children.Add(Map(locked));
        }
        _peekMark.Bind(Border.BackgroundProperty, this.GetResourceObservable("Accent"));
        var peek = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        peek.Children.Add(_peekMark);
        var words = new StackPanel { Spacing = 2, Children = { _peekName, _peekText } };
        Grid.SetColumn(words, 1);
        peek.Children.Add(words);
        panel.Children.Add(peek);
        return new Border { Child = panel, Padding = new Thickness(PanelPadding, 14), VerticalAlignment = VerticalAlignment.Top, Classes = { "start-panel" } };
    }

    /// <summary>The map: rows of frames in a dark well, as <see cref="AchievementMap.Rows"/> arranges them.</summary>
    /// <param name="locked">The locked achievements; at least one.</param>
    /// <returns>The map.</returns>
    private Border Map(List<Achievement> locked)
    {
        var rows = new StackPanel { Spacing = 4 };
        foreach (IReadOnlyList<AchievementMap.Frame> frames in AchievementMap.Rows(locked))
        {
            // Frames that share a row are equally wide, so how many boxes fit side by side depends only on how many frames there are.
            var row = new Grid { ColumnSpacing = 4 };
            for (int column = 0; column < frames.Count; column++)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
                Border frame = GroupFrame(frames[column]);
                Grid.SetColumn(frame, column);
                row.Children.Add(frame);
            }
            rows.Children.Add(row);
        }

        var well = new Border { Child = rows, Padding = new Thickness(4), CornerRadius = new CornerRadius(8) };
        well.Bind(Border.BackgroundProperty, this.GetResourceObservable("Window"));
        return well;
    }

    /// <summary>One group's frame, like a folder on the map: a title bar with the group's name over its boxes.</summary>
    /// <param name="frame">The group and its boxes row by row.</param>
    /// <returns>The frame, as tall as the tallest frame in its row.</returns>
    private Border GroupFrame(AchievementMap.Frame frame)
    {
        (Color bar, Color box) = GroupColors(frame.Group);
        var title = new TextBlock
        {
            Text = GroupName(frame.Group),
            FontSize = FontSizes.Small,
            FontWeight = FontWeight.SemiBold,
            Foreground = _boxInk,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(5, 5, 5, 6)
        };

        // The last row of boxes takes whatever height the tallest frame in the row leaves, so every frame is filled to its foot.
        var boxes = new Grid { RowSpacing = 3 };
        for (int index = 0; index < frame.Rows.Count; index++)
        {
            boxes.RowDefinitions.Add(new RowDefinition(index == frame.Rows.Count - 1 ? GridLength.Star : GridLength.Auto));
            Grid boxRow = BoxRow(frame.Rows[index], box);
            Grid.SetRow(boxRow, index);
            boxes.Children.Add(boxRow);
        }

        var content = new DockPanel();
        DockPanel.SetDock(title, Dock.Top);
        content.Children.Add(title);
        content.Children.Add(boxes);
        return new Border { Child = content, Background = new SolidColorBrush(bar), CornerRadius = new CornerRadius(6), Padding = new Thickness(3, 0, 3, 3) };
    }

    /// <summary>A row of boxes inside a frame, each as wide as its achievement weighs.</summary>
    /// <param name="achievements">The row's achievements, heaviest first.</param>
    /// <param name="fill">The group's box color.</param>
    /// <returns>The row.</returns>
    private Grid BoxRow(IReadOnlyList<Achievement> achievements, Color fill)
    {
        var row = new Grid { ColumnSpacing = 3 };
        for (int column = 0; column < achievements.Count; column++)
        {
            // Never narrower than the name's longest word, so a name wraps between words and is not broken inside one.
            row.ColumnDefinitions.Add(new ColumnDefinition(AchievementMap.Weight(achievements[column]), GridUnitType.Star)
            {
                MinWidth = LongestWordWidth(MainWindow.AchievementName(achievements[column])) + BoxChrome
            });
            Button box = Box(achievements[column], fill);
            Grid.SetColumn(box, column);
            row.Children.Add(box);
        }
        return row;
    }

    /// <summary>How wide the longest word of a name is as a box draws it.</summary>
    /// <param name="name">An achievement's name.</param>
    /// <returns>The width in pixels, with a little room so rounding never tips the word onto two lines.</returns>
    private static double LongestWordWidth(string name) =>
        Math.Ceiling(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Max(word => Fit.TextWidth(word, FontSizes.Body, FontWeight.Medium))) + 6;

    /// <summary>The box of one locked achievement: a lock and its name on the group's color, with the map's sheen. It brightens under
    /// the pointer; a click shows its hint and turns it amber, a second click puts it back.</summary>
    /// <param name="achievement">The locked achievement.</param>
    /// <param name="fill">The group's box color.</param>
    /// <returns>The box as a button, so the keyboard reaches it.</returns>
    private Button Box(Achievement achievement, Color fill)
    {
        var content = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 7 };
        Icon icon = Icons.Make("Lock", 12);
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.Opacity = 0.75;
        content.Children.Add(icon);
        // Wraps between words only: a word wider than the box runs into the box's padding instead of being broken in two.
        var name = new TextBlock { Text = MainWindow.AchievementName(achievement), FontSize = FontSizes.Body, FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.WrapWithOverflow };
        Grid.SetColumn(name, 1);
        content.Children.Add(name);

        var face = new Border
        {
            Child = content,
            Tag = fill,
            Background = Sheen(fill, lift: 0),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(9, 6, 9, 6),
            // A heavier achievement gets a taller box as well as a wider one.
            MinHeight = 40 + 4 * AchievementMap.Weight(achievement)
        };
        TextElement.SetForeground(face, _boxInk);
        _boxes[achievement] = face;

        var button = new Button { Content = face, Classes = { "achbox" } };
        AutomationProperties.SetName(button, MainWindow.AchievementName(achievement) + ", " + Strings.Get("Ach_Locked"));
        button.PointerEntered += (_, _) => Paint(achievement, hovered: true);
        button.PointerExited += (_, _) => Paint(achievement, hovered: false);
        button.Click += (_, _) => Peek(achievement);
        return button;
    }

    /// <summary>Colors a box for its state: amber with a glow when it is the one whose hint shows, otherwise its group's color,
    /// brighter under the pointer.</summary>
    /// <param name="achievement">The box's achievement.</param>
    /// <param name="hovered">True while the pointer is over the box.</param>
    private void Paint(Achievement achievement, bool hovered)
    {
        if (!_boxes.TryGetValue(achievement, out Border? face) || face.Tag is not Color fill)
        {
            return;
        }
        if (_peeked == achievement)
        {
            face.Background = this.ThemeBrush("Accent", Brushes.Goldenrod);
            TextElement.SetForeground(face, this.ThemeBrush("AccentText", Brushes.Black));
            face.BoxShadow = BoxShadows.Parse("0 0 14 0 #73F5B82E");
            return;
        }
        face.Background = Sheen(fill, hovered ? 0.10 : 0);
        TextElement.SetForeground(face, _boxInk);
        face.BoxShadow = default;
    }

    /// <summary>A box's fill: the color with light falling on it from the top left, as the map's Sheen look draws a file.</summary>
    /// <param name="color">The box color.</param>
    /// <param name="lift">How much brighter the whole box is, from 0 to 1; the box under the pointer is lifted a little.</param>
    /// <returns>A gradient from a lighter corner at the top left to a slightly darker one at the bottom right.</returns>
    private static LinearGradientBrush Sheen(Color color, double lift)
    {
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Toward(color, Colors.White, lift + 0.16), 0),
                new GradientStop(Toward(color, Colors.White, lift), 0.55),
                new GradientStop(Toward(color, Colors.Black, Math.Max(0, 0.10 - lift)), 1)
            }
        };
    }

    /// <summary>Mixes a color toward another.</summary>
    /// <param name="color">The color to start from.</param>
    /// <param name="target">The color to move toward.</param>
    /// <param name="amount">0 leaves the color as it is, 1 gives the target.</param>
    /// <returns>The mixed color, opaque.</returns>
    private static Color Toward(Color color, Color target, double amount)
    {
        double share = Math.Clamp(amount, 0, 1);
        byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * share);
        return Color.FromRgb(Mix(color.R, target.R), Mix(color.G, target.G), Mix(color.B, target.B));
    }

    /// <summary>A group's colors: its frame's title bar and its boxes. Muted, since everything on this map is still locked; the last
    /// group is gold, for the theme it leads to.</summary>
    /// <param name="group">The group.</param>
    /// <returns>The frame color and the box color, for the dark themes or the light one.</returns>
    private static (Color Bar, Color Box) GroupColors(AchievementGroup group)
    {
        (string bar, string box) = (group, App.IsDark) switch
        {
            (AchievementGroup.BetweenScans, true) => ("#2F4257", "#3A526B"),
            (AchievementGroup.Scanning, true) => ("#4F3F2E", "#63503B"),
            (AchievementGroup.Finds, true) => ("#33483A", "#40594A"),
            (AchievementGroup.CleaningUp, true) => ("#4A3550", "#5C4364"),
            (AchievementGroup.AroundTheApp, true) => ("#2D4A4C", "#3A5D60"),
            (_, true) => ("#5C4A14", "#7A6118"),
            (AchievementGroup.BetweenScans, false) => ("#B9CCE0", "#D3E0EE"),
            (AchievementGroup.Scanning, false) => ("#E0C9AE", "#EEDDC8"),
            (AchievementGroup.Finds, false) => ("#BBD6C2", "#D3E6D8"),
            (AchievementGroup.CleaningUp, false) => ("#D6BEDD", "#E6D6EB"),
            (AchievementGroup.AroundTheApp, false) => ("#B5D6D8", "#CFE6E8"),
            (_, false) => ("#E6CF7A", "#F1E2A8")
        };
        return (Color.Parse(bar), Color.Parse(box));
    }

    /// <summary>The localized name of a group, shown in its frame's title bar.</summary>
    /// <param name="group">The group.</param>
    /// <returns>The string under the key "AchGroup_" and the group's name.</returns>
    private static string GroupName(AchievementGroup group) => Strings.Get("AchGroup_" + group);

    /// <summary>Shows a locked achievement's hint under the map and turns its box amber, or puts the resting line back when it is the one already shown.</summary>
    /// <param name="achievement">The locked achievement that was clicked.</param>
    private void Peek(Achievement achievement)
    {
        Achievement? before = _peeked;
        _peeked = before == achievement ? null : achievement;
        if (before is { } earlier)
        {
            Paint(earlier, hovered: earlier == achievement);
        }
        if (_peeked is null)
        {
            _peekMark.IsVisible = false;
            _peekName.IsVisible = false;
            _peekText.Text = _restingHint;
            return;
        }

        Paint(achievement, hovered: true);
        _peekMark.IsVisible = true;
        _peekName.Inlines!.Clear();
        _peekName.Inlines.Add(new Run(MainWindow.AchievementName(achievement)));
        var groupRun = new Run("  ·  " + GroupName(AchievementMap.GroupOf(achievement))) { FontWeight = FontWeight.Normal };
        groupRun.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("TextDim"));
        _peekName.Inlines.Add(groupRun);
        _peekName.IsVisible = true;
        _peekText.Text = MainWindow.AchievementHint(achievement);
    }
}
