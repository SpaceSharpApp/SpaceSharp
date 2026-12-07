namespace SpaceSharp.Util;

/// <summary>One box of the waiting picture at a moment, in the units of the area it was laid out in.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width; 0 or more.</param>
/// <param name="Height">The height; 0 or more.</param>
/// <param name="Opacity">How visible the box is, 0 to 1: below 1 while it fades in.</param>
/// <param name="Id">The box's number, in the order the boxes arrived; a box keeps it for as long as the picture lasts.</param>
public readonly record struct DriftBox(double X, double Y, double Width, double Height, double Opacity, int Id);

/// <summary>The picture shown while a file-table scan has nothing to draw: boxes that tile the area like a map that is being
/// loaded. They arrive one at a time, grow and shrink against each other, and split in two. A box never goes away: the picture
/// only gains boxes, as a map does while it fills in, until there are as many as it holds.</summary>
/// <remarks>
/// The boxes hang in a tree of cuts, as a treemap's do, and a move is a cut sliding. Nothing happens in step: a box splits when
/// its own moment comes, mostly after a pause and now and then right after the one before, and now and then a cut slides to let its
/// boxes grow and shrink. Each move starts on its own and takes its own time, easing in and out, and a box that splits starts its
/// new half at no size, so no edge ever jumps and the boxes fill the area exactly at every moment. The moves come from a seeded
/// random source, so a run can be repeated.
/// </remarks>
public sealed class DriftingBoxes
{
    /// <summary>Once there are this many boxes none is added; they go on sliding.</summary>
    private const int MostBoxes = 36;
    private const int BoxesAtStart = 4;
    /// <summary>The pause before the next box splits, in seconds: drawn between these two each time.</summary>
    private const double ShortestPause = 0.2;
    /// <summary>See <see cref="ShortestPause"/>.</summary>
    private const double LongestPause = 0.9;
    /// <summary>The chance that the next split follows right after this one, so two boxes now and then arrive together.</summary>
    private const double QuickChance = 0.22;
    /// <summary>The pause before a split that follows right after, in seconds: drawn between these two.</summary>
    private const double ShortestQuick = 0.08;
    /// <summary>See <see cref="ShortestQuick"/>.</summary>
    private const double LongestQuick = 0.2;
    /// <summary>The pause before the next cut slides on its own, in seconds: drawn between these two each time.</summary>
    private const double ShortestDrift = 0.8;
    /// <summary>See <see cref="ShortestDrift"/>.</summary>
    private const double LongestDrift = 2.0;
    /// <summary>How long one slide takes, in seconds: each slide draws its own time between these two, so the boxes do not all
    /// move at one speed.</summary>
    private const double QuickestSlide = 0.5;
    /// <summary>See <see cref="QuickestSlide"/>.</summary>
    private const double SlowestSlide = 1.2;
    /// <summary>The stillness at the start, while the first boxes fade in.</summary>
    private const double OpeningSeconds = 0.5;
    /// <summary>A cut never leaves either side less than this share of its room.</summary>
    private const double SmallestShare = 0.28;
    /// <summary>A box whose longer side is shorter than this, in pixels, is not split.</summary>
    private const double ShortestSplit = 220;
    /// <summary>Nor is a box whose shorter side is under this.</summary>
    private const double NarrowestSplit = 90;
    /// <summary>How quickly a box that waits its turn at the start counts down to it, per second.</summary>
    private const double WaitRate = 3.5;
    /// <summary>How long one of the first boxes takes to fade in, in seconds.</summary>
    private const double FadeSeconds = 0.5;
    /// <summary>The longest step taken at once; a longer pause is walked in several.</summary>
    private const double LongestStep = 1.0 / 30;

    /// <summary>A cut or a box: a node with children is a cut that shares its room between them; one without is a box.</summary>
    private sealed class Node
    {
        public Node? Parent { get; set; }
        public Node? First { get; set; }
        public Node? Second { get; set; }
        /// <summary>True when the children sit side by side, so the cut slides sideways; false when one is above the other.</summary>
        public bool SideBySide { get; set; }
        /// <summary>The first child's share of the room, 0 to 1.</summary>
        public double Share { get; set; } = 0.5;
        public double Opacity { get; set; } = 1;
        /// <summary>How far one of the first boxes is into its fade, 0 to 1 in even steps; the opacity is this, eased.</summary>
        public double Fade { get; set; } = 1;
        /// <summary>The box's number, in the order the boxes arrived.</summary>
        public int Id { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
    }

    /// <summary>One cut's slide, with the box that fades in with it, if any.</summary>
    /// <param name="Cut">The cut that slides.</param>
    /// <param name="From">Its share when the slide begins.</param>
    /// <param name="To">Its share when the slide ends.</param>
    /// <param name="Arriving">The box that fades in with the slide, or null.</param>
    /// <param name="Start">When the slide begins, in seconds on the picture's clock.</param>
    /// <param name="Seconds">How long the slide takes.</param>
    private sealed record Slide(Node Cut, double From, double To, Node? Arriving, double Start, double Seconds);

