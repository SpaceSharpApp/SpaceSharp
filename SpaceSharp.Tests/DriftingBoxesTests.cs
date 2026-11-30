using SpaceSharp.Util;

namespace SpaceSharp.Tests;

/// <summary>The boxes that drift, split and fade while a file-table scan has nothing to draw.</summary>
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
    public void The_number_of_boxes_stays_within_bounds_and_changes()
    {
        var boxes = new DriftingBoxes(3, Width, Height);
        var counts = new HashSet<int>();
        for (int frame = 0; frame < 7200; frame++)
        {
            boxes.Advance(Frame, Width, Height);
            counts.Add(boxes.Count);
        }

        Assert.True(counts.Min() >= 6);
        Assert.True(counts.Max() <= 18);
        Assert.True(counts.Count >= 3);
    }

    [Fact]
    public void Boxes_fade_in_at_the_start_and_some_fade_later()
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
                // A box was taken out, at next to no size, or one was added, at no size.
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
    public void Everything_that_moves_in_a_frame_moves_along_one_axis()
    {
        var boxes = new DriftingBoxes(9, Width, Height);
        int sideways = 0;
        int upAndDown = 0;
        for (int frame = 0; frame < 7200; frame++)
        {
            List<DriftBox> before = boxes.Layout();
            boxes.Advance(Frame, Width, Height);
            List<DriftBox> after = boxes.Layout();
            if (before.Count != after.Count)
            {
                continue;
            }
            bool movedSideways = false;
            bool movedUpOrDown = false;
            for (int i = 0; i < before.Count; i++)
            {
                movedSideways |= Math.Abs(before[i].X - after[i].X) > 0.0001 || Math.Abs(before[i].Width - after[i].Width) > 0.0001;
                movedUpOrDown |= Math.Abs(before[i].Y - after[i].Y) > 0.0001 || Math.Abs(before[i].Height - after[i].Height) > 0.0001;
            }

            Assert.False(movedSideways && movedUpOrDown);
            sideways += movedSideways ? 1 : 0;
            upAndDown += movedUpOrDown ? 1 : 0;
        }

        // Both directions get their turn.
        Assert.True(sideways > 500);
        Assert.True(upAndDown > 500);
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
