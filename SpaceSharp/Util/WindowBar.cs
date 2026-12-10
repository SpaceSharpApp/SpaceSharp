using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Reactive;
using SpaceSharp.Controls;

namespace SpaceSharp.Util;

/// <summary>The app's own title bar, which stands in for the one Windows draws. The main window's is in the toolbar's color and
/// carries the logo, the wordmark, the folder the map shows and the version, with small rounded window buttons. Every other
/// window's is quieter: the logo and the title centered, in the window's own color with no line on it.</summary>
/// <remarks>
/// The window keeps its Windows border, so resizing, the shadow and snapping by dragging stay the system's; only the caption is
/// replaced. The bar is the first row of the window's content, put there by <see cref="Wrap"/> when the window first shows.
/// Used on Windows only; elsewhere a window keeps the title bar of its system.
/// </remarks>
internal static class WindowBar
{
    /// <summary>The bar's height on every window but the main one.</summary>
    public const double BarHeight = 34;
    /// <summary>The bar's height on the main window.</summary>
    public const double MainBarHeight = 36;
    /// <summary>The red of the Close button under the pointer, the one Windows uses.</summary>
    private static readonly IBrush CloseHover = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
    private static readonly IBrush ClosePressed = new SolidColorBrush(Color.FromRgb(0xA3, 0x24, 0x18));

    /// <summary>How a bar's window buttons are drawn.</summary>
    /// <param name="Width">A button's width.</param>
    /// <param name="Height">A button's height.</param>
    /// <param name="IconSize">The glyph's width and height.</param>
    /// <param name="Stroke">The glyph's stroke width.</param>
    /// <param name="Corner">The corner radius of the fill under the pointer; 0 for a button as tall as its bar.</param>
    private readonly record struct ButtonLook(double Width, double Height, double IconSize, double Stroke, double Corner);

    /// <summary>The main window's buttons: rounded squares set a little in from the bar's edges.</summary>
    private static readonly ButtonLook MainButtons = new(34, 26, 14, 1.75, 6);
    /// <summary>Every other window's buttons: as tall as the bar, with a finer glyph.</summary>
    private static readonly ButtonLook DialogButtons = new(44, BarHeight, 12, 1.5, 0);

    // Drawn like the app's other icons: on a 24 x 24 field, stroked with round ends.
    private static readonly Geometry MinimizeGlyph = Geometry.Parse("M5 12h14");
    private static readonly Geometry MaximizeGlyph = Geometry.Parse("M6,4 h12 a2,2 0 0 1 2,2 v12 a2,2 0 0 1 -2,2 h-12 a2,2 0 0 1 -2,-2 v-12 a2,2 0 0 1 2,-2 Z");
    private static readonly Geometry RestoreGlyph = Geometry.Parse("M8 8V6a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2h-2 M6,8 h8 a2,2 0 0 1 2,2 v8 a2,2 0 0 1 -2,2 h-8 a2,2 0 0 1 -2,-2 v-8 a2,2 0 0 1 2,-2 Z");
    private static readonly Geometry CloseGlyph = Geometry.Parse("M18 6 6 18 M6 6l12 12");

    private static Bitmap? _logo;

    /// <summary>True where the app draws its own title bar.</summary>
    public static bool IsUsed => OperatingSystem.IsWindows();

    /// <summary>Takes the system's caption off a window that has not shown yet, leaving its border.</summary>
    /// <param name="window">The window.</param>
    public static void Prepare(Window window)
    {
        window.ExtendClientAreaToDecorationsHint = true;
        window.WindowDecorations = WindowDecorations.BorderOnly;
    }

    /// <summary>Makes a window with a set height taller by the bar, so its content keeps the room it was laid out for.</summary>
    /// <param name="window">The window, before it shows. One that restores its own saved size is left alone.</param>
    public static void MakeRoom(Window window)
    {
        if (window is MainWindow or InspectWindow)
        {
            return;
        }
        if (window.MinHeight > 0)
        {
            window.MinHeight += BarHeight;
        }
        if (window.SizeToContent is SizeToContent.Manual or SizeToContent.Width && !double.IsNaN(window.Height))
        {
            window.Height += BarHeight;
        }
    }

    /// <summary>The app's name and version as the main window's title ends with them, and as it reads with no scan open.</summary>
    public static string AppTitle => "SpaceSharp " + AppInfo.Version;