    private readonly Random _random;
    private readonly List<Slide> _slides = new();
    private readonly Node _root;
    /// <summary>The picture's clock, in seconds.</summary>
    private double _time;
    private double _nextSplit = OpeningSeconds;
    private double _nextDrift = OpeningSeconds + LongestDrift / 2;
    private int _made = 1;

    /// <summary>Sets the picture up with its first boxes.</summary>
    /// <param name="seed">The seed of the random moves.</param>
    /// <param name="width">The area's width, which decides which way the first cuts go.</param>
    /// <param name="height">The area's height.</param>
    /// <param name="settled">True starts with every box fully visible, for a still picture; false lets them fade in one after another.</param>
    public DriftingBoxes(int seed, double width, double height, bool settled = false)
    {
        _random = new Random(seed);
        _root = new Node();
        Place(_root, 0, 0, Math.Max(1, width), Math.Max(1, height));
        for (int i = 1; i < BoxesAtStart; i++)
        {
            Node box = Boxes().OrderByDescending(candidate => candidate.Width * candidate.Height).First();
            Node added = Cut(box, box.Width >= box.Height);
            box.Share = ReferenceEquals(box.First, added) ? 1 - NextShare(0.38) : NextShare(0.38);
            Place(_root, 0, 0, Math.Max(1, width), Math.Max(1, height));
        }
        int order = 0;
        foreach (Node box in Boxes())
        {
            // Below 0 counts as invisible, so each box waits a turn of its own length before it fades in.
            box.Opacity = settled ? 1 : -(0.6 * order + (order > 0 ? 0.6 * _random.NextDouble() : 0));
            box.Fade = settled ? 1 : 0;
            order++;
        }
    }

    /// <summary>How many boxes there are now, the ones fading in included; it never goes down.</summary>
    public int Count => Boxes().Count;

    /// <summary>Moves the picture on in time.</summary>
    /// <param name="seconds">The time since the last call; a long pause is walked in short steps.</param>
    /// <param name="width">The area's width now.</param>
    /// <param name="height">The area's height now.</param>
    public void Advance(double seconds, double width, double height)
    {
        double left = Math.Clamp(seconds, 0, 2);
        while (left > 0)
        {
            double step = Math.Min(left, LongestStep);
            left -= step;
            _time += step;
            FadeIn(step);
            if (_time >= _nextSplit)
            {
                Place(_root, 0, 0, Math.Max(1, width), Math.Max(1, height));
                Split();
                bool quick = _random.NextDouble() < QuickChance;
                _nextSplit = _time + (quick ? Between(ShortestQuick, LongestQuick) : Between(ShortestPause, LongestPause));
            }
            if (_time >= _nextDrift)
            {
                Drift();
                _nextDrift = _time + Between(ShortestDrift, LongestDrift);
            }
            Apply();
        }
        Place(_root, 0, 0, Math.Max(1, width), Math.Max(1, height));
    }

    /// <summary>The boxes as they are now.</summary>
    /// <returns>One entry per box; together they cover the area given to the last <see cref="Advance"/> or to the constructor.</returns>
    public List<DriftBox> Layout() =>
        Boxes().Select(box => new DriftBox(box.X, box.Y, box.Width, box.Height, Math.Clamp(box.Opacity, 0, 1), box.Id)).ToList();

    /// <summary>Ease in and ease out: a slow start, the quickest in the middle and a slow stop, with a clear difference between
    /// them. It is the cubic in-out curve, which spends more of its time gathering and losing speed than a gentler one does, so the
    /// movement does not read as one even glide.</summary>
    /// <param name="progress">How far along, 0 to 1 in even steps.</param>
    /// <returns>How far the movement has come, 0 to 1.</returns>
    private static double Eased(double progress)
    {
        if (progress < 0.5)
        {
            return 4 * progress * progress * progress;
        }
        double rest = 2 - 2 * progress;
        return 1 - rest * rest * rest / 2;
    }

    /// <summary>Lets the boxes that are waiting for their turn at the start fade in.</summary>
    private void FadeIn(double step)
    {
        foreach (Node box in Boxes())
        {
            if (box.Opacity < 0)
            {
                box.Opacity = Math.Min(0, box.Opacity + WaitRate * step);
            }
            else if (box.Fade < 1)
            {
                // Eased like the slides, so a box does not pop into view and then crawl to full strength.
                box.Fade = Math.Min(1, box.Fade + step / FadeSeconds);
                box.Opacity = Eased(box.Fade);
            }
        }
    }

