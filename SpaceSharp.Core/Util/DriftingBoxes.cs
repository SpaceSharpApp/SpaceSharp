namespace SpaceSharp.Util;

/// <summary>One box of the waiting picture at a moment, in the units of the area it was laid out in.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width; 0 or more.</param>
/// <param name="Height">The height; 0 or more.</param>
/// <param name="Opacity">How visible the box is, 0 to 1: below 1 while it fades in or out.</param>
public readonly record struct DriftBox(double X, double Y, double Width, double Height, double Opacity);

/// <summary>The picture shown while a file-table scan has nothing to draw: boxes that tile the area like a map and keep rearranging.
/// They fade in, grow and shrink against each other, split in two, and now and then one fades out and its neighbor takes its room.</summary>
/// <remarks>
/// The boxes hang in a tree of cuts, as a treemap's do, and a move is a cut sliding. The picture moves in beats: in one beat
/// only the cuts that part left from right slide, so everything that moves goes sideways; in the next only the cuts that part top from
/// bottom, so everything goes up or down. Nothing ever moves on both axes at once. Each beat eases in and out, a box that splits
/// starts its new half at no size, and a box that leaves has given its room up before it is removed, so no edge ever jumps and the
/// boxes fill the area exactly at every moment. The moves come from a seeded random source, so a run can be repeated.
/// </remarks>
public sealed class DriftingBoxes
{
    private const int FewestBoxes = 7;
    private const int MostBoxes = 16;
    private const int BoxesAtStart = 10;
    /// <summary>How long one beat's slide takes, in seconds.</summary>
    private const double BeatSeconds = 1.3;
    /// <summary>The stillness between two beats.</summary>
    private const double RestSeconds = 0.12;
    /// <summary>The stillness at the start, while the first boxes fade in.</summary>
    private const double OpeningSeconds = 1.2;
    /// <summary>How many cuts slide in one beat, at most.</summary>
    private const int SlidesPerBeat = 3;
    /// <summary>A cut never leaves either side less than this share of its room.</summary>
    private const double SmallestShare = 0.28;
    /// <summary>How quickly the first boxes fade in, per second.</summary>
    private const double FadeRate = 2.2;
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
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
    }

    /// <summary>One cut's slide during a beat, with the box that fades in or out with it, if any.</summary>
    private sealed record Slide(Node Cut, double From, double To, Node? Arriving, Node? Leaving);

    private readonly Random _random;
    private readonly List<Slide> _slides = new();
    private Node _root;
    private bool _sideways = true;
    private double _progress;
    private double _rest = OpeningSeconds;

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
            // Below 0 counts as invisible, so each box waits its turn before it fades in.
            box.Opacity = settled ? 1 : -0.35 * order;
            order++;
        }
    }

    /// <summary>How many boxes there are now, the ones fading in or out included.</summary>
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
            FadeIn(step);
            if (_rest > 0)
            {
                _rest -= step;
                continue;
            }
            if (_slides.Count == 0)
            {
                Place(_root, 0, 0, Math.Max(1, width), Math.Max(1, height));
                StartBeat();
                _progress = 0;
                if (_slides.Count == 0)
                {
                    // Nothing to slide this way; the next beat tries the other.
                    _sideways = !_sideways;
                    continue;
                }
            }
            _progress = Math.Min(1, _progress + step / BeatSeconds);
            Apply(Eased(_progress));
            if (_progress >= 1)
            {
                EndBeat();
            }
        }
        Place(_root, 0, 0, Math.Max(1, width), Math.Max(1, height));
    }

    /// <summary>The boxes as they are now.</summary>
    /// <returns>One entry per box; together they cover the area given to the last <see cref="Advance"/> or to the constructor.</returns>
    public List<DriftBox> Layout() =>
        Boxes().Select(box => new DriftBox(box.X, box.Y, box.Width, box.Height, Math.Clamp(box.Opacity, 0, 1))).ToList();

    /// <summary>Slow at both ends and quickest in the middle, with no jolt where it starts or stops.</summary>
    private static double Eased(double progress) => progress * progress * progress * (progress * (progress * 6 - 15) + 10);

    /// <summary>Lets the boxes that are waiting for their turn at the start fade in.</summary>
    private void FadeIn(double step)
    {
        foreach (Node box in Boxes())
        {
            if (box.Opacity < 0)
            {
                box.Opacity = Math.Min(0, box.Opacity + FadeRate * step * 0.5);
            }
            else if (box.Opacity < 1 && !_slides.Any(slide => ReferenceEquals(slide.Arriving, box) || ReferenceEquals(slide.Leaving, box)))
            {
                box.Opacity = Math.Min(1, box.Opacity + (1.02 - box.Opacity) * (1 - Math.Exp(-FadeRate * step)));
            }
        }
    }

    /// <summary>Picks what moves in the coming beat, all of it along one axis: some cuts slide, and a box splits or one leaves.</summary>
    private void StartBeat()
    {
        List<Node> boxes = Boxes();
        var steady = boxes.Where(box => box.Opacity >= 1).ToList();
        var busy = new HashSet<Node>();

        double roll = _random.NextDouble();
        if (steady.Count > 0 && boxes.Count < MostBoxes && (roll < 0.55 || boxes.Count <= FewestBoxes))
        {
            // The longest of a few picked at random splits across its length, so the picture does not crumble into slivers.
            Node box = Pick(steady, longest: true);
            Node added = Cut(box, _sideways);
            bool addedFirst = ReferenceEquals(box.First, added);
            double share = NextShare(0.36);
            box.Share = addedFirst ? 0 : 1;
            added.Opacity = 0;
            _slides.Add(new Slide(box, box.Share, addedFirst ? share : 1 - share, added, null));
            busy.Add(box);
        }
        else if (boxes.Count > FewestBoxes)
        {
            var leavers = steady.Where(box => box.Parent is { } cut && cut.SideBySide == _sideways).ToList();
            if (leavers.Count > 0)
            {
                Node box = Pick(leavers, longest: false);
                Node cut = box.Parent!;
                _slides.Add(new Slide(cut, cut.Share, ReferenceEquals(cut.First, box) ? 0 : 1, null, box));
                busy.Add(cut);
            }
        }

        var cuts = new List<Node>();
        Collect(_root, cuts, boxes: false);
        var free = cuts.Where(cut => cut.SideBySide == _sideways && !busy.Contains(cut)).OrderBy(_ => _random.Next()).ToList();
        foreach (Node cut in free.Take(SlidesPerBeat))
        {
            double to = NextShare(SmallestShare);
            if (Math.Abs(to - cut.Share) < 0.07)
            {
                // Too small a move to see; the far side of the middle instead.
                to = 1 - to;
            }
            _slides.Add(new Slide(cut, cut.Share, to, null, null));
        }
    }

    /// <summary>Puts every sliding cut where it is at a point of the beat, and fades the box that comes or goes with it.</summary>
    /// <param name="eased">How far the beat is, 0 to 1, already eased.</param>
    private void Apply(double eased)
    {
        foreach (Slide slide in _slides)
        {
            slide.Cut.Share = slide.From + (slide.To - slide.From) * eased;
            if (slide.Arriving is { } arriving)
            {
                arriving.Opacity = eased;
            }
            if (slide.Leaving is { } leaving)
            {
                leaving.Opacity = 1 - eased;
            }
        }
    }

    /// <summary>Ends a beat: the box that left is taken out with its cut, and the next beat goes the other way after a short rest.</summary>
    private void EndBeat()
    {
        foreach (Slide slide in _slides)
        {
            if (slide.Leaving is not { } leaving)
            {
                continue;
            }
            Node cut = slide.Cut;
            Node stays = ReferenceEquals(cut.First, leaving) ? cut.Second! : cut.First!;
            stays.Parent = cut.Parent;
            if (cut.Parent is not { } above)
            {
                _root = stays;
            }
            else if (ReferenceEquals(above.First, cut))
            {
                above.First = stays;
            }
            else
            {
                above.Second = stays;
            }
        }
        _slides.Clear();
        _sideways = !_sideways;
        _rest = RestSeconds;
    }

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

    /// <summary>The longest or the shortest, along the beat's axis, of three boxes picked at random.</summary>
    private Node Pick(List<Node> boxes, bool longest)
    {
        Node best = boxes[_random.Next(boxes.Count)];
        for (int i = 0; i < 2; i++)
        {
            Node other = boxes[_random.Next(boxes.Count)];
            bool longer = Along(other) > Along(best);
            if (longer == longest)
            {
                best = other;
            }
        }
        return best;
    }

    /// <summary>A box's size along the axis the beat moves on.</summary>
    private double Along(Node box) => _sideways ? box.Width : box.Height;

    /// <summary>Turns a box into a cut with two boxes: the old one, as it was, and a new one on a random side.</summary>
    /// <returns>The new box.</returns>
    private Node Cut(Node box, bool sideBySide)
    {
        var kept = new Node { Opacity = box.Opacity, Parent = box };
        var added = new Node { Parent = box };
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
