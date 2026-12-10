using SpaceSharp.Layout;
using SpaceSharp.Models;

namespace SpaceSharp.Services;

/// <summary>The report's two pictures: the map of the scan on the opening page and the dark cover.</summary>
public sealed partial class DriveReportLayout
{
    /// <summary>The hues of Earth, the app's default palette on the light theme, so the map prints as it looks on a light screen.</summary>
    private static readonly uint[] MapHues =
    {
        0xA47551, 0xC2A878, 0x8B9A6B, 0x6E8B8B, 0xB5856B, 0x9C8A5A, 0x7E9A7E, 0xC9A86A, 0x8A7A6A, 0xA89A7A, 0x6F8F7F, 0xB39468
    };

    /// <summary>How far the boxes inside a folder are lightened, in turn, so neighbors differ.</summary>
    private static readonly double[] MapTints = { 0.34, 0.48, 0.41, 0.55 };

    /// <summary>The brand's signature map: 16 boxes on a grid 12 wide and 6 high, as x, y, width, height and color, in the order
    /// and the Canyon hues .github/branding/README.md gives. It is stretched to its place and never rearranged.</summary>
    private static readonly (double X, double Y, double Width, double Height, uint Color)[] SignatureMap =
    {
        (0, 0, 4.5, 3.6, 0xF5B82E), (0, 3.6, 4.5, 2.4, 0x5E86A8), (4.5, 0, 3, 2.2, 0x7A8F5A), (7.5, 0, 2.5, 2.2, 0xB8553A),
        (10, 0, 2, 1.2, 0x8A5A7E), (10, 1.2, 2, 1, 0x6B6FA8), (4.5, 2.2, 2.2, 2, 0x3F8F8A), (6.7, 2.2, 1.8, 2, 0x4F7F6A),
        (8.5, 2.2, 2.1, 1.6, 0xB56A7E), (10.6, 2.2, 1.4, 1.6, 0x9A5F45), (4.5, 4.2, 2.5, 1.8, 0xC97B4A), (7, 4.2, 1.5, 1.8, 0xA8924F),
        (8.5, 3.8, 1.9, 2.2, 0xD2A65A), (10.4, 3.8, 1.6, 1.1, 0x30363D), (10.4, 4.9, 0.8, 1.1, 0x30363D), (11.2, 4.9, 0.8, 1.1, 0x21262D)
    };

    private const uint MapInk = 0x111111;
    private const double MapTextSize = 9;
    private const double MapTitleHeight = 14;

    /// <summary>Draws the map: the largest items as boxes sized by their bytes, the large folders opened one level.</summary>
    /// <param name="x">The map's left edge.</param>
    /// <param name="y">The map's top.</param>
    /// <param name="width">The map's width.</param>
    /// <param name="height">The map's height.</param>
    private void Map(double x, double y, double width, double height)
    {
        Squarified(_report.Map, new LayoutRect(x, y, width, height), (item, bounds, index) =>
        {
            LayoutRect box = Inset(bounds, 0.75);
            if (box.IsEmpty)
            {
                return;
            }

            uint hue = MapHues[index % MapHues.Length];
            bool opened = item.Children.Count > 0 && box.Width >= 70 && box.Height >= 50;
            if (!opened)
            {
                _page.Add(new ReportBox(box.X, box.Y, box.Width, box.Height, Blend(hue, Paper, 0.3)));
                BoxLabel(box, item);
                return;
            }

            // A folder: its hue as the frame, its name in a strip along the top, its contents inside in lighter tints.
            _page.Add(new ReportBox(box.X, box.Y, box.Width, box.Height, hue));
            double titleBaseline = box.Y + (MapTitleHeight + MapTextSize * CapHeight) / 2;
            string title = Fit(item.Name, ReportFont.Bold, MapTextSize, box.Width - 8);
            Label(box.X + 4, titleBaseline, title, ReportFont.Bold, MapTextSize, MapInk);
            string size = DriveReportText.Size(item.Bytes);
            double afterTitle = box.X + 4 + Width(title, ReportFont.Bold, MapTextSize) + 6;
            if (afterTitle + Width(size, ReportFont.Regular, MapTextSize) <= box.Right - 4)
            {
                Label(afterTitle, titleBaseline, size, ReportFont.Regular, MapTextSize, MapInk);
            }

            var inner = new LayoutRect(box.X + 2, box.Y + MapTitleHeight, box.Width - 4, box.Height - MapTitleHeight - 2);
            Squarified(item.Children, inner, (child, childBounds, childIndex) =>
            {
                LayoutRect childBox = Inset(childBounds, 0.6);
                if (childBox.IsEmpty)
                {
                    return;
                }

                _page.Add(new ReportBox(childBox.X, childBox.Y, childBox.Width, childBox.Height, Blend(hue, Paper, MapTints[childIndex % MapTints.Length])));
                BoxLabel(childBox, child);
            });
        });
    }

