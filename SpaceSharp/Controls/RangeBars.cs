using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Reactive;
using SpaceSharp.Util;

namespace SpaceSharp.Controls;

/// <summary>A small bar chart with a range picked on it: one bar per class of a scan's files, and under the bars a track with two
/// handles. The bars between the handles are lit, the rest are gray, so the chart shows where the data is and the handles what
/// part of it the filter keeps.</summary>
/// <remarks>A handle stands on a place: 0 is the left end, 1 the edge after the first bar, up to the bar count at the right end.
/// The low handle is always left of the high one. The handles are dragged, a click on the track brings the nearer one over, and
/// with the keyboard Left and Right move the low handle and Shift with them the high one.</remarks>
public sealed class RangeBars : Control
{
    private const double BarsHeight = 56;
    private const double BarGap = 3;
    private const double TrackY = BarsHeight + 9;
    private const double HandleWidth = 14;
    private const double HandleHeight = 16;
    private const double LabelY = TrackY + 13;
    /// <summary>Room at each side so a handle at an end is drawn whole.</summary>
    private const double SidePad = HandleWidth / 2;

    private IReadOnlyList<double> _values = Array.Empty<double>();
    private IReadOnlyList<(int Place, string Text)> _labels = Array.Empty<(int Place, string Text)>();
    private int _low;
    private int _high = 1;
    /// <summary>The handle a drag has hold of: 0 the low one, 1 the high one, -1 none.</summary>
    private int _dragging = -1;
    private IBrush? _bar;

    /// <summary>Raised with the two handles' places when the user moves one; not raised by <see cref="SetRange"/>.</summary>
    public event Action<int, int>? RangeChanged;

