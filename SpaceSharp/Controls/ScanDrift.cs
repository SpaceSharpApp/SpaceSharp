using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using SpaceSharp.Util;

namespace SpaceSharp.Controls;

/// <summary>What the map's place shows while a file-table scan has nothing to draw: the outline of a map that is not there yet.
/// Plain boxes tile the area as a map being loaded: they arrive one at a time, each in its own moment, grow and shrink, and split.
/// None ever goes away; there are only ever more of them. Each box carries two bars where a map has a name and a size.</summary>
/// <remarks>The boxes are silhouettes in the window's own grays with a faint wash of the chosen palette's folder colors over them,
/// far from the strength a map has, and the bars are never text, so the picture cannot be taken for a map of the drive. The moves come from <see cref="DriftingBoxes"/>. It takes no input, and stands still when motion is reduced. With the
/// boxes turned off in Settings it draws a faint lattice of dots instead, which does not move.</remarks>
public sealed class ScanDrift : Control
{
    private const double Gap = 4;
    private const double Corner = 8;
    /// <summary>The distance between two dots in a row of the dotted background; the rows are half of it apart.</summary>
    private const double DotSpacing = 44;
    private const double DotRadius = 1.2;
    /// <summary>The space between a box's edge and its bars.</summary>
    private const double BarInset = 12;
    private const double BarCorner = 3;
    /// <summary>The bar where a name would be, and the fainter one under it where a size would be.</summary>
    private const double NameBarHeight = 10;
    private const double SizeBarHeight = 8;
    private const double BarSpacing = 7;
    /// <summary>How long a bar takes to dim and come back, in seconds; each box is at its own point of it.</summary>
    private const double PulseSeconds = 1.6;
    /// <summary>How much of a palette color shows over a box's gray: a hint of the color, not the color.</summary>
    private const double TintStrength = 0.16;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _clock = new();
    private DriftingBoxes? _boxes;
    private double _lastSeconds;
    private IBrush[] _tints = [];

    /// <summary>Creates the control; it starts moving when it is shown.</summary>
    public ScanDrift()
    {
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => InvalidateVisual();
    }

    /// <summary>What the boxes are filled with: a gray a step off the window's.</summary>
    public IBrush? Fill { get; set; }

    /// <summary>The palette colors the boxes are washed with, one per box by its number; none leaves the boxes gray.</summary>
    /// <param name="colors">The colors at full strength, such as the palette's folder colors; they are drawn faint.</param>
    public void SetTints(IReadOnlyList<Color> colors)
    {
        _tints = colors.Select(color => (IBrush)new SolidColorBrush(color, TintStrength).ToImmutable()).ToArray();
        InvalidateVisual();
    }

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
                var shape = new RoundedRect(rect, Math.Min(Corner, Math.Min(boxWidth, boxHeight) / 2));
                context.DrawRectangle(Fill, pen, shape);
                if (_tints.Length > 0)
                {
                    // A box keeps its number for life, so it keeps its color while it moves and splits.
                    context.DrawRectangle(_tints[Math.Abs(box.Id) % _tints.Length], null, shape);
                }
                DrawBars(context, rect, box.Id, seconds);
            }
        }
    }

    /// <summary>Draws the two bars that stand where a box on the map has its name and size, when the box has room for them. Their
    /// lengths come from the box's number, so they differ from box to box and stay the same from frame to frame, and they dim and
    /// come back slowly, each box at its own point, as something that is still loading does.</summary>
    /// <param name="context">The drawing context, already at the box's opacity.</param>
    /// <param name="rect">The box.</param>
    /// <param name="id">The box's number.</param>
    /// <param name="seconds">The time the picture has run; unused when motion is reduced.</param>
    private void DrawBars(DrawingContext context, Rect rect, int id, double seconds)
    {
        double room = rect.Width - 2 * BarInset;
        if (Outline is null || room < 44 || rect.Height < 2 * BarInset + NameBarHeight)
        {
            return;
        }

        double pulse = Motion ? 0.7 + 0.3 * Math.Sin(2 * Math.PI * (seconds / PulseSeconds + id * 0.19)) : 1;
        double nameWidth = Math.Min(room, 44 + id * 37 % 72);
        double sizeWidth = Math.Min(room, 34 + id * 19 % 30);
        using (context.PushOpacity(pulse))
        {
            context.DrawRectangle(Outline, null, new RoundedRect(new Rect(rect.X + BarInset, rect.Y + BarInset, nameWidth, NameBarHeight), BarCorner));
            if (rect.Height >= 2 * BarInset + NameBarHeight + BarSpacing + SizeBarHeight)
            {
                using (context.PushOpacity(0.6))
                {
                    double top = rect.Y + BarInset + NameBarHeight + BarSpacing;
                    context.DrawRectangle(Outline, null, new RoundedRect(new Rect(rect.X + BarInset, top, sizeWidth, SizeBarHeight), BarCorner));
                }
            }
        }
    }
}
