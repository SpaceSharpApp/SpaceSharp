using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The boxes that drift and split while a file-table scan has nothing to draw.</summary>
public class DriftingBoxesTests
{
    private const double Width = 1200;
    private const double Height = 700;
    private const double Frame = 1.0 / 60;

    [Fact]
    public void The_boxes_fill_the_area_exactly_at_every_moment()
    {
        var boxes = new DriftingBoxes(7, Width, Height);
        for (int frame = 0; frame < 3600; frame++)
        {
            boxes.Advance(Frame, Width, Height);
            List<DriftBox> layout = boxes.Layout();

            Assert.Equal(Width * Height, layout.Sum(box => box.Width * box.Height), 3);
            Assert.True(layout.All(box => box.Width >= 0 && box.Height >= 0 && box.Opacity >= 0 && box.Opacity <= 1));
            Assert.True(layout.All(box => box.X >= -0.001 && box.Y >= -0.001 && box.X + box.Width <= Width + 0.001 && box.Y + box.Height <= Height + 0.001));
        }
    }

    [Fact]
    public void A_box_never_goes_away_and_more_arrive()
    {
        var boxes = new DriftingBoxes(3, Width, Height);
        int atStart = boxes.Count;
        int last = atStart;
        for (int frame = 0; frame < 7200; frame++)
        {
            boxes.Advance(Frame, Width, Height);
            Assert.True(boxes.Count >= last);
            last = boxes.Count;
        }

        Assert.True(last > atStart + 5);
    }

    [Fact]
    public void The_boxes_stop_arriving_at_a_limit_and_go_on_moving()
    {
        var boxes = new DriftingBoxes(4, Width, Height);
        for (int frame = 0; frame < 9000; frame++)
        {
            boxes.Advance(Frame, Width, Height);
        }
        int full = boxes.Count;
        Assert.True(full <= 36);

        List<DriftBox> before = boxes.Layout();
        bool moved = false;
        for (int frame = 0; frame < 1800; frame++)
        {
            boxes.Advance(Frame, Width, Height);
            List<DriftBox> now = boxes.Layout();
            moved |= !now.SequenceEqual(before);
        }
        Assert.Equal(full, boxes.Count);
        Assert.True(moved);
    }

    [Fact]
    public void Boxes_fade_in_at_the_start_and_new_ones_fade_in_later()
    {
        var boxes = new DriftingBoxes(11, Width, Height);

        Assert.True(boxes.Layout().All(box => box.Opacity == 0));

        bool sawPartlyFaded = false;
        for (int frame = 0; frame < 3600; frame++)
        {
            boxes.Advance(Frame, Width, Height);
            if (frame > 900 && boxes.Layout().Any(box => box.Opacity > 0.2 && box.Opacity < 0.8))
            {
                sawPartlyFaded = true;
            }
        }
        Assert.True(sawPartlyFaded);
        Assert.Contains(boxes.Layout(), box => box.Opacity > 0.95);
    }

    [Fact]
    public void No_box_covers_much_more_or_less_area_from_one_frame_to_the_next()
    {
        var boxes = new DriftingBoxes(5, Width, Height);
        double covered = 0;
        for (int frame = 0; frame < 3600; frame++)
        {
            List<DriftBox> before = boxes.Layout();
            boxes.Advance(Frame, Width, Height);
            List<DriftBox> after = boxes.Layout();
            if (before.Count != after.Count)
            {
                // A box was added, at no size.
                continue;
            }
            for (int i = 0; i < before.Count; i++)
            {
                covered = Math.Max(covered, Math.Abs(before[i].Width * before[i].Height - after[i].Width * after[i].Height));
            }
        }

        // Under 1.5% of the area per frame, for the fastest box at its fastest.
        Assert.True(covered < Width * Height * 0.015);
    }

    [Fact]
    public void Boxes_arrive_one_at_a_time_at_uneven_intervals()
    {
        var boxes = new DriftingBoxes(9, Width, Height);
        var gaps = new List<int>();
        int last = boxes.Count;
        int lastFrame = 0;
        for (int frame = 1; frame <= 1200; frame++)
        {
            boxes.Advance(Frame, Width, Height);
            int count = boxes.Count;
            if (count == last)
            {
                continue;
            }
            Assert.Equal(last + 1, count);
            gaps.Add(frame - lastFrame);
            last = count;
            lastFrame = frame;
        }

        // Twenty seconds bring a good many boxes, and the waits between them differ widely.
        Assert.True(gaps.Count >= 12);
        Assert.True(gaps.Skip(1).Max() >= 3 * gaps.Skip(1).Min());
    }

    [Fact]
    public void A_box_keeps_its_number_and_no_two_share_one()
    {
        var boxes = new DriftingBoxes(6, Width, Height);
        var seen = new HashSet<int>();
        for (int frame = 0; frame < 3600; frame++)
        {
            boxes.Advance(Frame, Width, Height);
            List<DriftBox> layout = boxes.Layout();
            Assert.Equal(layout.Count, layout.Select(box => box.Id).Distinct().Count());
            // A number once given out stays in the picture.
            Assert.True(seen.All(id => layout.Any(box => box.Id == id)));
            seen.UnionWith(layout.Select(box => box.Id));
        }
        Assert.Equal(boxes.Count, seen.Count);
    }

    [Fact]
    public void A_settled_picture_is_fully_visible_and_the_same_for_the_same_seed()
    {
        List<DriftBox> first = new DriftingBoxes(2, Width, Height, settled: true).Layout();
        List<DriftBox> second = new DriftingBoxes(2, Width, Height, settled: true).Layout();

        Assert.True(first.All(box => box.Opacity == 1));
        Assert.Equal(first, second);
    }
}
