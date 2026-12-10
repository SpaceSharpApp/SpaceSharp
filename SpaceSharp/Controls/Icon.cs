using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Util;
using Path = Avalonia.Controls.Shapes.Path;

namespace SpaceSharp.Controls;

/// <summary>Draws an icon from Themes/Icons.axaml at any size.</summary>
/// <remarks>Geometry is on a 24 x 24 grid, stroked 2 units wide with round caps and joins (Lucide style). While the app's own icon set is
/// in use (<see cref="IconSet"/>), a glyph that has a drawing there is drawn from it instead: several paths in up to three tones.</remarks>
public sealed class Icon : Viewbox
{
    /// <summary>The path geometry drawn; null draws nothing.</summary>
    public static readonly StyledProperty<Geometry?> GlyphProperty = AvaloniaProperty.Register<Icon, Geometry?>(nameof(Glyph));
    /// <summary>The stroke brush, shared with TextElement.Foreground so the icon inherits its parent's text color.</summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Icon>();
    /// <summary>Stroke width in 24-unit grid units; 2 is the Lucide default.</summary>
    public static readonly StyledProperty<double> StrokeWidthProperty = AvaloniaProperty.Register<Icon, double>(nameof(StrokeWidth), 2.0);
    /// <summary>True fills the geometry with the foreground instead of stroking it, for silhouettes that must read at small sizes.</summary>
    public static readonly StyledProperty<bool> FilledProperty = AvaloniaProperty.Register<Icon, bool>(nameof(Filled));

    /// <summary>The brush of the own set's amber details; it follows the theme's amber-for-text.</summary>
    public static readonly StyledProperty<IBrush?> AccentBrushProperty = AvaloniaProperty.Register<Icon, IBrush?>(nameof(AccentBrush));

    /// <summary>The text color of amber surfaces. An icon drawn in it sits on amber, where an amber detail would not show.</summary>
    public static readonly StyledProperty<IBrush?> OnAccentBrushProperty = AvaloniaProperty.Register<Icon, IBrush?>(nameof(OnAccentBrush));

    /// <summary>How strongly the quiet tone is drawn, as a share of the main tone.</summary>
    private const double QuietOpacity = 0.55;

    private readonly Path _path;
    private readonly Panel _layers = new() { Width = 24, Height = 24 };

    /// <summary>A 14 x 14 icon with no glyph; set <see cref="Glyph"/> and the size afterwards. Not hit-testable, so clicks fall through to
    /// the parent.</summary>
    public Icon()
    {
        FlowDirection = FlowDirection.LeftToRight;
        Width = 14;
        Height = 14;
        _path = new Path
        {
            Width = 24,
            Height = 24,
            StrokeThickness = 2,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.None
        };
        _path.Bind(Shape.StrokeProperty, this.GetObservable(ForegroundProperty));
        _path.Bind(Path.DataProperty, this.GetObservable(GlyphProperty));
        _path.Bind(Shape.StrokeThicknessProperty, this.GetObservable(StrokeWidthProperty));
        Child = _path;
        IsHitTestVisible = false;
        Bind(AccentBrushProperty, this.GetResourceObservable("Link"));
        Bind(OnAccentBrushProperty, this.GetResourceObservable("AccentText"));
    }

    /// <summary>The text color of amber surfaces.</summary>
    public IBrush? OnAccentBrush
    {
        get => GetValue(OnAccentBrushProperty); set => SetValue(OnAccentBrushProperty, value);
    }

