using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SpaceSharp.Models;

namespace SpaceSharp.Controls;

/// <summary>Marks the boxes of items that have been set aside, which is how the map shows what is in the basket: the color is taken
/// out of the box, it is hatched like something crossed off a plan, and an amber tag with the basket sits in its corner.</summary>
public partial class TreemapControl
{
    /// <summary>A neutral gray that takes the color out of a box on either theme while its label stays readable.</summary>
    private static readonly IBrush AsideVeil = new ImmutableSolidColorBrush(Color.FromArgb(0xB8, 0x6E, 0x76, 0x81));
    /// <summary>The hatching: thin slanted lines, dark enough to show on the gray and light enough to leave the label readable.</summary>
    private static readonly IPen AsideHatchPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(0x38, 0x0D, 0x11, 0x17)), 1);
    /// <summary>The distance between two hatch lines, in pixels.</summary>
    private const double AsideHatchStep = 9;
    /// <summary>The tag in the box's corner: the brand amber, the same in every theme, since it is the one color the grayed box has.</summary>
    private static readonly IBrush AsideTagFill = new ImmutableSolidColorBrush(Color.FromRgb(0xF5, 0xB8, 0x2E));
    private static readonly IBrush AsideTagShadow = new ImmutableSolidColorBrush(Color.FromArgb(0x59, 0, 0, 0));
    private static readonly IPen AsideTagPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0x1C, 0x15, 0x00)), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    /// <summary>The smallest box side, in pixels, that still gets the tag; smaller boxes are only grayed and hatched.</summary>
    private const double AsideMarkMinSide = 40;
    /// <summary>The smallest box side that is hatched; in a smaller box the lines would only be noise.</summary>
    private const double AsideHatchMinSide = 14;
    /// <summary>The icon geometries are drawn on a 24-unit grid.</summary>
    private const double IconGrid = 24;

    private readonly HashSet<FsNode> _aside = new();

    /// <summary>Sets which items are drawn grayed, hatched and tagged with the basket; a folder covers everything in it.</summary>
    /// <param name="nodes">The items set aside, replacing the previous ones; items that are not laid out are simply not drawn.</param>
    public void SetAside(IEnumerable<FsNode> nodes)
    {
        _aside.Clear();
        _aside.UnionWith(nodes);
        DrawOverlay();
    }

    /// <summary>Paints the gray veil, the hatching and the basket tag over every set-aside box that is on screen. The tag sits in the
    /// box's top corner at the end of the line, clear of the file's icon and name in the middle.</summary>
    /// <param name="dc">The overlay layer's drawing context; called before the hover and selection frames, so those stay on top.</param>
    private void DrawAside(DrawingContext dc)
    {
        if (_aside.Count == 0)
        {
            return;
        }

        Geometry? mark = Icons.Get("Basket");
        foreach (FsNode node in _aside)
        {
            if (!_index.TryGetValue(node, out TreemapItem item))
            {
                continue;
            }
            Rect box = FrameRect(item.Bounds, 0);
            if (box.IsBlank())
            {
                continue;
            }
            var shape = new RoundedRect(box, FrameRadius(box));
            dc.DrawRectangle(AsideVeil, null, shape);

            double side = Math.Min(box.Width, box.Height);
            if (side >= AsideHatchMinSide)
            {
                // Lines rising to the right at 45 degrees, clipped to the box's own rounded shape.
                using (dc.PushClip(shape))
                {
                    for (double x = box.Left - box.Height; x < box.Right; x += AsideHatchStep)
                    {
                        dc.DrawLine(AsideHatchPen, new Point(x, box.Bottom), new Point(x + box.Height, box.Top));
                    }
                }
            }
            if (mark is null || side < AsideMarkMinSide)
            {
                continue;
            }

            // The tag: a rounded amber square with the basket in it, larger on a larger box, with a soft shadow under it.
            double tag = Math.Clamp(side / 4, 20, 30);
            double inset = Math.Clamp(side / 12, 5, 9);
            var tagBox = new Rect(box.Right - inset - tag, box.Top + inset, tag, tag);
            double radius = tag / 4.5;
            dc.DrawRectangle(AsideTagShadow, null, new RoundedRect(tagBox.Translate(new Vector(0, 1.5)), radius));
            dc.DrawRectangle(AsideTagFill, null, new RoundedRect(tagBox, radius));

            double icon = tag * 0.62;
            double scale = icon / IconGrid;
            Matrix place = Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(tagBox.Center.X - icon / 2, tagBox.Center.Y - icon / 2);
            using (dc.PushTransform(place))
            {
                dc.DrawGeometry(null, AsideTagPen, mark);
            }
        }
    }
}
