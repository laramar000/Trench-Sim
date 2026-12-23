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

    // The disc the base keeps clear of terrain along a move (U136): half its radius, or half the short side's.
    public Length PassRadius => Movement.PassRadius(Narrow is { } narrow && narrow < Radius ? narrow : Radius);

    // The base of a model with this profile, standing at this point at the elevation the battlefield gives it.
    public static ModelBody Standing(Battlefield? battlefield, string id, ModelProfile profile, Point2 at, bool under = false)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new ModelBody(id, at, profile.BaseRadius, battlefield is null || under ? Length.Zero : Towers.ElevationAt(battlefield, at))
        {
            Narrow = profile.NarrowRadius,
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

    // The same base moved on the table at the same elevation. A move that can change level uses Board.BodyAt instead.
    public ModelBody At(Point2 centre) => new(Id, centre, Radius, Elevation) { Narrow = Narrow, Rise = Rise, Under = Under };

    public ModelBody AtElevation(Length elevation) => new(Id, Centre, Radius, elevation) { Narrow = Narrow, Rise = Rise, Under = Under };

    public override string ToString() => Elevation == Length.Zero
        ? $"{Id} at {Centre}, radius {Radius}"
        : $"{Id} at {Centre}, radius {Radius}, {Elevation} up";
}

// Distance helpers between bases. Measurements run between the nearest points of the two bases (p. 30; range p. 43).
// A base is a flat disc at its elevation. Two bases at the same elevation are measured exactly as before (edge to edge
// on the table); at different elevations the nearest points are found in three dimensions (towers proposal, U70).
public static class Measure
{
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
        var reach = a.Radius + b.Radius;
        var dz = (Int128)Apart(a, b).Thousandths;
        if (dz == 0)
        {
            return ExactMath.Near(a.Centre, b.Centre, reach + distance, strict: false);
        }
        var d = (Int128)distance.Thousandths;
        if (dz > d)
        {
            return false;
        }
        // Horizontal gap h = max(0, c - R) with c the centres' distance and R the two radii; within when h^2 + dz^2 <= d^2,
        // that is c <= R + s with s^2 = d^2 - dz^2. Squared without roots: c^2 - R^2 - s^2 <= 2Rs.
        var c2 = (Int128)ExactMath.DistanceSquared(a.Centre, b.Centre);
        var r = (Int128)reach.Thousandths;
        var s2 = d * d - dz * dz;
        var left = c2 - r * r - s2;
        return left <= 0 || left * left <= 4 * r * r * s2;
    }

    // Do the bases overlap? Touching bases do not overlap, and bases at different elevations never do.
    public static bool Overlap(ModelBody a, ModelBody b) =>
        SameLevel(a, b) && ExactMath.Near(a.Centre, b.Centre, a.Radius + b.Radius, strict: true);

    // In contact: the bases touch or overlap (p. 30); bases at different elevations are not in contact.
    public static bool InContact(ModelBody a, ModelBody b) =>
        SameLevel(a, b) && ExactMath.Near(a.Centre, b.Centre, a.Radius + b.Radius, strict: false);

    // The distance between the nearest points rounded up to the next thousandth of an inch (overlapping bases report
    // zero). For display and reports only; rules use IsWithin and Overlap.
    public static Length Gap(ModelBody a, ModelBody b)
    {
        var centres = (long)ExactMath.CeilSqrt(ExactMath.DistanceSquared(a.Centre, b.Centre));
        var flat = Math.Max(0, centres - a.Radius.Thousandths - b.Radius.Thousandths);
        var dz = Apart(a, b).Thousandths;
        return Length.FromThousandths(dz == 0 ? flat : (long)ExactMath.CeilSqrt((Int128)flat * flat + (Int128)dz * dz));
    }
}