    /// <summary>Creates the chart at its one height.</summary>
    public RangeBars()
    {
        Height = LabelY + 16;
        // Drawn with coordinates, so it does not mirror in a right-to-left language.
        FlowDirection = FlowDirection.LeftToRight;
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.Hand);
        // Redrawn when the theme changes.
        foreach (string key in new[] { "Accent", "Stroke", "TextDim", "Panel" })
        {
            this.GetResourceObservable(key).Subscribe(new AnonymousObserver<object?>(_ => InvalidateVisual()));
        }
        // The ring around the handles comes and goes with the focus.
        GotFocus += (_, _) => InvalidateVisual();
        LostFocus += (_, _) => InvalidateVisual();
    }

    /// <summary>The bars' heights, one per class, left to right; any unit, as only their proportions are drawn. Empty draws
    /// the track and the handles alone, as while the scan is still being added up.</summary>
    public IReadOnlyList<double> Values
    {
        get => _values;
        set
        {
            _values = value;
            InvalidateVisual();
        }
    }

    /// <summary>How many classes the chart has when it has no values yet, so the handles have places to stand on.</summary>
    public int BarCount { get; set; } = 1;

    /// <summary>The words under the track, each at a place.</summary>
    public IReadOnlyList<(int Place, string Text)> Labels
    {
        get => _labels;
        set
        {
            _labels = value;
            InvalidateVisual();
        }
    }

    /// <summary>The color of the bars between the handles.</summary>
    public IBrush? Bar
    {
        get => _bar;
        set
        {
            _bar = value;
            InvalidateVisual();
        }
    }

    /// <summary>The low handle's place.</summary>
    public int Low => _low;

    /// <summary>The high handle's place.</summary>
    public int High => _high;

    /// <summary>Moves the handles without raising <see cref="RangeChanged"/>.</summary>
    /// <param name="low">The low handle's place.</param>
    /// <param name="high">The high handle's place; kept right of the low one.</param>
    public void SetRange(int low, int high)
    {
        int count = Count;
        _low = Math.Clamp(low, 0, count - 1);
        _high = Math.Clamp(high, _low + 1, count);
        InvalidateVisual();
    }

    /// <summary>How many classes there are.</summary>
    private int Count => Math.Max(1, _values.Count > 0 ? _values.Count : BarCount);

    /// <summary>Where a place is across the control.</summary>
    /// <param name="place">The place, 0 to the class count.</param>
    /// <returns>The x coordinate.</returns>
    private double PlaceX(int place) => SidePad + (Bounds.Width - 2 * SidePad) * place / Count;

    /// <summary>The place nearest to a point.</summary>
    /// <param name="x">The point's x coordinate.</param>
    /// <returns>A place from 0 to the class count.</returns>
    private int PlaceAt(double x)
    {
        double width = Bounds.Width - 2 * SidePad;
        return width <= 0 ? 0 : Math.Clamp((int)Math.Round((x - SidePad) / width * Count), 0, Count);
    }

    /// <summary>Moves one handle to a place, keeping the two apart, and tells the page when that changed anything.</summary>
    /// <param name="handle">0 for the low handle, 1 for the high one.</param>
    /// <param name="place">Where to put it.</param>
    private void MoveHandle(int handle, int place)
    {
        int low = handle == 0 ? Math.Clamp(place, 0, _high - 1) : _low;
        int high = handle == 1 ? Math.Clamp(place, _low + 1, Count) : _high;
        if (low == _low && high == _high)
        {
            return;
        }
        _low = low;
        _high = high;
        InvalidateVisual();
        RangeChanged?.Invoke(_low, _high);
    }

    /// <summary>Takes hold of the handle nearer to the press and brings it to the press.</summary>
    /// <param name="e">The press.</param>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        double x = e.GetPosition(this).X;
        double toLow = Math.Abs(x - PlaceX(_low));
        double toHigh = Math.Abs(x - PlaceX(_high));
        // At equal distance the press's side decides, so two handles that stand together can still be pulled apart.
        _dragging = toLow < toHigh || (toLow == toHigh && x < PlaceX(_low)) ? 0 : 1;
        Focus();
        e.Pointer.Capture(this);
        MoveHandle(_dragging, PlaceAt(x));
        e.Handled = true;
    }

    /// <summary>Carries the held handle along.</summary>
    /// <param name="e">The move.</param>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging >= 0)
        {
            MoveHandle(_dragging, PlaceAt(e.GetPosition(this).X));
        }
    }

    /// <summary>Lets go of the handle.</summary>
    /// <param name="e">The release.</param>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragging = -1;
        e.Pointer.Capture(null);
    }

    /// <summary>Left and Right move the low handle one place; with Shift they move the high one. Home and End send that handle
    /// to its end.</summary>
    /// <param name="e">The key.</param>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int handle = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 1 : 0;
        int at = handle == 0 ? _low : _high;
        int? to = e.Key switch
        {
            Key.Left => at - 1,
            Key.Right => at + 1,
            Key.Home => 0,
            Key.End => Count,
            _ => null
        };
        if (to is { } place)
        {
            MoveHandle(handle, place);
            e.Handled = true;
        }
    }

    /// <summary>Draws the bars, the track with the lit stretch, the two handles and the words under them.</summary>
    /// <param name="context">The drawing context.</param>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double width = Bounds.Width - 2 * SidePad;
        if (width <= 0)
        {
            return;
        }
        IBrush stroke = this.ThemeBrush("Stroke", Brushes.Gray);
        IBrush accent = this.ThemeBrush("Accent", Brushes.Orange);
        IBrush dim = this.ThemeBrush("TextDim", Brushes.Gray);
        IBrush ground = this.ThemeBrush("Panel", Brushes.Black);
        IBrush lit = _bar ?? accent;

        // The whole control answers the pointer, not only where there is ink.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));

        int count = Count;
        double step = width / count;
        double largest = _values.Count > 0 ? _values.Max() : 0;
        for (int i = 0; i < _values.Count && largest > 0; i++)
        {
            // By the square root, so one huge class does not flatten the others to nothing; a class with anything in it shows.
            double height = _values[i] <= 0 ? 0 : Math.Max(3, BarsHeight * Math.Sqrt(_values[i] / largest));
            if (height <= 0)
            {
                continue;
            }
            var bar = new Rect(SidePad + i * step + BarGap / 2, BarsHeight - height, Math.Max(1, step - BarGap), height);
            bool inside = i >= _low && i < _high;
            using (context.PushOpacity(inside ? 1 : 0.45))
            {
                context.DrawRectangle(inside ? lit : dim, null, new RoundedRect(bar, 2));
            }
        }

        double lowX = PlaceX(_low);
        double highX = PlaceX(_high);
        context.DrawLine(new Pen(stroke, 2), new Point(SidePad, TrackY), new Point(SidePad + width, TrackY));
        context.DrawLine(new Pen(accent, 4), new Point(lowX, TrackY), new Point(highX, TrackY));
        foreach (double x in new[] { lowX, highX })
        {
            var handle = new Rect(x - HandleWidth / 2, TrackY - HandleHeight / 2, HandleWidth, HandleHeight);
            context.DrawRectangle(accent, new Pen(ground, 1.5), new RoundedRect(handle, 4));
        }
        if (IsFocused)
        {
            var ring = new Rect(lowX - HandleWidth / 2 - 3, TrackY - HandleHeight / 2 - 3, highX - lowX + HandleWidth + 6, HandleHeight + 6);
            context.DrawRectangle(null, new Pen(accent, 1), new RoundedRect(ring, 6));
        }

        var typeface = new Typeface(TextElement.GetFontFamily(this));
        foreach ((int place, string words) in _labels)
        {
            var text = new FormattedText(words, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 11, dim);
            // The words stay inside the control; the end ones shift inward rather than being cut off.
            double textX = Math.Clamp(PlaceX(place) - text.Width / 2, 0, Math.Max(0, Bounds.Width - text.Width));
            context.DrawText(text, new Point(textX, LabelY));
        }
    }
}
