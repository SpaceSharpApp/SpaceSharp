using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Controls;

/// <summary>The map's marks for the items the user has written a note on.</summary>
public partial class TreemapControl
{
    /// <summary>The smallest box side, in pixels, that still gets a mark.</summary>
    private const double NoteMarkMinSide = 30;
    /// <summary>The narrowest folder title bar, in pixels, that gives up room for a mark before the name.</summary>
    private const double NoteMarkMinHeader = 60;
    /// <summary>The mark's line, on the 24-unit grid the icons are drawn on.</summary>
    private static readonly IPen NoteMarkEdge = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0x0D, 0x11, 0x17)), 2.2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    // A sheet of paper with a folded corner, the same picture as the Note icon in the menu and the hover card.
    private static Geometry? _noteSheet;
    private static Geometry? _noteFold;

    private readonly Dictionary<FsNode, NoteTag> _noted = new();

    /// <summary>A tag's color, the same on the map and in the side panel: green to keep, orange for what can go, a pale amber for
    /// ask first. The three also differ in lightness, so they can be told apart without color.</summary>
    /// <param name="tag">The tag.</param>
    /// <returns>The color.</returns>
    public static Color NoteColor(NoteTag tag) => tag switch
    {
        NoteTag.Keep => Color.FromRgb(0x7F, 0xBF, 0x8E),
        NoteTag.CanGo => Color.FromRgb(0xF0, 0x8A, 0x5D),
        _ => Color.FromRgb(0xE2, 0xC0, 0x62)
    };

    /// <summary>Sets which items carry a note mark, and in which tag's color.</summary>
    /// <param name="notes">The noted items with their tags, replacing the previous ones; items that are not laid out are simply not drawn.</param>
    public void SetNotes(IReadOnlyDictionary<FsNode, NoteTag> notes)
    {
        _noted.Clear();
        foreach ((FsNode node, NoteTag tag) in notes)
        {
            _noted[node] = tag;
        }
        // A noted folder's name moves over to make room for the mark, so the boxes are drawn again too.
        _mapLayer.InvalidateVisual();
        DrawOverlay();
    }

    /// <summary>The side of the mark in a folder's title bar.</summary>
    private double NoteMarkHeaderSize => Math.Clamp(HeaderHeight - 6, 9, 14);

    /// <summary>How much of a noted folder's title bar the mark takes before the name: none when the folder has no note or its bar
    /// is too narrow, in which case the mark goes in the corner of the box like a file's.</summary>
    /// <param name="item">The folder's box. A box that shows a chain of folders counts as noted when any folder in the chain is.</param>
    /// <param name="barWidth">The title bar's width.</param>
    /// <returns>The room in pixels, the mark and the gap after it.</returns>
    private double NoteMarkRoom(TreemapItem item, double barWidth) =>
        barWidth >= NoteMarkMinHeader && IsNoted(item) ? NoteMarkHeaderSize + 5 : 0;

    /// <summary>Whether a box carries a note: on its own folder, or on a folder merged into the chain its title bar names.</summary>
    /// <param name="item">The box.</param>
    /// <returns>True when the folder or one of the chain's folders above it has a note.</returns>
    private bool IsNoted(TreemapItem item)
    {
        for (FsNode? folder = item.Node; folder is not null; folder = folder.Parent)
        {
            if (_noted.ContainsKey(folder))
            {
                return true;
            }
            if (item.ChainTop is null || ReferenceEquals(folder, item.ChainTop))
            {
                break;
            }
        }
        return false;
    }

    /// <summary>Draws a note icon in the tag's color on every noted item that is on screen and large enough: before the name in a
    /// folder's title bar, and in the top corner at the start of the line on a file, the corner the basket's tag does not use.</summary>
    /// <param name="dc">The overlay layer's drawing context.</param>
    private void DrawNotes(DrawingContext dc)
    {
        foreach ((FsNode node, NoteTag tag) in _noted)
        {
            if (!_index.TryGetValue(node, out TreemapItem item))
            {
                continue;
            }
            Rect box = FrameRect(item.Bounds, 0);
            double side = Math.Min(box.Width, box.Height);
            if (box.IsBlank() || side < NoteMarkMinSide)
            {
                continue;
            }

            if (item.HasHeader && NoteMarkRoom(item, box.Width) > 0)
            {
                // A title bar cut off at the left edge keeps its mark at the visible edge, with its name.
                double size = NoteMarkHeaderSize;
                DrawNoteMark(dc, Math.Max(box.X, 0) + 4, box.Y + (HeaderHeight - size) / 2, size, tag);
                continue;
            }

            double corner = Math.Clamp(side / 5, 12, 16);
            double inset = Math.Clamp(side / 12, 4, 8);
            DrawNoteMark(dc, box.X + inset, box.Y + inset, corner, tag);
        }
    }

    /// <summary>Draws one note icon: the sheet filled in the tag's color, with a dark line around it and along its fold.</summary>
    /// <param name="dc">The drawing context.</param>
    /// <param name="x">The icon's left edge.</param>
    /// <param name="y">The icon's top edge.</param>
    /// <param name="size">The icon's side in pixels.</param>
    /// <param name="tag">The note's tag, which gives the color.</param>
    private static void DrawNoteMark(DrawingContext dc, double x, double y, double size, NoteTag tag)
    {
        _noteSheet ??= Geometry.Parse("M16 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V8Z");
        _noteFold ??= Geometry.Parse("M15 3v4a2 2 0 0 0 2 2h4");
        double unit = size / 24;
        using (dc.PushTransform(Matrix.CreateScale(unit, unit) * Matrix.CreateTranslation(x, y)))
        {
            dc.DrawGeometry(new ImmutableSolidColorBrush(NoteColor(tag)), NoteMarkEdge, _noteSheet);
            dc.DrawGeometry(null, NoteMarkEdge, _noteFold);
        }
    }
}
