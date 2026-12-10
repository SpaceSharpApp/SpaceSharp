using Avalonia.Media;
using SpaceSharp.Util;

namespace SpaceSharp.Controls;

/// <summary>Which icons the interface is drawn with: the app's own set or Lucide. Every <see cref="Icon"/> asks here whether its glyph has
/// a drawing in the app's own set, so no call site has to know which set is on.</summary>
public static class IconSet
{
    private static readonly Dictionary<IconLayer, Geometry> Shapes = new(ReferenceEqualityComparer.Instance);
    private static Dictionary<Geometry, IReadOnlyList<IconLayer>>? _byGlyph;

    /// <summary>Raised when the setting changes, so every icon on screen draws itself again.</summary>
    public static event Action? Changed;

    /// <summary>True while the app's own set is the one in use.</summary>
    public static bool IsOwn => FacetIcons.IsChosen(AppSettings.Current.IconSet);

    /// <summary>Tells every icon that the setting changed.</summary>
    public static void Refresh() => Changed?.Invoke();

    /// <summary>The own-set drawing for a glyph from Themes/Icons.axaml.</summary>
    /// <param name="glyph">The geometry an icon was given; the shared instance from the application resources.</param>
    /// <returns>The paths to draw, or null when Lucide is in use, the glyph is not from the icons file, or the own set has no such icon.</returns>
    public static IReadOnlyList<IconLayer>? LayersFor(Geometry? glyph)
    {
        if (glyph is null || !IsOwn)
        {
            return null;
        }
        if (_byGlyph is null)
        {
            // Asked before the application's resources exist, the table comes back empty; it is built again on the next call.
            Dictionary<Geometry, IReadOnlyList<IconLayer>> table = ByGlyph();
            if (table.Count == 0)
            {
                return null;
            }
            _byGlyph = table;
        }
        return _byGlyph.TryGetValue(glyph, out IReadOnlyList<IconLayer>? layers) ? layers : null;
    }

    /// <summary>The geometry of one path of an icon, parsed once and shared.</summary>
    /// <param name="layer">The path.</param>
    /// <returns>The geometry on the 24-unit grid.</returns>
    public static Geometry ShapeOf(IconLayer layer)
    {
        if (!Shapes.TryGetValue(layer, out Geometry? shape))
        {
            shape = Geometry.Parse(layer.Path);
            Shapes[layer] = shape;
        }
        return shape;
    }

    /// <summary>The icons file's geometries, each with its own-set drawing. The resources hand out one shared geometry per icon, so the
    /// instance itself is the key.</summary>
    /// <returns>The table; empty while no application is running.</returns>
    private static Dictionary<Geometry, IReadOnlyList<IconLayer>> ByGlyph()
    {
        var table = new Dictionary<Geometry, IReadOnlyList<IconLayer>>(ReferenceEqualityComparer.Instance);
        foreach (string name in FacetIcons.Names)
        {
            if (Icons.Get(name) is { } glyph && FacetIcons.Find(name) is { } layers)
            {
                table[glyph] = layers;
            }
        }
        return table;
    }
}