    /// <summary>The brush of the own set's amber details.</summary>
    public IBrush? AccentBrush
    {
        get => GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value);
    }

    /// <summary>The geometry to draw.</summary>
    public Geometry? Glyph
    {
        get => GetValue(GlyphProperty); set => SetValue(GlyphProperty, value);
    }

    /// <summary>The stroke brush; null (the default) inherits the surrounding text color.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Stroke width on the 24-unit grid; it scales with the icon, so 2 stays visually the same at any size.</summary>
    public double StrokeWidth
    {
        get => GetValue(StrokeWidthProperty); set => SetValue(StrokeWidthProperty, value);
    }

    /// <summary>True draws the glyph as a filled silhouette (holes cut where the path overlaps itself) instead of outlines.</summary>
    public bool Filled
    {
        get => GetValue(FilledProperty); set => SetValue(FilledProperty, value);
    }

    /// <summary>Switches the path between stroked and filled when <see cref="Filled"/> or the foreground changes.</summary>
    /// <param name="change">The property that changed.</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FilledProperty || change.Property == ForegroundProperty || change.Property == StrokeWidthProperty)
        {
            _path.Fill = Filled ? Foreground : null;
            _path.StrokeThickness = Filled ? 0 : StrokeWidth;
        }
        if (change.Property == GlyphProperty || change.Property == FilledProperty || change.Property == ForegroundProperty
            || change.Property == StrokeWidthProperty || change.Property == AccentBrushProperty || change.Property == OnAccentBrushProperty
            || change.Property == IsEffectivelyEnabledProperty)
        {
            Redraw();
        }
    }

    /// <summary>Follows the icon set setting while the icon is on screen.</summary>
    /// <param name="e">The tree the icon joined.</param>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        IconSet.Changed += Redraw;
        Redraw();
    }

    /// <summary>Stops following the icon set setting.</summary>
    /// <param name="e">The tree the icon left.</param>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        IconSet.Changed -= Redraw;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Shows the glyph as the icon set in use draws it: the own set's paths when it has the icon, the single Lucide path
    /// otherwise. A filled silhouette always stays the single path.</summary>
    private void Redraw()
    {
        IReadOnlyList<IconLayer>? layers = Filled ? null : IconSet.LayersFor(Glyph);
        if (layers is null)
        {
            if (!ReferenceEquals(Child, _path))
            {
                _layers.Children.Clear();
                Child = _path;
            }
            return;
        }

        bool accented = AccentBrush is not null && IsEffectivelyEnabled && !IsOnAccent;
        _layers.Children.Clear();
        foreach (IconLayer layer in layers)
        {
            _layers.Children.Add(LayerPath(layer, accented));
        }
        if (!ReferenceEquals(Child, _layers))
        {
            Child = _layers;
        }
    }

    /// <summary>True when the icon is drawn in the text color of amber surfaces, which means it sits on one: an active toolbar button,
    /// the main button of a dialog.</summary>
    private bool IsOnAccent =>
        Foreground is ISolidColorBrush mine && OnAccentBrush is ISolidColorBrush onAccent && mine.Color == onAccent.Color;

    /// <summary>One path of an own-set icon, in its tone.</summary>
    /// <param name="layer">The path and how it is drawn.</param>
    /// <param name="accented">True draws the accent tone in amber; false draws it in the main tone.</param>
    /// <returns>The path, on the 24-unit grid.</returns>
    private Path LayerPath(IconLayer layer, bool accented)
    {
        IBrush? brush = layer.Tone == IconTone.Accent && accented ? AccentBrush : Foreground;
        var path = new Path
        {
            Data = IconSet.ShapeOf(layer),
            Width = 24,
            Height = 24,
            Stretch = Stretch.None,
            Opacity = layer.Tone == IconTone.Quiet ? QuietOpacity : 1
        };
        if (layer.Filled)
        {
            path.Fill = brush;
            return path;
        }
        path.Stroke = brush;
        path.StrokeThickness = StrokeWidth;
        path.StrokeLineCap = layer.End switch
        {
            IconEnd.Square => PenLineCap.Square,
            IconEnd.Flat => PenLineCap.Flat,
            _ => PenLineCap.Round
        };
        path.StrokeJoin = layer.Corner switch
        {
            IconCorner.Sharp => PenLineJoin.Miter,
            IconCorner.Cut => PenLineJoin.Bevel,
            _ => PenLineJoin.Round
        };
        return path;
    }
}

/// <summary>Looks up icon geometry by resource name.</summary>
public static class Icons
{
    /// <summary>Looks up an icon's geometry in the application resources.</summary>
    /// <param name="name">The icon name without the "Icon." prefix, as listed in Themes/Icons.axaml (for example "Folder").</param>
    /// <returns>The shared geometry, or null when no application is running or no icon has that name.</returns>
    public static Geometry? Get(string name) => Application.Current?.FindResource("Icon." + name) as Geometry;

    /// <summary>Creates an icon element, vertically centered in its slot.</summary>
    /// <param name="name">The icon name without the "Icon." prefix; an unknown name gives an empty icon of the requested size.</param>
    /// <param name="size">Width and height in device-independent pixels.</param>
    /// <param name="foregroundKey">A theme brush resource key ("Text", "TextDim", "Accent") the stroke follows across theme changes, or
    /// null to inherit the parent's text color.</param>
    /// <param name="filled">True draws the glyph as a filled silhouette; false strokes it.</param>
    /// <returns>A new <see cref="Icon"/>; never null.</returns>
    public static Icon Make(string name, double size = 14, string? foregroundKey = null, bool filled = false)
    {
        var icon = new Icon { Glyph = Get(name), Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, Filled = filled };
        if (foregroundKey is not null && Application.Current is { } app)
        {
            icon.Bind(Icon.ForegroundProperty, app.GetResourceObservable(foregroundKey));
        }
        return icon;
    }

    /// <summary>Creates an icon followed by text, for menu items and buttons.</summary>
    /// <param name="name">The icon name without the "Icon." prefix.</param>
    /// <param name="text">The label shown to the right of the icon, already localized.</param>
    /// <param name="size">Icon width and height in device-independent pixels; the text keeps the inherited font size.</param>
    /// <returns>A horizontal panel with the icon, an 8 px gap and the text; the icon inherits the panel's text color.</returns>
    public static StackPanel WithText(string name, string text, double size = 15)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        panel.Children.Add(Make(name, size));
        panel.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }
}
