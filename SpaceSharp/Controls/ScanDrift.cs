using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using SpaceSharp.Util;

namespace SpaceSharp.Controls;

/// <summary>What the map's place shows while a file-table scan has nothing to draw: the outline of a map that is not there yet.
/// Plain boxes tile the area and keep changing: they fade in, drift, grow and shrink, split, and now and then one fades out.</summary>
/// <remarks>The boxes are silhouettes in the window's own grays, never the palette's colors, so they cannot be taken for a map of the
/// drive. The moves come from <see cref="DriftingBoxes"/>. It takes no input, and stands still when motion is reduced. With the
/// boxes turned off in Settings it draws a faint lattice of dots instead, which does not move.</remarks>
public sealed class ScanDrift : Control
{
    private const double Gap = 4;
    private const double Corner = 8;
    /// <summary>The distance between two dots in a row of the dotted background; the rows are half of it apart.</summary>
    private const double DotSpacing = 44;
    private const double DotRadius = 1.2;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _clock = new();
    private DriftingBoxes? _boxes;
    private double _lastSeconds;

    /// <summary>Creates the control; it starts moving when it is shown.</summary>
    public ScanDrift()
    {
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => InvalidateVisual();
    }

    /// <summary>What the boxes are filled with: a gray a step off the window's.</summary>
    public IBrush? Fill { get; set; }

    /// <summary>The thin line around each box.</summary>
    public IBrush? Outline { get; set; }

    /// <summary>False keeps the boxes still, for Settings › Accessibility › Reduce motion.</summary>
    public bool Motion { get; set; } = true;

    /// <summary>True draws the dotted background in place of the boxes, for when they are turned off in Settings.</summary>
    public bool Dots { get; set; }

    /// <summary>Starts a new picture when the control is shown and stops the movement when it is hidden, so it costs nothing in between.</summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsVisibleProperty)
        {
            return;
        }
        _timer.Stop();
        _clock.Reset();
        _boxes = null;
        _lastSeconds = 0;
        if (IsVisible && Motion && !Dots)
        {
            _clock.Start();
            _timer.Start();
        }
    }

    /// <summary>Stops the timer with the window.</summary>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    /// <summary>Moves the picture on by the time since the last frame and draws it.</summary>
    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width;
        double height = Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }
        if (Dots)
        {
            // The dots take the outline's gray, which is faint against the window by design.
            foreach ((double x, double y) in DotLattice.Centers(width, height, DotSpacing))
            {
                context.DrawEllipse(Outline, null, new Point(x, y), DotRadius, DotRadius);
            }
            return;
        }
        // Made on the first frame, when the area's shape is known; the first cuts follow it.
        _boxes ??= new DriftingBoxes(Environment.TickCount, width, height, settled: !Motion);
        double seconds = _clock.Elapsed.TotalSeconds;
        if (Motion)
        {
            _boxes.Advance(seconds - _lastSeconds, width, height);
        }
        _lastSeconds = seconds;

        Pen? pen = Outline is null ? null : new Pen(Outline, 1);
        foreach (DriftBox box in _boxes.Layout())
        {
            double boxWidth = box.Width - 2 * Gap;
            double boxHeight = box.Height - 2 * Gap;
            if (box.Opacity <= 0.01 || boxWidth < 2 || boxHeight < 2)
            {
                continue;
            }
            var rect = new Rect(box.X + Gap, box.Y + Gap, boxWidth, boxHeight);
            using (context.PushOpacity(box.Opacity))
            {
                context.DrawRectangle(Fill, pen, new RoundedRect(rect, Math.Min(Corner, Math.Min(boxWidth, boxHeight) / 2)));
            }
        }
    }
}
