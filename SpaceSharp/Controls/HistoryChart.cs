using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using SpaceSharp.Services;

namespace SpaceSharp.Controls;

/// <summary>How full a drive was at each scan made of it: a line through one dot per scan, with the two scans that are being
/// compared marked. It draws no text; the sizes and dates around it are the page's.</summary>
public sealed class HistoryChart : Control
{
    /// <summary>The room around the line, so a dot at the edge is drawn whole.</summary>
    private const double Inset = 9;
    private const double DotRadius = 4;
    private const double MarkRadius = 6;
    /// <summary>How near a dot a click has to land to count as on it.</summary>
    private const double PickReach = 12;
    private readonly Cursor _hand = new(StandardCursorType.Hand);
    /// <summary>How far out the ring around a loading dot travels, and how long one trip takes.</summary>
    private const double LoadingReach = 16;
    private const double LoadingSeconds = 1.0;
    private readonly DispatcherTimer _loadingTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly System.Diagnostics.Stopwatch _loadingClock = new();
    private int _loading = -1;

    /// <summary>Creates the chart; the timer only runs while a dot is loading.</summary>
    public HistoryChart()
    {
        _loadingTimer.Tick += (_, _) => InvalidateVisual();
    }

    /// <summary>The scan, by its place in <see cref="Points"/>, that is being loaded to compare with; -1 for none. Its dot is
    /// marked at once and a ring keeps leaving it until this is set back, and no other dot answers a click meanwhile.</summary>
    public int Loading
    {
        get => _loading;
        set
        {
            _loading = value;
            _loadingTimer.Stop();
            _loadingClock.Reset();
            if (value >= 0 && Motion)
            {
                _loadingClock.Start();
                _loadingTimer.Start();
            }
            Cursor = null;
            InvalidateVisual();
        }
    }

    /// <summary>False keeps the loading ring still, for Settings › Accessibility › Reduce motion.</summary>
    public bool Motion { get; set; } = true;

