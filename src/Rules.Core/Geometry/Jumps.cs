using System.Collections.Immutable;

namespace Rules.Core.Geometry;

// Where a failed jump may drop the model: the ground beside one end of the gap, how far down, and what it falls from.
public sealed record JumpFall(string From, Point2 At, Length Drop);

// Jumping across a gap (rules 1.1, U198): Width is the gap along the leg, Rise how much higher the far side is, and Falls the
// two sides, the one the opponent would choose first (the greater drop; on a tie the nearer).
public sealed record Jump(Length Width, Length Rise, ImmutableArray<JumpFall> Falls);

// The gaps of this table are the space between two towers or sheer hills, and a pit (Hunt for Heroes, U191). A leg from one
// tower's top straight to another's, or over a pit from edge to edge, is a jump: a Risky Success Roll at the gap. Trenches
// are Open (their walls are under 3" high) and need none.
public static class Jumps
{
    public const string Ref = "1.1 (Climbing & Jumping)";
    public const string TooFarText = "A model can jump a gap no wider than half its Movement (a higher far side counts as more gap).";
    public const string BlockedText = "Nothing may stand in a gap that is jumped, and there must be room to fall.";

    // Does this leg cross a gap rather than follow the ground?
    public static bool Is(Battlefield field, Point2 a, Point2 b)
    {
        ArgumentNullException.ThrowIfNull(field);
        var (from, to) = (Towers.TowerAt(field, a), Towers.TowerAt(field, b));
        return from is not null ? to is not null && to != from : to is null && PitCrossed(field, a, b) is not null;
    }

    private static Pit? PitCrossed(Battlefield field, Point2 a, Point2 b) =>
        field.Pits.IsDefaultOrEmpty || Pits.At(field, a) is not null || Pits.At(field, b) is not null ? null
            : field.Pits.FirstOrDefault(p => Shapes.PointNearSegment(p.Centre, a, b, Pit.Radius, strict: true));

    // The jump a leg makes, or null when it makes none or something stands in the gap.
    public static Jump? Across(Battlefield field, Length radius, Point2 a, Point2 b)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (!Is(field, a, b))
        {
            return null;
        }
        if (Towers.TowerAt(field, a) is not { } from)
        {
            var pit = PitCrossed(field, a, b)!;
            return field.Pits.Any(p => p != pit && Shapes.PointNearSegment(p.Centre, a, b, Pit.Radius, strict: true)) ? null : AcrossPit(pit, radius, a, b);
        }
        var to = Towers.TowerAt(field, b)!;
        if (field.Terrain.Any(t => t.IsTower && t != from && t != to && t.Footprint.SweptCircleOverlaps(a, b, radius)))
        {
            return null;
        }
        var leaves = PointAt(a, b, from.Footprint.Crossings(a, b)[^1].Hi);
        var reaches = PointAt(a, b, to.Footprint.Crossings(a, b)[0].Lo);
        var (high, far) = (from.Climb!.Height, to.Climb!.Height);
        var near = new JumpFall(from.Id, Beside(from.Footprint.Bounds, leaves, radius), high);
        var other = new JumpFall(to.Id, Beside(to.Footprint.Bounds, reaches, radius), far);
        return new Jump(Distance(leaves, reaches), far > high ? far - high : Length.Zero, far > high ? [other, near] : [near, other]);
    }

    private static Jump AcrossPit(Pit pit, Length radius, Point2 a, Point2 b)
    {
        Int128 dx = b.X.Thousandths - a.X.Thousandths, dy = b.Y.Thousandths - a.Y.Thousandths;
        Int128 cx = pit.Centre.X.Thousandths - a.X.Thousandths, cy = pit.Centre.Y.Thousandths - a.Y.Thousandths;
        var length = dx * dx + dy * dy;
        var off = cx * dy - cy * dx;
        Int128 r = Pit.Radius.Thousandths;
        var chord = ExactMath.CeilSqrt(ExactMath.CeilDiv(4 * (r * r * length - off * off), length));
        var middle = PointAt(a, b, new ExactMath.Ratio(cx * dx + cy * dy, length));
        // Into the middle of the stretch it jumped, or the pit's own middle where the base would not fit there.
        var fits = ExactMath.Near(middle, pit.Centre, Pit.Radius - radius, strict: false);
        var middleOfPit = new JumpFall(pit.Id, pit.Centre, pit.Depth);
        return new Jump(Length.FromThousandths((long)chord), Length.Zero, fits ? [new JumpFall(pit.Id, middle, pit.Depth), middleOfPit] : [middleOfPit]);
    }

    private static Point2 PointAt(Point2 a, Point2 b, ExactMath.Ratio t) =>
        new(Along(a.X, b.X, t), Along(a.Y, b.Y, t));

    private static Length Along(Length a, Length b, ExactMath.Ratio t) =>
        Length.FromThousandths(a.Thousandths + (long)((2 * (b.Thousandths - (Int128)a.Thousandths) * t.Num + t.Den) / (2 * t.Den)));

    private static Length Distance(Point2 a, Point2 b) => Length.FromThousandths((long)ExactMath.CeilSqrt(ExactMath.DistanceSquared(a, b)));

    // Where a base stands on the ground touching the side of the footprint this edge point is on.
    private static Point2 Beside(Rect r, Point2 edge, Length radius)
    {
        var sides = new (long Gap, Point2 At)[]
        {
            (Math.Abs((edge.X - r.Min.X).Thousandths), new(r.Min.X - radius, edge.Y)),
            (Math.Abs((r.Max.X - edge.X).Thousandths), new(r.Max.X + radius, edge.Y)),
            (Math.Abs((edge.Y - r.Min.Y).Thousandths), new(edge.X, r.Min.Y - radius)),
            (Math.Abs((r.Max.Y - edge.Y).Thousandths), new(edge.X, r.Max.Y + radius)),
        };
        return sides.MinBy(s => s.Gap).At;
    }
}
