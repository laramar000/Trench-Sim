using Rules.Core.State;

namespace Rules.Core.Geometry;

// A model as geometry: a round base. Limbs, weapons and model heights play no part (U2). The caller supplies the radius;
// Rules.Core invents no real model sizes. Elevation is how high the base stands: zero on the ground, a tower's height on
// its platform (towers proposal, stage T1); Board.BodyOf fills it in from the battlefield.
public sealed record ModelBody
{
    public ModelBody(string id, Point2 centre, Length radius, Length elevation = default)
    {
        Id = IdRules.Check(id, nameof(id));
        Centre = centre;
        Radius = Limits.Check(radius, nameof(radius));
        if (radius <= Length.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "A base needs a positive radius.");
        }
        if (elevation < Length.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elevation), "A base cannot stand below the ground.");
        }
        Elevation = Limits.Check(elevation, nameof(elevation));
    }

    public string Id { get; }
    public Point2 Centre { get; }
    public Length Radius { get; }
    public Length Elevation { get; }

    // Oval bases (U170, U195): half the short side of an oval base that is played as a round one; null for a round base. Only
    // openings read it (rules 1.1: an opening is measured against the shorter size of the base).
    public Length? Narrow { get; init; }

    // Raised ground (U197): how high the raised ground under the base is, and whether the base is under a bridge instead of on
    // its deck. Elevation stays the height above that ground.
    public Length Rise { get; init; }
    public bool Under { get; init; }

    // Oval bases (U220): the offset from the centre to the front end of the base's spine; null for a round base. The base is
    // everything within Cap of the spine, so it is Longest from the centre at its two ends.
    public Point2? Spine
    {
        get => _spine;
        init => _spine = value is not null && Narrow is null ? throw new ArgumentException("An oval base needs its short side.", nameof(Spine)) : value;
    }

    private readonly Point2? _spine;

    // Half the length of the spine: half the long side less half the short side.
    public Length HalfSpine { get; init; }

    public bool IsOval => _spine is not null;

    // How far the base reaches from its spine (a round base: its radius), and from its centre at the farthest.
    public Length Cap => _spine is null ? Radius : Narrow!.Value;
    public Length Longest => _spine is null ? Radius : Narrow!.Value + HalfSpine;

    public Point2 Front => _spine is { } s ? new Point2(Centre.X + s.X, Centre.Y + s.Y) : Centre;
    public Point2 Back => _spine is { } s ? new Point2(Centre.X - s.X, Centre.Y - s.Y) : Centre;

    // The disc the base keeps clear of terrain along a move (U136): half its radius, or half the short side's.
    public Length PassRadius => Movement.PassRadius(Narrow is { } narrow && narrow < Radius ? narrow : Radius);

    // The base of a model with this profile, standing at this point at the elevation the battlefield gives it.
    public static ModelBody Standing(Battlefield? battlefield, string id, ModelProfile profile, Point2 at, bool under = false, Point2? facing = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new ModelBody(id, at, profile.BaseRadius, battlefield is null || under ? Length.Zero : Towers.ElevationAt(battlefield, at))
        {
            Narrow = profile.NarrowRadius,
            HalfSpine = profile.HalfSpine,
            Spine = profile.HalfSpine > Length.Zero ? facing ?? new Point2(profile.HalfSpine, Length.Zero) : null,
            Under = under,
            Rise = battlefield is null || under ? Length.Zero : RaisedGrounds.HeightAt(battlefield, at),
        };
    }

    // A model on the table, as the rules measure it.
    public static ModelBody Of(MatchState state, ModelState model)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(model);
        return Board.BodyOf(state, model) ?? throw new ArgumentException("The model is not on the table.", nameof(model));
    }

    // The rectangle the base just fits in.
    public (Length MinX, Length MinY, Length MaxX, Length MaxY) Box
    {
        get
        {
            var (a, b) = (Back, Front);
            return (Min(a.X, b.X) - Cap, Min(a.Y, b.Y) - Cap, Max(a.X, b.X) + Cap, Max(a.Y, b.Y) + Cap);
            static Length Min(Length v, Length w) => v < w ? v : w;
            static Length Max(Length v, Length w) => v < w ? w : v;
        }
    }

    // The same base moved on the table at the same elevation. A move that can change level uses Board.BodyAt instead.
    public ModelBody At(Point2 centre) => new(Id, centre, Radius, Elevation) { Narrow = Narrow, HalfSpine = HalfSpine, Spine = Spine, Rise = Rise, Under = Under };

    public ModelBody AtElevation(Length elevation) => new(Id, Centre, Radius, elevation) { Narrow = Narrow, HalfSpine = HalfSpine, Spine = Spine, Rise = Rise, Under = Under };

    public override string ToString() => Elevation == Length.Zero
        ? $"{Id} at {Centre}, radius {Radius}"
        : $"{Id} at {Centre}, radius {Radius}, {Elevation} up";
}

// Distance helpers between bases. Measurements run between the nearest points of the two bases (p. 30; range p. 43).
// A base is a flat disc at its elevation. Two bases at the same elevation are measured exactly as before (edge to edge
// on the table); at different elevations the nearest points are found in three dimensions (towers proposal, U70).
public static class Measure
{
    // Bases that lie on the table this far apart or nearer (less when strict), seen from above.
    internal static bool PlanNear(ModelBody a, ModelBody b, Length distance, bool strict) =>
        a.IsOval || b.IsOval
            ? Convex.Near([a.Back, a.Front], [b.Back, b.Front], a.Cap + b.Cap + distance, strict)
            : ExactMath.Near(a.Centre, b.Centre, a.Radius + b.Radius + distance, strict);

