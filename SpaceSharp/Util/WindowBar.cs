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

/// <summary>The app's own title bar, which stands in for the one Windows draws: the logo, the window's title, and Minimize,
/// Maximize and Close with the app's own icons.</summary>
/// <remarks>
/// The window keeps its Windows border, so resizing, the shadow and snapping by dragging stay the system's; only the caption is
/// replaced. The bar is the first row of the window's content, put there by <see cref="Wrap"/> when the window first shows.
/// Used on Windows only; elsewhere a window keeps the title bar of its system.
/// </remarks>
internal static class WindowBar
{
    /// <summary>The bar's height.</summary>
    public const double BarHeight = 32;
    private const double ButtonWidth = 46;
    private const double IconSize = 14;
    /// <summary>The red of the Close button under the pointer, the one Windows uses.</summary>
    private static readonly IBrush CloseHover = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
    private static readonly IBrush ClosePressed = new SolidColorBrush(Color.FromRgb(0xA3, 0x24, 0x18));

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

    /// <summary>Puts the bar above a window's content.</summary>
    /// <param name="window">The window the bar belongs to; its title, state and whether it can be resized are followed.</param>
    /// <param name="content">The window's content, already taken out of the window.</param>
    /// <returns>The bar with the content under it, to put in the content's place.</returns>
    public static Control Wrap(Window window, Control content)
    {
        var bar = new Grid { Height = BarHeight, ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        bar.Bind(Panel.BackgroundProperty, window.GetResourceObservable("Window"));

        // ---- the part that moves the window: logo and title
        _logo ??= new Bitmap(AssetLoader.Open(new Uri("avares://SpaceSharp/Assets/SpaceSharp-256.png")));
        var logo = new Image { Source = _logo, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapInterpolationMode(logo, BitmapInterpolationMode.HighQuality);
        var title = new TextBlock { FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        title.Bind(TextBlock.TextProperty, window.GetObservable(Window.TitleProperty));
        var caption = new DockPanel { Margin = new Thickness(10, 0, 8, 0) };
        DockPanel.SetDock(logo, Dock.Left);
        caption.Children.Add(logo);
        title.Margin = new Thickness(8, 0, 0, 0);
        caption.Children.Add(title);
        // Transparent, not empty, so the whole strip answers the pointer.
        var grip = new Border { Background = Brushes.Transparent, Child = caption };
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
        bar.Children.Add(grip);

        // ---- the buttons
        Border minimize = CaptionButton(window, MinimizeGlyph, Strings.Get("Window_Minimize"), false, () => window.WindowState = WindowState.Minimized);
        var maximizeIcon = new Icon { Glyph = MaximizeGlyph, Width = IconSize, Height = IconSize, StrokeWidth = 1.75 };
        Border maximize = CaptionButton(window, maximizeIcon, null, Strings.Get("Window_Maximize"), false, () => ToggleMaximized(window));
        Border close = CaptionButton(window, CloseGlyph, Strings.Get("About_Close"), true, window.Close);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(minimize);
        buttons.Children.Add(maximize);
        buttons.Children.Add(close);
        Grid.SetColumn(buttons, 1);
        bar.Children.Add(buttons);

        // A dialog has Close alone; a window that can be resized has all three.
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
        // Fainter while another window is in front.
        window.GetObservable(WindowBase.IsActiveProperty).Subscribe(new AnonymousObserver<bool>(active =>
        {
            caption.Opacity = active ? 1 : 0.5;
            buttons.Opacity = active ? 1 : 0.6;
        }));

        var whole = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        whole.Children.Add(bar);
        whole.Children.Add(content);
        return whole;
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
    /// <param name="action">What a click does.</param>
    /// <returns>The button.</returns>
    private static Border CaptionButton(Window window, Geometry glyph, string name, bool isClose, Action action)
    {
        var icon = new Icon { Glyph = glyph, Width = IconSize, Height = IconSize, StrokeWidth = 1.75 };
        // Close shows a white glyph on its red.
        Icon? onRed = isClose ? new Icon { Glyph = glyph, Width = IconSize, Height = IconSize, StrokeWidth = 1.75, Foreground = Brushes.White, IsVisible = false } : null;
        return CaptionButton(window, icon, onRed, name, isClose, action);
    }

    /// <summary>One caption button: as tall as the bar, lit under the pointer, and run when the press is let go over it.</summary>
    /// <param name="window">The window, for its theme colors.</param>
    /// <param name="icon">The glyph in the theme's text color.</param>
    /// <param name="onRed">The glyph shown instead while the button is red; null when the button never is.</param>
    /// <param name="name">The button's name, for the tooltip and screen readers.</param>
    /// <param name="isClose">True for Close, which turns red under the pointer.</param>
    /// <param name="action">What a click does.</param>
    /// <returns>The button.</returns>
    private static Border CaptionButton(Window window, Icon icon, Icon? onRed, string name, bool isClose, Action action)
    {
        icon.Bind(Icon.ForegroundProperty, window.GetResourceObservable("Text"));
        var glyphs = new Panel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        glyphs.Children.Add(icon);
        if (onRed is not null)
        {
            glyphs.Children.Add(onRed);
        }
        var button = new Border { Width = ButtonWidth, Height = BarHeight, Background = Brushes.Transparent, Child = glyphs };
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