    /// <summary>Splits one box in two, when there is room for another and a box large enough to give two halves of a fair size.
    /// The new half starts at no size and fades in as the cut slides.</summary>
    private void Split()
    {
        List<Node> boxes = Boxes();
        if (boxes.Count >= MostBoxes)
        {
            return;
        }
        var roomy = boxes
            .Where(box => box.Opacity >= 1 && Math.Max(box.Width, box.Height) >= ShortestSplit && Math.Min(box.Width, box.Height) >= NarrowestSplit)
            .ToList();
        if (roomy.Count == 0)
        {
            return;
        }

        // The largest of a few picked at random splits across its length, so the picture does not crumble into slivers.
        Node box = PickLargest(roomy);
        Node added = Cut(box, box.Width >= box.Height);
        bool addedFirst = ReferenceEquals(box.First, added);
        double share = NextShare(0.36);
        box.Share = addedFirst ? 0 : 1;
        added.Opacity = 0;
        _slides.Add(new Slide(box, box.Share, addedFirst ? share : 1 - share, added, _time, Between(QuickestSlide, SlowestSlide)));
    }

    /// <summary>Slides one cut that is at rest to a new place, so the boxes on either side of it grow and shrink.</summary>
    private void Drift()
    {
        var cuts = new List<Node>();
        Collect(_root, cuts, boxes: false);
        var free = cuts.Where(cut => _slides.All(slide => !ReferenceEquals(slide.Cut, cut))).ToList();
        if (free.Count == 0)
        {
            return;
        }

        Node moved = free[_random.Next(free.Count)];
        double to = NextShare(SmallestShare);
        if (Math.Abs(to - moved.Share) < 0.07)
        {
            // Too small a move to see; the far side of the middle instead.
            to = 1 - to;
        }
        _slides.Add(new Slide(moved, moved.Share, to, null, _time, Between(QuickestSlide, SlowestSlide)));
    }

    /// <summary>Puts every sliding cut where it is now, fades the box that comes with it in, and lets go of the slides that have
    /// come to their end. Each slide keeps its own time: it eases from start to stop over its own number of seconds.</summary>
    private void Apply()
    {
        for (int i = _slides.Count - 1; i >= 0; i--)
        {
            Slide slide = _slides[i];
            double progress = Math.Clamp((_time - slide.Start) / slide.Seconds, 0, 1);
            double eased = Eased(progress);
            slide.Cut.Share = slide.From + (slide.To - slide.From) * eased;
            if (slide.Arriving is { } arriving)
            {
                arriving.Opacity = eased;
            }
            if (progress >= 1)
            {
                _slides.RemoveAt(i);
            }
        }
    }

    /// <summary>A random time between two.</summary>
    private double Between(double shortest, double longest) => shortest + _random.NextDouble() * (longest - shortest);

    /// <summary>Every box, in the tree's order.</summary>
    private List<Node> Boxes()
    {
        var boxes = new List<Node>();
        Collect(_root, boxes, boxes: true);
        return boxes;
    }

    /// <summary>Gathers the tree's boxes or its cuts, in the tree's order.</summary>
    private static void Collect(Node node, List<Node> found, bool boxes)
    {
        if (node.First is null || node.Second is null)
        {
            if (boxes)
            {
                found.Add(node);
            }
            return;
        }
        if (!boxes)
        {
            found.Add(node);
        }
        Collect(node.First, found, boxes);
        Collect(node.Second, found, boxes);
    }

    /// <summary>Gives a node its rectangle and shares it between its children.</summary>
    private static void Place(Node node, double x, double y, double width, double height)
    {
        node.X = x;
        node.Y = y;
        node.Width = width;
        node.Height = height;
        if (node.First is null || node.Second is null)
        {
            return;
        }
        double share = Math.Clamp(node.Share, 0, 1);
        if (node.SideBySide)
        {
            Place(node.First, x, y, width * share, height);
            Place(node.Second, x + width * share, y, width * (1 - share), height);
        }
        else
        {
            Place(node.First, x, y, width, height * share);
            Place(node.Second, x, y + height * share, width, height * (1 - share));
        }
    }

    /// <summary>The largest of three boxes picked at random.</summary>
    private Node PickLargest(List<Node> boxes)
    {
        Node best = boxes[_random.Next(boxes.Count)];
        for (int i = 0; i < 2; i++)
        {
            Node other = boxes[_random.Next(boxes.Count)];
            if (other.Width * other.Height > best.Width * best.Height)
            {
                best = other;
            }
        }
        return best;
    }

    /// <summary>Turns a box into a cut with two boxes: the old one, as it was, and a new one on a random side.</summary>
    /// <returns>The new box.</returns>
    private Node Cut(Node box, bool sideBySide)
    {
        var kept = new Node { Opacity = box.Opacity, Fade = box.Fade, Id = box.Id, Parent = box };
        var added = new Node { Id = _made++, Parent = box };
        bool addedFirst = _random.Next(2) == 0;
        box.SideBySide = sideBySide;
        box.First = addedFirst ? added : kept;
        box.Second = addedFirst ? kept : added;
        box.Opacity = 1;
        return added;
    }

    /// <summary>A random share that leaves both sides at least a given part.</summary>
    private double NextShare(double smallest) => smallest + _random.NextDouble() * (1 - 2 * smallest);
}
