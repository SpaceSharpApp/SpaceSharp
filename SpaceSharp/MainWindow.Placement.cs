using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;

namespace SpaceSharp;

/// <summary>Where the main window stands on the screen: kept in Settings when the app closes and put back when it opens.</summary>
public partial class MainWindow
{
    /// <summary>The least of the window that must be on a screen, in screen pixels, for a kept position to be used.</summary>
    private const int LeastSeenWidth = 200;
    private const int LeastSeenHeight = 100;

    /// <summary>The window's size while it is neither maximized nor minimized; empty until one has been seen.</summary>
    private Size _restoredSize;
    /// <summary>The window's position while it is neither maximized nor minimized.</summary>
    private PixelPoint _restoredPosition;

    /// <summary>True for a run that poses the window itself, a screenshot scene or a layout audit, which neither reads nor keeps a placement.</summary>
    private static bool PlacementIsPosed => App.Args.Scene is not null || App.Args.Audit is not null || App.Args.Size is not null;

    /// <summary>Puts the window where it was when the app last closed, before it is shown: its size, its position when that is still
    /// on a screen, and whether it was maximized. Without a kept placement the window opens at its default size, which
    /// <see cref="FitToScreen"/> then fits to the screen.</summary>
    private void RestorePlacement()
    {
        // Posted, so the window's state has caught up: while it is being maximized, the move arrives before the state changes.
        PositionChanged += (_, _) => Dispatcher.UIThread.Post(NotePlacement);
        SizeChanged += (_, _) => Dispatcher.UIThread.Post(NotePlacement);

        if (PlacementIsPosed || _settings.WindowWidth <= 0 || _settings.WindowHeight <= 0)
        {
            return;
        }

        Width = Math.Max(MinWidth, _settings.WindowWidth);
        Height = Math.Max(MinHeight, _settings.WindowHeight);
        _restoredSize = new Size(Width, Height);
        var position = new PixelPoint(_settings.WindowX, _settings.WindowY);
        // A screen that was unplugged since must not leave the window out of sight: then it opens centered, at the kept size.
        if (IsOnAScreen(position, Width, Height))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = position;
            _restoredPosition = position;
        }

        if (_settings.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    /// <summary>Remembers the window's size and position while it is neither maximized nor minimized, which is what it returns to.</summary>
    private void NotePlacement()
    {
        if (WindowState != WindowState.Normal || !IsVisible)
        {
            return;
        }

        _restoredSize = ClientSize;
        _restoredPosition = Position;
    }

    /// <summary>Writes the window's placement to Settings as the app closes; the caller saves them.</summary>
    private void KeepPlacement()
    {
        if (PlacementIsPosed)
        {
            return;
        }

        NotePlacement();
        if (_restoredSize.Width <= 0 || _restoredSize.Height <= 0)
        {
            // Never seen at a size of its own: the next start fits the default to the screen again.
            return;
        }

        _settings.WindowWidth = _restoredSize.Width;
        _settings.WindowHeight = _restoredSize.Height;
        _settings.WindowX = _restoredPosition.X;
        _settings.WindowY = _restoredPosition.Y;
        _settings.WindowMaximized = WindowState == WindowState.Maximized;
    }

    /// <summary>Whether enough of a window at a place would be on one of the screens to see it and take hold of it.</summary>
    /// <param name="position">The window's top left corner in screen pixels.</param>
    /// <param name="width">The window's width in the app's own units.</param>
    /// <param name="height">The window's height in the app's own units.</param>
    /// <returns>True when some screen's working area shows at least 200 by 100 pixels of it.</returns>
    private bool IsOnAScreen(PixelPoint position, double width, double height)
    {
        foreach (Screen screen in Screens.All)
        {
            var window = new PixelRect(position.X, position.Y, (int)(width * screen.Scaling), (int)(height * screen.Scaling));
            PixelRect seen = screen.WorkingArea.Intersect(window);
            if (seen.Width >= LeastSeenWidth && seen.Height >= LeastSeenHeight)
            {
                return true;
            }
        }

        return false;
    }
}