    /// <summary>Lays boxes out as a squarified treemap and hands each one its rectangle.</summary>
    /// <param name="items">The boxes; ones without a size are left out.</param>
    /// <param name="bounds">The rectangle to fill.</param>
    /// <param name="place">Called once per box with its rectangle and its position in <paramref name="items"/>.</param>
    private static void Squarified(IReadOnlyList<ReportMapItem> items, LayoutRect bounds, Action<ReportMapItem, LayoutRect, int> place)
    {
        // The layout works on tree nodes, so each box gets a stand-in node that carries its size.
        var placed = new Dictionary<FsNode, (ReportMapItem Item, int Index)>(ReferenceEqualityComparer.Instance);
        var nodes = new List<FsNode>();
        for (int index = 0; index < items.Count; index++)
        {
            if (items[index].Bytes <= 0)
            {
                continue;
            }

            var node = new FsNode(items[index].Name, NodeKind.File, null) { Size = items[index].Bytes };
            placed[node] = (items[index], index);
            nodes.Add(node);
        }

        nodes.Sort((first, second) => second.Size.CompareTo(first.Size));
        Squarify.Layout(nodes, bounds, node => node.Size, (node, rect) =>
        {
            (ReportMapItem item, int index) = placed[node];
            place(item, rect, index);
        });
    }

    /// <summary>Writes a box's name, and its size when there is room, in the box's top left corner. A box too small for a readable
    /// name gets none: the table under the map names everything.</summary>
    /// <param name="box">The box.</param>
    /// <param name="item">What the box stands for.</param>
    private void BoxLabel(LayoutRect box, ReportMapItem item)
    {
        const double padding = 4;
        const double line = 12;
        double room = box.Width - 2 * padding;
        if (room < 26 || box.Height < line + 4)
        {
            return;
        }

        string name = Fit(item.Name, ReportFont.SemiBold, MapTextSize, room);
        // A short name cut down to a few letters ("pag…sys") reads worse than no name.
        if (name != item.Name && name.Length < 8)
        {
            return;
        }

        double baseline = box.Y + 2 + (line + MapTextSize * CapHeight) / 2;
        Label(box.X + padding, baseline, name, ReportFont.SemiBold, MapTextSize, MapInk);
        string size = DriveReportText.Size(item.Bytes);
        double sizeWidth = Width(size, ReportFont.Regular, MapTextSize);
        if (box.Height >= 2 * line + 6 && sizeWidth <= room)
        {
            Label(box.X + padding, baseline + line, size, ReportFont.Regular, MapTextSize, MapInk);
        }
        else if (Width(name, ReportFont.SemiBold, MapTextSize) + 6 + sizeWidth <= room)
        {
            Label(box.X + padding + Width(name, ReportFont.SemiBold, MapTextSize) + 6, baseline, size, ReportFont.Regular, MapTextSize, MapInk);
        }
    }

    /// <summary>A rectangle made smaller on every side.</summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="by">How much to take off each side.</param>
    /// <returns>The smaller rectangle; empty when nothing is left.</returns>
    private static LayoutRect Inset(LayoutRect rect, double by) => new(rect.X + by, rect.Y + by, rect.Width - 2 * by, rect.Height - 2 * by);