    /// <summary>Puts the bar above a window's content.</summary>
    /// <param name="window">The window the bar belongs to; its title, state and whether it can be resized are followed.</param>
    /// <param name="content">The window's content, already taken out of the window.</param>
    /// <returns>The bar with the content under it, to put in the content's place.</returns>
    public static Control Wrap(Window window, Control content)
    {
        Grid bar = window is MainWindow ? MainBar(window) : DialogBar(window);
        var whole = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        whole.Children.Add(bar);
        whole.Children.Add(content);
        return whole;
    }

    /// <summary>The main window's bar: the logo and the wordmark, the folder the map shows after a short rule, the version at the
    /// far end, and the window buttons as rounded squares. It is in the toolbar's color with a line under it, so the bar and the
    /// toolbar read as the window's head.</summary>
    /// <param name="window">The main window.</param>
    /// <returns>The bar.</returns>
    private static Grid MainBar(Window window)
    {
        var bar = new Grid { Height = MainBarHeight, ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        bar.Bind(Panel.BackgroundProperty, window.GetResourceObservable("Panel"));

        Image logo = Logo(18);
        logo.Margin = new Thickness(10, 0, 7, 0);
        var name = new TextBlock { FontSize = 15, VerticalAlignment = VerticalAlignment.Center };
        Brand.SetWordmark(name, window);
        var divider = new Border { Width = 1, Height = 14, Margin = new Thickness(10, 0), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        divider.Bind(Border.BackgroundProperty, window.GetResourceObservable("Stroke"));
        var place = new TextBlock { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, IsVisible = false };
        place.Bind(TextBlock.ForegroundProperty, window.GetResourceObservable("TextDim"));
        var version = new TextBlock { Text = AppInfo.Version, FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 10, 0) };
        version.Bind(TextBlock.ForegroundProperty, window.GetResourceObservable("TextDim"));
        // The window's title is "<folder> - SpaceSharp <version>" with a map and the app alone without one; the bar shows the folder.
        window.GetObservable(Window.TitleProperty).Subscribe(new AnonymousObserver<string?>(title =>
        {
            string folder = FolderIn(title);
            place.Text = folder;
            divider.IsVisible = place.IsVisible = folder.Length > 0;
        }));

        var caption = new DockPanel();
        DockPanel.SetDock(logo, Dock.Left);
        DockPanel.SetDock(name, Dock.Left);
        DockPanel.SetDock(divider, Dock.Left);
        DockPanel.SetDock(version, Dock.Right);
        caption.Children.Add(logo);
        caption.Children.Add(name);
        caption.Children.Add(divider);
        caption.Children.Add(version);
        caption.Children.Add(place);
        bar.Children.Add(Grip(window, caption));

        StackPanel buttons = Buttons(window, MainButtons);
        buttons.Spacing = 2;
        buttons.Margin = new Thickness(0, 0, 5, 0);
        buttons.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(buttons, 1);
        bar.Children.Add(buttons);

        var rule = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
        rule.Bind(Border.BackgroundProperty, window.GetResourceObservable("Stroke"));
        Grid.SetColumnSpan(rule, 2);
        bar.Children.Add(rule);

        // Fainter while another window is in front.
        window.GetObservable(WindowBase.IsActiveProperty).Subscribe(new AnonymousObserver<bool>(active =>
        {
            caption.Opacity = active ? 1 : 0.5;
            buttons.Opacity = active ? 1 : 0.6;
        }));
        return bar;
    }

    /// <summary>The bar of every window but the main one: the logo at the start and the window's title centered on the window, in
    /// the window's own color, fainter while the window is behind another.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The bar.</returns>
    private static Grid DialogBar(Window window)
    {
        var bar = new Grid { Height = BarHeight, ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        bar.Bind(Panel.BackgroundProperty, window.GetResourceObservable("Window"));

        Image logo = Logo(16);
        logo.Margin = new Thickness(10, 0, 0, 0);
        logo.HorizontalAlignment = HorizontalAlignment.Left;
        bar.Children.Add(Grip(window, logo));

        // Centered on the window, not on the room beside the buttons; it lets the pointer through to the grip under it.
        var title = new TextBlock
        {
            FontSize = 12.5,
            FontWeight = FontWeight.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsHitTestVisible = false
        };
        title.Bind(TextBlock.TextProperty, window.GetObservable(Window.TitleProperty));
        Grid.SetColumnSpan(title, 2);
        bar.Children.Add(title);

        StackPanel buttons = Buttons(window, DialogButtons);
        Grid.SetColumn(buttons, 1);
        bar.Children.Add(buttons);
        // The same clear space on both sides, as wide as the buttons, so a long title is shortened before it reaches them
        // and a short one stays in the middle.
        buttons.SizeChanged += (_, e) =>
        {
            double side = Math.Max(e.NewSize.Width, 34) + 8;
            title.Margin = new Thickness(side, 0, side, 0);
        };

        // Fainter while another window is in front.
        window.GetObservable(WindowBase.IsActiveProperty).Subscribe(new AnonymousObserver<bool>(active =>
        {
            logo.Opacity = title.Opacity = active ? 1 : 0.5;
            buttons.Opacity = active ? 1 : 0.6;
        }));
        return bar;
    }

    /// <summary>The folder a main window's title starts with.</summary>
    /// <param name="title">The window's title; null before it is set.</param>
    /// <returns>What stands before " - SpaceSharp &lt;version&gt;"; empty for a title that is the app alone.</returns>
    private static string FolderIn(string? title)
    {
        string suffix = " - " + AppTitle;
        return title is not null && title.EndsWith(suffix, StringComparison.Ordinal) ? title[..^suffix.Length] : string.Empty;
    }

    /// <summary>The logo at a bar's size.</summary>
    /// <param name="size">The picture's width and height.</param>
    /// <returns>The image, centered in the bar's height.</returns>
    private static Image Logo(double size)
    {
        _logo ??= new Bitmap(AssetLoader.Open(new Uri("avares://SpaceSharp/Assets/SpaceSharp-256.png")));
        var logo = new Image { Source = _logo, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapInterpolationMode(logo, BitmapInterpolationMode.HighQuality);
        return logo;
    }

    /// <summary>The part of a bar that moves the window.</summary>
    /// <param name="window">The window.</param>
    /// <param name="child">What the part shows.</param>
    /// <returns>A strip that drags the window, maximizes it on a double click and shows the system's menu on a right click.</returns>
    private static Border Grip(Window window, Control child)
    {
        // Transparent, not empty, so the whole strip answers the pointer.
        var grip = new Border { Background = Brushes.Transparent, Child = child };
        // Windows moves the window, maximizes it on a double click and shows its menu on a right click.
        grip.SetValue(WindowDecorationProperties.ElementRoleProperty, WindowDecorationsElementRole.TitleBar);
        // The same by hand, for a system that leaves the press to the app.
        grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(grip).Properties.IsLeftButtonPressed)
            {
                return;
            }
            if (e.ClickCount == 2 && window.CanResize)
            {
                ToggleMaximized(window);
            }
            else
            {
                window.BeginMoveDrag(e);
            }
            e.Handled = true;
        };
        return grip;
    }

    /// <summary>Minimize, Maximize and Close for a window. A dialog has Close alone; a window that can be resized has Maximize
    /// too, and one with a taskbar button has Minimize.</summary>
    /// <param name="window">The window; its state turns Maximize into Restore.</param>
    /// <param name="look">How the buttons are drawn.</param>
    /// <returns>The buttons in a row.</returns>
    private static StackPanel Buttons(Window window, ButtonLook look)
    {
        Border minimize = CaptionButton(window, MinimizeGlyph, Strings.Get("Window_Minimize"), false, look, () => window.WindowState = WindowState.Minimized);
        var maximizeIcon = new Icon { Glyph = MaximizeGlyph, Width = look.IconSize, Height = look.IconSize, StrokeWidth = look.Stroke };
        Border maximize = CaptionButton(window, maximizeIcon, null, Strings.Get("Window_Maximize"), false, look, () => ToggleMaximized(window));
        Border close = CaptionButton(window, CloseGlyph, Strings.Get("About_Close"), true, look, window.Close);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(minimize);
        buttons.Children.Add(maximize);
        buttons.Children.Add(close);

        window.GetObservable(Window.CanResizeProperty).Subscribe(new AnonymousObserver<bool>(can => maximize.IsVisible = can));
        window.GetObservable(Window.ShowInTaskbarProperty).Subscribe(new AnonymousObserver<bool>(shown => minimize.IsVisible = shown));
        window.GetObservable(Window.WindowStateProperty).Subscribe(new AnonymousObserver<WindowState>(state =>
        {
            bool maximized = state == WindowState.Maximized;
            maximizeIcon.Glyph = maximized ? RestoreGlyph : MaximizeGlyph;
            string name = Strings.Get(maximized ? "Window_Restore" : "Window_Maximize");
            ToolTip.SetTip(maximize, name);
            AutomationProperties.SetName(maximize, name);
        }));
        return buttons;
    }

    /// <summary>Maximizes a window, or puts a maximized one back.</summary>
    /// <param name="window">The window.</param>
    private static void ToggleMaximized(Window window) =>
        window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    /// <summary>One caption button with a glyph that does not change.</summary>
    /// <param name="window">The window, for its theme colors.</param>
    /// <param name="glyph">What the button shows.</param>
    /// <param name="name">The button's name, for the tooltip and screen readers.</param>
    /// <param name="isClose">True for Close, which turns red under the pointer.</param>
    /// <param name="look">The button's size and its glyph's.</param>
    /// <param name="action">What a click does.</param>
    /// <returns>The button.</returns>
    private static Border CaptionButton(Window window, Geometry glyph, string name, bool isClose, ButtonLook look, Action action)
    {
        var icon = new Icon { Glyph = glyph, Width = look.IconSize, Height = look.IconSize, StrokeWidth = look.Stroke };
        // Close shows a white glyph on its red.
        Icon? onRed = isClose ? new Icon { Glyph = glyph, Width = look.IconSize, Height = look.IconSize, StrokeWidth = look.Stroke, Foreground = Brushes.White, IsVisible = false } : null;
        return CaptionButton(window, icon, onRed, name, isClose, look, action);
    }

    /// <summary>One caption button: lit under the pointer, and run when the press is let go over it.</summary>
    /// <param name="window">The window, for its theme colors.</param>
    /// <param name="icon">The glyph in the theme's text color.</param>
    /// <param name="onRed">The glyph shown instead while the button is red; null when the button never is.</param>
    /// <param name="name">The button's name, for the tooltip and screen readers.</param>
    /// <param name="isClose">True for Close, which turns red under the pointer.</param>
    /// <param name="look">The button's size and the corner radius of its fill.</param>
    /// <param name="action">What a click does.</param>
    /// <returns>The button.</returns>
    private static Border CaptionButton(Window window, Icon icon, Icon? onRed, string name, bool isClose, ButtonLook look, Action action)
    {
        icon.Bind(Icon.ForegroundProperty, window.GetResourceObservable("Text"));
        var glyphs = new Panel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        glyphs.Children.Add(icon);
        if (onRed is not null)
        {
            glyphs.Children.Add(onRed);
        }
        var button = new Border { Width = look.Width, Height = look.Height, CornerRadius = new CornerRadius(look.Corner), Background = Brushes.Transparent, Child = glyphs };
        // The press belongs to the button, not to the bar it stands in.
        button.SetValue(WindowDecorationProperties.ElementRoleProperty, WindowDecorationsElementRole.User);
        ToolTip.SetTip(button, name);
        AutomationProperties.SetName(button, name);

        bool over = false;
        bool pressed = false;
        void Paint()
        {
            IBrush rest = Brushes.Transparent;
            IBrush hover = isClose ? CloseHover : window.ThemeBrush("ControlHover", Brushes.Gray);
            IBrush down = isClose ? ClosePressed : window.ThemeBrush("ControlPressed", Brushes.Gray);
            button.Background = !over ? rest : pressed ? down : hover;
            if (onRed is not null)
            {
                onRed.IsVisible = over;
                icon.IsVisible = !over;
            }
        }
        button.PointerEntered += (_, _) =>
        {
            over = true;
            Paint();
        };
        button.PointerExited += (_, _) =>
        {
            over = false;
            Paint();
        };
        button.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
            {
                pressed = true;
                Paint();
                e.Handled = true;
            }
        };
        button.PointerReleased += (_, e) =>
        {
            bool run = pressed && new Rect(button.Bounds.Size).Contains(e.GetPosition(button));
            pressed = false;
            Paint();
            if (run)
            {
                e.Handled = true;
                action();
            }
        };
        return button;
    }
}
