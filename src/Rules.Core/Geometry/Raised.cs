using Rules.Core.State;

namespace Rules.Core.Geometry;

// Raised ground (U197): a hill or an embankment whose sloped sides are Open, so models walk up and down it freely. As with
// trenches (U82), moving and measuring stay on the table; only sight, blasts, the Elevated position and the picture read
// its height. Other terrain stands wholly on it or wholly off it. Hills with sheer sides are towers without ladders (U198).
//
// A Bridge is a deck between two pieces of raised ground of its height. Models go onto it from its ends and pass under it
// between its long sides. Its long sides cannot be crossed from the deck, nor its ends from below. Whether a model on its
// footprint is on the deck or under it is kept with the model (ModelState.Under).
public sealed record RaisedGround
{
    public static readonly Length MaxHeight = Length.FromInches(12);

    // How thick the deck of a bridge is: sight passes below it.
    public static readonly Length Deck = Length.Inch;

    public RaisedGround(string id, Footprint footprint, Length height, bool bridge = false)
    {
        Id = IdRules.Check(id, nameof(id));
        ArgumentNullException.ThrowIfNull(footprint);
        if (!footprint.IsSingle)
        {
            throw new ArgumentException("Raised ground must be one rectangle.", nameof(footprint));
        }
        if (height <= Length.Zero || height > MaxHeight || bridge && height < Length.FromInches(3))
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Raised ground is up to 12\" high, and a bridge at least 3\".");
        }
        Footprint = footprint;
        Height = height;
        Bridge = bridge;
    }

    public string Id { get; }
    public Footprint Footprint { get; }
    public Length Height { get; }
    public bool Bridge { get; }

    public bool Holds(Point2 centre) => Footprint.ContainsInside(centre);

    // The height sight is blocked from: the ground, or the underside of a bridge.
    public Length Bottom => Bridge ? Height - Deck : Length.Zero;

    // Do the ends of this bridge lie along its north and south sides (else west and east)?
    internal bool EndsNorthSouth(Battlefield field) =>
        field.Raised.Any(r => !r.Bridge && r.Footprint.Bounds.Max.Y == Footprint.Bounds.Min.Y && r.Footprint.Bounds.Min.X < Footprint.Bounds.Max.X && r.Footprint.Bounds.Max.X > Footprint.Bounds.Min.X);
}

public static class RaisedGrounds
{
    // The piece whose top a base centred here stands on, if it is not under a bridge.
    public static RaisedGround? At(Battlefield battlefield, Point2 centre)
    {
        ArgumentNullException.ThrowIfNull(battlefield);
        return battlefield.Raised.FirstOrDefault(r => r.Holds(centre));
    }

    public static Length HeightAt(Battlefield battlefield, Point2 centre) => At(battlefield, centre)?.Height ?? Length.Zero;

    // How high the ground under a terrain piece is.
    public static Length Under(Battlefield battlefield, TerrainBlock piece)
    {
        ArgumentNullException.ThrowIfNull(piece);
        return battlefield.Raised.IsEmpty ? Length.Zero
            : battlefield.Raised.Where(r => piece.Footprint.IsWithin(r.Footprint)).Select(r => r.Height).DefaultIfEmpty(Length.Zero).Max();
    }