    /// <summary>Stops the timer with the window.</summary>
    /// <param name="e">The detach.</param>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _loadingTimer.Stop();
    }

    /// <summary>The scans, oldest first.</summary>
    public IReadOnlyList<ScanPoint> Points { get; set; } = Array.Empty<ScanPoint>();

    /// <summary>The scans, by their place in <see cref="Points"/>, that are still kept whole and can be compared with; their dots
    /// are filled and answer a click.</summary>
    public IReadOnlySet<int> Pickable { get; set; } = new HashSet<int>();

    /// <summary>Raised with a scan's place in <see cref="Points"/> when its dot is clicked.</summary>
    public event Action<int>? Picked;

    /// <summary>When the scan that is compared against was made; its dot and the last one are marked. Null marks only the last.</summary>
    public DateTime? ComparedUtc { get; set; }

    /// <summary>The line and the rings of the dots.</summary>
    public static readonly StyledProperty<IBrush?> LineProperty = AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(Line));
    /// <summary>The faint lines across the chart at its top, middle and bottom.</summary>
    public static readonly StyledProperty<IBrush?> RuleProperty = AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(Rule));
    /// <summary>The marked dots and the band between them.</summary>
    public static readonly StyledProperty<IBrush?> MarkProperty = AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(Mark));
    /// <summary>What is behind the chart, which fills the dots that are not marked.</summary>
    public static readonly StyledProperty<IBrush?> GroundProperty = AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(Ground));

    /// <summary>Redraws when a brush changes, so the chart follows the theme.</summary>
    static HistoryChart()
    {
        AffectsRender<HistoryChart>(LineProperty, RuleProperty, MarkProperty, GroundProperty);
    }

    /// <summary>The line and the rings of the dots.</summary>
    public IBrush? Line
    {
        get => GetValue(LineProperty);
        set => SetValue(LineProperty, value);
    }

    /// <summary>The faint lines across the chart at its top, middle and bottom.</summary>
    public IBrush? Rule
    {
        get => GetValue(RuleProperty);
        set => SetValue(RuleProperty, value);
    }

    /// <summary>The marked dots and the band between them.</summary>
    public IBrush? Mark
    {
        get => GetValue(MarkProperty);
        set => SetValue(MarkProperty, value);
    }

    /// <summary>What is behind the chart, which fills the dots that are not marked.</summary>
    public IBrush? Ground
    {
        get => GetValue(GroundProperty);
        set => SetValue(GroundProperty, value);
    }

    /// <summary>Draws the rules, the band between the compared scans, the line and the dots.</summary>
    /// <param name="context">The drawing context.</param>
    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width - 2 * Inset;
        double height = Bounds.Height - 2 * Inset;
        if (width <= 0 || height <= 0 || Points.Count == 0)
        {
            return;
        }
        // Drawn so the whole chart answers the pointer, not only where there is ink.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));

        if (Rule is not null)
        {
            var rule = new Pen(Rule, 1);
            for (int i = 0; i <= 2; i++)
            {
                double y = Math.Round(Inset + height * i / 2) + 0.5;
                context.DrawLine(rule, new Point(0, y), new Point(Bounds.Width, y));
            }
        }

        List<Point> dots = Dots();
        int last = dots.Count - 1;
        int compared = ComparedIndex();
        if (Mark is not null && compared >= 0 && compared < last)
        {
            using (context.PushOpacity(0.12))
            {
                context.DrawRectangle(Mark, null, new Rect(dots[compared].X, 0, dots[last].X - dots[compared].X, Bounds.Height));
            }
        }

        if (Line is not null)
        {
            var line = new Pen(Line, 2);
            for (int i = 1; i < dots.Count; i++)
            {
                context.DrawLine(line, dots[i - 1], dots[i]);
            }
            for (int i = 0; i < dots.Count; i++)
            {
                if (i == last || i == compared || i == _loading)
                {
                    context.DrawEllipse(Mark ?? Line, null, dots[i], MarkRadius, MarkRadius);
                }
                else
                {
                    // Filled when the scan is still kept and can be compared with; hollow when only its size is remembered.
                    context.DrawEllipse(Pickable.Contains(i) ? Line : Ground, line, dots[i], DotRadius, DotRadius);
                }
            }
            if (_loading >= 0 && _loading < dots.Count)
            {
                // A ring that leaves the dot and fades, again and again: the click landed and the scan is being read.
                double along = Motion ? _loadingClock.Elapsed.TotalSeconds / LoadingSeconds % 1 : 0.6;
                using (context.PushOpacity(Motion ? 1 - along : 0.8))
                {
                    double radius = MarkRadius + (LoadingReach - MarkRadius) * along;
                    context.DrawEllipse(null, new Pen(Mark ?? Line, 2), dots[_loading], radius, radius);
                }
            }
        }
    }

    /// <summary>Where each scan's dot is drawn.</summary>
    /// <returns>One point per scan, in the control's coordinates; empty before the control has a size.</returns>
    private List<Point> Dots()
    {
        double width = Bounds.Width - 2 * Inset;
        double height = Bounds.Height - 2 * Inset;
        if (width <= 0 || height <= 0)
        {
            return new List<Point>();
        }

        return ScanHistory.Plot(Points, width, height).Select(dot => new Point(Inset + dot.X, Inset + dot.Y)).ToList();
    }

    /// <summary>The scan whose dot is under a point, when it can be compared with.</summary>
    /// <param name="at">A point in the control's coordinates.</param>
    /// <returns>The nearest pickable scan within reach, or -1.</returns>
    private int PickableAt(Point at)
    {
        List<Point> dots = Dots();
        int nearest = -1;
        double best = PickReach * PickReach;
        for (int i = 0; i < dots.Count; i++)
        {
            double across = dots[i].X - at.X;
            double down = dots[i].Y - at.Y;
            double distance = across * across + down * down;
            if (Pickable.Contains(i) && distance <= best)
            {
                best = distance;
                nearest = i;
            }
        }

        return nearest;
    }

    /// <summary>Shows a hand over a dot that can be clicked.</summary>
    /// <param name="e">The move.</param>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Cursor = _loading < 0 && PickableAt(e.GetPosition(this)) >= 0 ? _hand : null;
    }

    /// <summary>Raises <see cref="Picked"/> for the dot under the press.</summary>
    /// <param name="e">The press.</param>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        int picked = _loading >= 0 ? -1 : PickableAt(e.GetPosition(this));
        if (picked >= 0)
        {
            Picked?.Invoke(picked);
            e.Handled = true;
        }
    }

    /// <summary>The scan that is compared against, found by its time.</summary>
    /// <returns>Its place in <see cref="Points"/>, or -1 when it is not in the history.</returns>
    private int ComparedIndex()
    {
        if (ComparedUtc is not { } comparedUtc)
        {
            return -1;
        }
        for (int i = 0; i < Points.Count; i++)
        {
            if (Math.Abs((Points[i].ScannedUtc - comparedUtc).TotalSeconds) < 1)
            {
                return i;
            }
        }

        return -1;
    }
}
