using Avalonia;
using SpaceSharp.Models;

namespace SpaceSharp.Controls;

/// <summary>What a box's fill color says about the node it shows.</summary>
public enum ColorMode
{
    /// <summary>One hue per top-level folder, lighter with each level.</summary>
    ByBranch,
    /// <summary>One color per nesting level.</summary>
    ByDepth,
    /// <summary>Files by type, folders neutral.</summary>
    ByFileType
}

/// <summary>How the map draws its boxes.</summary>
public enum MapStyle
{
    /// <summary>Square boxes, the grid, and a name with the size under it: the map as it has always been.</summary>
    Classic,
    /// <summary>Rounded boxes with a gap around each, the file's own icon, and labels that shrink with the box: name, then size and date.</summary>
    Modern
}

/// <summary>How file boxes are shaded.</summary>
public enum ShadingLook
{
    /// <summary>Flat colors.</summary>
    Off,
    /// <summary>A one-pixel rim on every box, light on the lit side and dark opposite, like raised tiles.</summary>
    Edges,
    /// <summary>Brightest in the middle, darkening toward the edges.</summary>
    Pillow,
    /// <summary>Light from the top of each box that fades out on the way down.</summary>
    Sheen,
    /// <summary>Files lifted off their folder with a shadow under them; folders can be drawn as trays.</summary>
    Layers,
    /// <summary>One even slope of light across each box, from the lit side to the dark one.</summary>
    SideLight
}

/// <summary>How a folder's children share its area.</summary>
public enum MapLayout
{
    /// <summary>The treemap: each child's box is as large as its share of the bytes.</summary>
    BySize,
    /// <summary>Folders keep their share, but the files in a folder split theirs evenly, so every file is drawn the same size.</summary>
    Uniform
}

/// <summary>How many small items the map draws before grouping or hiding them; each step scales the size thresholds in <see
/// cref="TreemapControl"/>.</summary>
public enum MapDensity
{
    /// <summary>Fewest boxes: children below 2.5 times the normal area are grouped and the minimum box side is doubled to 8 px.</summary>
    Sparse,
    /// <summary>The reference thresholds (a 4 px minimum box side, groups below 30 x 22 reference pixels).</summary>
    Normal,
    /// <summary>More boxes: a 2 px minimum side and groups only below 40% of the normal area.</summary>
    Dense,
    /// <summary>Boxes down to 1 px, groups only below 12% of the normal area. The most the map draws: laying out every child of a
    /// folder with a hundred thousand of them (the "Everything" option, until 3.0) only gave a field of dots.</summary>
    Maximum
}

/// <summary>One box of the laid-out map: the node it shows and where it is drawn.</summary>
/// <param name="Node">The node drawn in this box (deepest folder of a collapsed chain).</param>
/// <param name="Bounds">Where the box is drawn, in control pixels; may extend outside the viewport when zoomed in.</param>
/// <param name="Depth">Nesting level from the root, which is 0; picks the shading's strength and the color by depth.</param>
/// <param name="HasHeader">True when the box is a folder or group wide and tall enough to carry a title bar.</param>
/// <param name="ChainTop">First folder of a collapsed single-child chain, or null.</param>
/// <param name="Branch">Index of the top-level folder this item belongs to (0 for the root).</param>
/// <param name="FlushRight">The box ends at its container's right content edge and draws no grid line there.</param>
/// <param name="FlushBottom">Same for the bottom edge.</param>
/// <param name="GroupLevel">0 outside a group; a group box is 1, a group inside a group 2, and their members carry their group's level.</param>
public readonly record struct TreemapItem(
    FsNode Node,
    Rect Bounds,
    int Depth,
    bool HasHeader,
    FsNode? ChainTop,
    int Branch,
    bool FlushRight = true,
    bool FlushBottom = true,
    int GroupLevel = 0);

/// <summary>Rectangle helpers for the map; an empty (zero-size) rectangle stands for "nothing to draw".</summary>
internal static class Rects
{
    /// <summary>The rectangle every helper returns for "nothing": zero size at the origin.</summary>
    public static readonly Rect Empty = default;

    /// <summary>True when the rectangle has no area (zero or negative width or height), so it cannot be drawn or hit.</summary>
    /// <param name="rect">Any rectangle in any coordinate space.</param>
    /// <returns>True for a degenerate rectangle, including <see cref="Empty"/>.</returns>
    public static bool IsBlank(this Rect rect) => rect.Width <= 0 || rect.Height <= 0;

    /// <summary>The overlap of two rectangles.</summary>
    /// <param name="first">One rectangle; order does not matter.</param>
    /// <param name="second">The other rectangle, in the same coordinate space.</param>
    /// <returns>The common area, or <see cref="Empty"/> when they only touch or do not overlap.</returns>
    public static Rect Intersect(Rect first, Rect second)
    {
        double left = Math.Max(first.X, second.X);
        double top = Math.Max(first.Y, second.Y);
        double right = Math.Min(first.Right, second.Right);
        double bottom = Math.Min(first.Bottom, second.Bottom);
        return right > left && bottom > top ? new Rect(left, top, right - left, bottom - top) : Empty;
    }

    /// <summary>True when the two rectangles share any area; edges that only touch do not count.</summary>
    /// <param name="rect">One rectangle.</param>
    /// <param name="other">The other rectangle, in the same coordinate space.</param>
    /// <returns>True when <see cref="Intersect"/> would return a non-empty rectangle.</returns>
    public static bool IntersectsWith(this Rect rect, Rect other) =>
        rect.X < other.Right && other.X < rect.Right && rect.Y < other.Bottom && other.Y < rect.Bottom;
}