    // The battlefield's checks: pieces on the table that do not overlap one another, terrain wholly on or wholly off each
    // (never on two of them, and trenches off them), and a bridge between two pieces of its own height.
    internal static void Check(Battlefield field, IReadOnlyList<RaisedGround> raised)
    {
        if (raised.Select(r => r.Id).Concat(field.Terrain.Select(t => t.Id)).Distinct(StringComparer.Ordinal).Count() != raised.Count + field.Terrain.Length)
        {
            throw new ArgumentException("Raised ground and terrain need unique ids.");
        }
        if (raised.FirstOrDefault(r => !r.Footprint.IsWithin(field.Area)) is { } off)
        {
            throw new ArgumentException($"Raised ground '{off.Id}' must lie on the battlefield.");
        }
        for (var i = 0; i < raised.Count; i++)
        {
            for (var j = i + 1; j < raised.Count; j++)
            {
                if (raised[i].Footprint.OverlapsInside(raised[j].Footprint))
                {
                    throw new ArgumentException($"Raised ground '{raised[i].Id}' and '{raised[j].Id}' overlap.");
                }
            }
            if (field.Terrain.FirstOrDefault(t => t.Footprint.OverlapsInside(raised[i].Footprint) && (t.IsTrench || !t.Footprint.IsWithin(raised[i].Footprint))) is { } half)
            {
                throw new ArgumentException($"Terrain '{half.Id}' must stand wholly on raised ground '{raised[i].Id}' or wholly off it.");
            }
        }
        foreach (var bridge in raised.Where(r => r.Bridge))
        {
            var b = bridge.Footprint.Bounds;
            bool Spans(Func<Rect, bool> beside, bool alongX) => raised.Any(r => !r.Bridge && r.Height == bridge.Height && beside(r.Footprint.Bounds)
                && (alongX ? r.Footprint.Bounds.Min.X <= b.Min.X && r.Footprint.Bounds.Max.X >= b.Max.X : r.Footprint.Bounds.Min.Y <= b.Min.Y && r.Footprint.Bounds.Max.Y >= b.Max.Y));
            var northSouth = Spans(r => r.Max.Y == b.Min.Y, true) && Spans(r => r.Min.Y == b.Max.Y, true);
            var westEast = Spans(r => r.Max.X == b.Min.X, false) && Spans(r => r.Min.X == b.Max.X, false);
            if (northSouth == westEast)
            {
                throw new ArgumentException($"Bridge '{bridge.Id}' must join two pieces of raised ground of its own height, one at each end.");
            }
        }
    }
}

// Moving over and under bridges (U197). A move that goes under a bridge keeps to the ground the whole way: the raised
// ground is solid to it. Any other move crosses the bridge on its deck, entering and leaving by the ends.
public static class Bridges
{
    public const string SideText = "A bridge is entered and left by its ends; from the ground a model passes under it, between its supports.";
    public const string Ref = "1.0.2 Armoured Train, 1.1";

    public static bool EndsNorthSouth(Battlefield field, RaisedGround bridge) => bridge.EndsNorthSouth(field);

    public static bool Any(Battlefield field) => field.Raised.Any(r => r.Bridge);

    // Does the move pass under a bridge: does it start under one, or come onto its footprint over a long side?
    public static bool PassesUnder(Battlefield field, bool startsUnder, IReadOnlyList<Point2> path)
    {
        if (startsUnder)
        {
            return true;
        }
        foreach (var bridge in field.Raised.Where(r => r.Bridge))
        {
            var (inside, over) = (bridge.Holds(path[0]), false);
            for (var i = 1; i < path.Count && !over; i++)
            {
                over = !inside && Crosses(bridge, path[i - 1], path[i]) && EntersBySide(field, bridge, path[i - 1], path[i]);
                inside = bridge.Holds(path[i]);
            }
            if (over)
            {
                return true;
            }
        }
        return false;
    }