    /// <summary>A color moved toward another.</summary>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <param name="toward">The color to move toward, as 0xRRGGBB.</param>
    /// <param name="amount">0 keeps the color, 1 gives the other.</param>
    /// <returns>The mixed color as 0xRRGGBB.</returns>
    private static uint Blend(uint color, uint toward, double amount)
    {
        uint Channel(int shift)
        {
            double from = (color >> shift) & 0xFF;
            double to = (toward >> shift) & 0xFF;
            return (uint)Math.Round(from + (to - from) * Math.Clamp(amount, 0, 1));
        }

        return (Channel(16) << 16) | (Channel(8) << 8) | Channel(0);
    }

    /// <summary>The cover: the brand's dark page with the amber bar, the wordmark, what the report is about, the signature map
    /// and the four figures.</summary>
    /// <returns>The cover's shapes.</returns>
    private List<ReportShape> Cover()
    {
        const uint graphite = 0x0D1117;
        const uint text = 0xE6EDF3;
        const uint soft = 0xC5CDD6;
        const uint dim = 0x9DA7B3;
        const double left = 54;
        const double rightMargin = 48;
        const double titleSize = 44;
        const double titleLine = 50;
        double width = _pageWidth - left - rightMargin;

        var cover = new List<ReportShape>
        {
            new ReportBox(0, 0, _pageWidth, _pageHeight, graphite),
            new ReportBox(0, 0, 9, _pageHeight, Amber)
        };
        _page = cover;

        Label(left, 72, "Space", ReportFont.Wordmark, 18, text);
        Label(left + Width("Space", ReportFont.Wordmark, 18), 72, "Sharp", ReportFont.Wordmark, 18, Amber);

        double y = Math.Round(_pageHeight * 0.24);
        Label(left, y, _report.Kind.ToUpperInvariant(), ReportFont.SemiBold, 10, Amber);
        y += 14;

        // Two lines at most: a third would push the map off the page, so the rest is shortened onto the second.
        List<string> title = Wrap(_report.Title, ReportFont.Bold, titleSize, width);
        if (title.Count > 2)
        {
            title = new List<string> { title[0], Fit(string.Join(" ", title.Skip(1)), ReportFont.Bold, titleSize, width) };
        }
        foreach (string line in title)
        {
            Label(left, y + (titleLine + titleSize * CapHeight) / 2, line, ReportFont.Bold, titleSize, text);
            y += titleLine;
        }

        y += 12;
        string summary = _report.FullShare is { } full && _report.DriveTotal is { } total && _report.DriveFree is { } free
            ? $"{DriveReportText.Percent(full)} full. {DriveReportText.Size(Math.Max(0, total - free))} of {DriveReportText.Size(total)} in use."
            : $"{DriveReportText.Size(_report.Bytes)} in {DriveReportText.Counted(_report.Files, "file", "files")}.";
        foreach (string line in new[] { summary, $"Scanned {DriveReportText.DayAndTime(_report.Scanned)}." })
        {
            Label(left, y + 14, Fit(line, ReportFont.Regular, 13, width), ReportFont.Regular, 13, soft);
            y += 20;
        }

        y += 36;
        double mapHeight = width / 2;
        double cell = width / 12;
        foreach ((double boxX, double boxY, double boxWidth, double boxHeight, uint color) in SignatureMap)
        {
            cover.Add(new ReportBox(left + boxX * cell + 1.1, y + boxY * cell + 1.1, boxWidth * cell - 2.2, boxHeight * cell - 2.2, color, 2));
        }

        y += mapHeight + 34;
        double column = width / 4;
        for (int index = 0; index < _report.Figures.Count && index < 4; index++)
        {
            ReportFigure figure = _report.Figures[index];
            double x = left + index * column;
            Label(x, y + 14, Fit(figure.Value, ReportFont.Bold, 16, column - 10), ReportFont.Bold, 16, text);
            Label(x, y + 30, Fit(figure.Label, ReportFont.Regular, SmallSize, column - 10), ReportFont.Regular, SmallSize, dim);
        }

        double foot = _pageHeight - 48;
        Label(left, foot, "Made with SpaceSharp " + _report.AppVersion, ReportFont.Regular, SmallSize, dim);
        LabelRight(_pageWidth - rightMargin, foot, "spacesharp.app", ReportFont.Regular, SmallSize, dim);
        return cover;
    }
}