    internal static bool PlanOverlap(ModelBody a, ModelBody b) => PlanNear(a, b, Length.Zero, strict: true);

    // Does the mover's base, going straight from a to b without turning, come this near the other base, seen from above?
    internal static bool Sweeps(ModelBody mover, Point2 a, Point2 b, ModelBody other, Length distance, bool strict)
    {
        if (!mover.IsOval && !other.IsOval)
        {
            return Shapes.PointNearSegment(other.Centre, a, b, mover.Radius + other.Radius + distance, strict);
        }
        var (from, to) = (mover.At(a), mover.At(b));
        return Convex.Near([from.Back, from.Front, to.Front, to.Back], [other.Back, other.Front], mover.Cap + other.Cap + distance, strict);
    }

    // Is the nearest point of the base at most this far from the point (less when strict), seen from above?
    internal static bool PlanNear(ModelBody a, Point2 point, Length distance, bool strict) =>
        a.IsOval ? Shapes.PointNearSegment(point, a.Back, a.Front, a.Cap + distance, strict) : ExactMath.Near(a.Centre, point, a.Radius + distance, strict);

    // How far the base reaches from its centre in that direction (a unit vector), in thousandths: its radius, or an oval's
    // edge found to the thousandth.
    public static long EdgeAlong(ModelBody body, double dx, double dy)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.IsOval)
        {
            return body.Radius.Thousandths;
        }
        long edge = 0, past = body.Longest.Thousandths + 1;
        while (past - edge > 1)
        {
            var mid = (edge + past) / 2;
            var p = new Point2(body.Centre.X + Length.FromThousandths((long)Math.Round(dx * mid)), body.Centre.Y + Length.FromThousandths((long)Math.Round(dy * mid)));
            (edge, past) = PlanNear(body, p, Length.Zero, strict: false) ? (mid, past) : (edge, mid);
        }
        return edge;
    }

    // Does the straight line from a to b touch the base, seen from above?
    internal static bool LineMeets(ModelBody body, Point2 a, Point2 b) =>
        body.IsOval ? Convex.Near([a, b], [body.Back, body.Front], body.Cap, strict: false) : Shapes.PointNearSegment(body.Centre, a, b, body.Radius, strict: false);

    // How far apart two bases are in height. Raised ground is measured as level (U197), except between a model under a
    // bridge and one on the raised ground, which are its height apart.
    public static Length Apart(ModelBody a, ModelBody b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var level = a.Under == b.Under ? 0 : (a.Under ? b : a).Rise.Thousandths;
        return Length.FromThousandths(level == 0 ? Math.Abs(a.Elevation.Thousandths - b.Elevation.Thousandths) : level + (a.Under ? b : a).Elevation.Thousandths);
    }

    public static bool SameLevel(ModelBody a, ModelBody b) => Apart(a, b) == Length.Zero;

    // Is the distance between the nearest points of the two bases at most the distance (rulebook "within")? Exact.
    public static bool IsWithin(ModelBody a, ModelBody b, Length distance)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var reach = a.Cap + b.Cap;
        var dz = (Int128)Apart(a, b).Thousandths;
        if (dz == 0)
        {
            return PlanNear(a, b, distance, strict: false);
        }
        var d = (Int128)distance.Thousandths;
        if (dz > d)
        {
            return false;
        }
        // Horizontal gap h = max(0, c - R) with c the centres' distance and R the two radii; within when h^2 + dz^2 <= d^2,
        // that is c <= R + s with s^2 = d^2 - dz^2. Squared without roots: c^2 - R^2 - s^2 <= 2Rs.
        // With an oval base c is the distance between the spines, whose square is a fraction (U220).
        var c2 = a.IsOval || b.IsOval ? Convex.DistanceSquared([a.Back, a.Front], [b.Back, b.Front]) : ExactMath.Ratio.Of(ExactMath.DistanceSquared(a.Centre, b.Centre), 1);
        return Slanted(c2, reach.Thousandths, d * d - dz * dz);
    }

    // c <= r + s, given c^2 as a fraction and s^2.
    internal static bool Slanted(ExactMath.Ratio c2, Int128 r, Int128 s2)
    {
        var left = c2.Num - (r * r + s2) * c2.Den;
        return left <= 0 || left * left <= 4 * r * r * s2 * c2.Den * c2.Den;
    }

    // Do the bases overlap? Touching bases do not overlap, and bases at different elevations never do.
    public static bool Overlap(ModelBody a, ModelBody b) =>
        SameLevel(a, b) && PlanOverlap(a, b);

    // In contact: the bases touch or overlap (p. 30); bases at different elevations are not in contact.
    public static bool InContact(ModelBody a, ModelBody b) =>
        SameLevel(a, b) && PlanNear(a, b, Length.Zero, strict: false);

    // The distance between the nearest points rounded up to the next thousandth of an inch (overlapping bases report
    // zero). For display and reports only; rules use IsWithin and Overlap.
    public static Length Gap(ModelBody a, ModelBody b)
    {
        var spines = a.IsOval || b.IsOval ? Convex.DistanceSquared([a.Back, a.Front], [b.Back, b.Front]) : ExactMath.Ratio.Of(ExactMath.DistanceSquared(a.Centre, b.Centre), 1);
        var centres = (long)ExactMath.CeilSqrt(ExactMath.CeilDiv(spines.Num, spines.Den));
        var flat = Math.Max(0, centres - a.Cap.Thousandths - b.Cap.Thousandths);
        var dz = Apart(a, b).Thousandths;
        return Length.FromThousandths(dz == 0 ? flat : (long)ExactMath.CeilSqrt((Int128)flat * flat + (Int128)dz * dz));
    }
}
