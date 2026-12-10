namespace SpaceSharp.Util;

/// <summary>The three tones an icon of the app's own set is drawn in.</summary>
public enum IconTone
{
    /// <summary>The icon's main lines, in the text color of where the icon sits.</summary>
    Main,
    /// <summary>A supporting part, in a quieter version of the main tone.</summary>
    Quiet,
    /// <summary>The one amber detail; drawn in the main tone on a disabled control and on an amber surface.</summary>
    Accent
}

/// <summary>How a stroked line ends.</summary>
public enum IconEnd
{
    /// <summary>A half circle past the end point.</summary>
    Round,
    /// <summary>Half a line width past the end point, square.</summary>
    Square,
    /// <summary>Cut off at the end point.</summary>
    Flat
}

/// <summary>How two segments of a stroked line meet.</summary>
public enum IconCorner
{
    /// <summary>Rounded.</summary>
    Round,
    /// <summary>A point.</summary>
    Sharp,
    /// <summary>The point cut off.</summary>
    Cut
}

/// <summary>One path of an icon: what it is drawn in and how.</summary>
/// <param name="Tone">The tone the path is drawn in.</param>
/// <param name="Filled">True fills the path; false strokes it two units wide.</param>
/// <param name="Path">The path data on the 24-unit grid, in SVG path syntax.</param>
/// <param name="End">How a stroked path's ends are drawn.</param>
/// <param name="Corner">How a stroked path's corners are drawn.</param>
public sealed record IconLayer(IconTone Tone, bool Filled, string Path, IconEnd End = IconEnd.Round, IconCorner Corner = IconCorner.Round);

/// <summary>The app's own icon set, "Facet": every icon as a short list of paths in up to three tones, back to front. The drawings are the
/// SVG files in .github/branding/icons; tools/make-facet-icons.py writes them into this class.</summary>
public static partial class FacetIcons
{
    /// <summary>The value of the IconSet setting that picks this set; it is also the name shown for it.</summary>
    public const string SetName = "SpaceSharp";
    /// <summary>The value of the IconSet setting that picks the Lucide icons.</summary>
    public const string LucideName = "Lucide";

    /// <summary>The names of the icons the set has, the same names as in Themes/Icons.axaml without the "Icon." prefix.</summary>
    public static IReadOnlyCollection<string> Names => Layers.Keys;

    /// <summary>Whether a value of the IconSet setting means this set; anything but "Lucide" does.</summary>
    /// <param name="setting">The setting as stored.</param>
    /// <returns>True for the app's own set.</returns>
    public static bool IsChosen(string? setting) => !string.Equals(setting, LucideName, StringComparison.OrdinalIgnoreCase);

    /// <summary>An icon's paths, back to front.</summary>
    /// <param name="name">The icon name without the "Icon." prefix.</param>
    /// <returns>The paths, or null when the set has no icon of that name.</returns>
    public static IReadOnlyList<IconLayer>? Find(string name) => Layers.TryGetValue(name, out IconLayer[]? layers) ? layers : null;
}