    // Does a move on the deck leave (or a move under it leave) the wrong way: from the deck over a long side?
    internal static bool LeavesDeckBySide(Battlefield field, IReadOnlyList<Point2> path)
    {
        foreach (var bridge in field.Raised.Where(r => r.Bridge))
        {
            for (var i = 1; i < path.Count; i++)
            {
                // Leaving is entering read backwards.
                if (!bridge.Holds(path[i]) && Crosses(bridge, path[i - 1], path[i]) && EntersBySide(field, bridge, path[i], path[i - 1]))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool Crosses(RaisedGround bridge, Point2 a, Point2 b) => bridge.Footprint.SegmentCrossesInside(a, b);

    // Where the segment from a (outside, or on the edge) first meets the inside of the bridge: on a long side, not an end.
    // A corner counts as the long side.
    private static bool EntersBySide(Battlefield field, RaisedGround bridge, Point2 a, Point2 b)
    {
        var r = bridge.Footprint.Bounds;
        var (ax, ay, bx, by) = (a.X.Thousandths, a.Y.Thousandths, b.X.Thousandths, b.Y.Thousandths);
        var (minX, maxX, minY, maxY) = (r.Min.X.Thousandths, r.Max.X.Thousandths, r.Min.Y.Thousandths, r.Max.Y.Thousandths);
        // How far along the segment (as a fraction) it is inside each pair of sides.
        static ExactMath.Ratio At(long from, long to, long min, long max) =>
            from == to || from >= min && from <= max && !(from == min && to < from) && !(from == max && to > from)
                ? ExactMath.Ratio.Of(0, 1)
                : new ExactMath.Ratio(Math.Abs((from < to ? min : max) - from), Math.Abs(to - from));
        var x = At(ax, bx, minX, maxX);
        var y = At(ay, by, minY, maxY);
        // The later of the two is the side it comes in over. From a point on an edge both are zero: the edge it is on decides.
        var overX = x.CompareTo(y) > 0 || x.CompareTo(y) == 0 && (ax <= minX || ax >= maxX);
        var overY = y.CompareTo(x) > 0 || x.CompareTo(y) == 0 && (ay <= minY || ay >= maxY);
        return bridge.EndsNorthSouth(field) ? overX : overY;
    }

    // The table as a model going under a bridge finds it: the raised ground solid, the bridges and all that stands on
    // them gone.
    public static Battlefield Below(Battlefield field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var terrain = field.Terrain.Where(t => !field.Raised.Any(r => t.Footprint.IsWithin(r.Footprint)))
            .Concat(field.Raised.Where(r => !r.Bridge).Select(r => new TerrainBlock(r.Id, r.Footprint, TerrainProfile.Wall, TerrainKind.Impassable)));
        return new Battlefield(field.Width, field.Height, terrain, field.Zones) { SureFooted = field.SureFooted, SlowGround = field.SlowGround, Pits = field.Pits, Mounts = field.Mounts };
    }

    // The table a move along the path meets: Below when it goes under a bridge.
    public static Battlefield TableFor(Battlefield field, ModelBody mover, IReadOnlyList<Point2> path)
    {
        ArgumentNullException.ThrowIfNull(mover);
        return Any(field) && PassesUnder(field, mover.Under, [mover.Centre, .. path]) ? Below(field) : field;
    }

    // The table for a charge that keeps to the top: the long sides of the bridges walled off.
    public static Battlefield Railed(Battlefield field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (!Any(field))
        {
            return field;
        }
        var thin = Length.FromThousandths(20);
        var rails = field.Raised.Where(r => r.Bridge).SelectMany(bridge =>
        {
            var r = bridge.Footprint.Bounds;
            Rect[] sides = bridge.EndsNorthSouth(field)
                ? [new(new Point2(r.Min.X - thin, r.Min.Y), new Point2(r.Min.X, r.Max.Y)), new(new Point2(r.Max.X, r.Min.Y), new Point2(r.Max.X + thin, r.Max.Y))]
                : [new(new Point2(r.Min.X, r.Min.Y - thin), new Point2(r.Max.X, r.Min.Y)), new(new Point2(r.Min.X, r.Max.Y), new Point2(r.Max.X, r.Max.Y + thin))];
            return sides.Select((side, i) => new TerrainBlock($"{bridge.Id}-rail-{i + 1}", Footprint.Of(side), TerrainProfile.Wall, TerrainKind.Impassable));
        });
        return new Battlefield(field.Width, field.Height, field.Terrain.Concat(rails), field.Zones) { SureFooted = field.SureFooted, SlowGround = field.SlowGround, Pits = field.Pits, Mounts = field.Mounts, Raised = field.Raised };
    }

    // The table a charge from one base to another is planned on: under the bridges when either model is under one, or when
    // both are off the raised ground and the straight line between them goes below; else over them.
    public static Battlefield ForCharge(Battlefield field, ModelBody from, ModelBody to)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        return !Any(field) ? field : ChargesBelow(field, from, to) ? Below(field) : Railed(field);
    }

    private static bool ChargesBelow(Battlefield field, ModelBody from, ModelBody to) =>
        from.Under || to.Under
        || from.Rise == Length.Zero && to.Rise == Length.Zero && field.Raised.Any(r => r.Bridge && Crosses(r, from.Centre, to.Centre));

    // Can that charge meet this base: is it at the charger's height, and not on the deck the charge passes below?
    public static bool ChargeMeets(Battlefield field, ModelBody from, ModelBody to, ModelBody other)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(other);
        if (!Any(field))
        {
            return Measure.SameLevel(other, from);
        }
        return ChargesBelow(field, from, to)
            ? Measure.SameLevel(other, from) && !field.Raised.Any(r => r.Bridge && !other.Under && r.Holds(other.Centre))
            : Measure.SameLevel(other, from) && (!other.Under || to.Rise == Length.Zero);
    }

    // Is a model that moved along this path under a bridge now?
    public static bool EndsUnder(Battlefield field, bool startsUnder, IReadOnlyList<Point2> path, Point2 at) =>
        field.Raised.Any(r => r.Bridge && r.Holds(at)) && PassesUnder(field, startsUnder, path);
}
