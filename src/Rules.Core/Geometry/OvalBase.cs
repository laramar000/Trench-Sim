namespace Rules.Core.Geometry;

// Oval bases (U235). An oval base is played as a capsule of the same length and width: every point within half its short
// side (Cap) of a straight spine. The spine is kept as the offset from the base's centre to its front end, so the base is
// the points within Cap of the segment Centre - Spine to Centre + Spine. With that shape every distance is a distance
// between straight-edged convex shapes, decided exactly in integers. A round base has no spine and never comes here.
internal static class Convex
{
    // The nearest approach of two convex shapes given by their corners in order (one point, a segment, a rectangle or the
    // strip a segment sweeps), squared, as a fraction of square thousandths; zero when they touch or overlap.
    public static ExactMath.Ratio DistanceSquared(Point2[] a, Point2[] b)
    {
        if (Holds(a, b[0]) || Holds(b, a[0]) || Cross(a, b))
        {
            return ExactMath.Ratio.Of(0, 1);
        }
        var best = new ExactMath.Ratio(Int128.MaxValue / 2, 0);
        Nearest(a, b, ref best);
        Nearest(b, a, ref best);
        return best;
    }

    public static bool Near(Point2[] a, Point2[] b, Length reach, bool strict)
    {
        var d = DistanceSquared(a, b);
        var limit = (Int128)reach.Thousandths * reach.Thousandths * d.Den;
        return strict ? d.Num < limit : d.Num <= limit;
    }

    // Between corners of one shape and edges of the other: two convex shapes that do not meet are nearest at a corner.
    private static void Nearest(Point2[] corners, Point2[] edges, ref ExactMath.Ratio best)
    {
        foreach (var p in corners)
        {
            for (var i = 0; i < edges.Length; i++)
            {
                var d = ToSegment(p, edges[i], edges[(i + 1) % edges.Length]);
                if (best.Den == 0 || d.CompareTo(best) < 0)
                {
                    best = d;
                }
            }
        }
    }

    private static ExactMath.Ratio ToSegment(Point2 p, Point2 a, Point2 b)
    {
        Int128 dx = b.X.Thousandths - a.X.Thousandths, dy = b.Y.Thousandths - a.Y.Thousandths;
        Int128 wx = p.X.Thousandths - a.X.Thousandths, wy = p.Y.Thousandths - a.Y.Thousandths;
        var dd = dx * dx + dy * dy;
        var along = wx * dx + wy * dy;
        if (dd == 0 || along <= 0)
        {
            return new ExactMath.Ratio(wx * wx + wy * wy, 1);
        }
        if (along >= dd)
        {
            return new ExactMath.Ratio(ExactMath.DistanceSquared(p, b), 1);
        }
        var across = wx * dy - wy * dx;
        return new ExactMath.Ratio(across * across, dd);
    }

    // Which side of the line a-b the point is on: positive left, negative right, zero on it.
    private static int Side(Point2 a, Point2 b, Point2 p) => Int128.Sign(
        (Int128)(b.X.Thousandths - a.X.Thousandths) * (p.Y.Thousandths - a.Y.Thousandths)
        - (Int128)(b.Y.Thousandths - a.Y.Thousandths) * (p.X.Thousandths - a.X.Thousandths));

    // Strictly inside; a point on the edge is found by the distances.
    private static bool Holds(Point2[] shape, Point2 p)
    {
        if (shape.Length < 3)
        {
            return false;
        }
        var side = 0;
        for (var i = 0; i < shape.Length; i++)
        {
            var (a, b) = (shape[i], shape[(i + 1) % shape.Length]);
            if (a == b)
            {
                continue;
            }
            var s = Side(a, b, p);
            if (s == 0 || side != 0 && s != side)
            {
                return false;
            }
            side = s;
        }
        return side != 0;
    }

    // An edge of one passes right through an edge of the other; mere touching is found by the distances.
    private static bool Cross(Point2[] a, Point2[] b)
    {
        for (var i = 0; i < a.Length; i++)
        {
            var (p, q) = (a[i], a[(i + 1) % a.Length]);
            for (var j = 0; j < b.Length; j++)
            {
                var (u, v) = (b[j], b[(j + 1) % b.Length]);
                if (Side(p, q, u) * Side(p, q, v) < 0 && Side(u, v, p) * Side(u, v, q) < 0)
                {
                    return true;
                }
            }
        }
        return false;
    }
}

// Which way an oval base points (U235). It points along the way it last moved; where its base cannot lie that way (another
// base, terrain it cannot stand on, a tower's edge, the edge of the table) it keeps the way it pointed, or else takes the
// nearest of 128 directions that fits. Turning is free and is only ever part of being moved or set up.
internal static class Headings
{
    private static readonly Point2 Origin = new(Length.Zero, Length.Zero);

    // The spine from a towards b; the other one given when the two are the same point.
    public static Point2 Along(Point2 a, Point2 b, Length half, Point2 otherwise)
    {
        Int128 dx = b.X.Thousandths - a.X.Thousandths, dy = b.Y.Thousandths - a.Y.Thousandths;
        var length = ExactMath.FloorSqrt((dx * dx + dy * dy) * 1_000_000);
        return length == 0 ? otherwise : new Point2(Scaled(dx, half, length), Scaled(dy, half, length));
    }

    private static Length Scaled(Int128 delta, Length half, Int128 length)
    {
        var n = delta * half.Thousandths * 1000;
        return Length.FromThousandths((long)(n >= 0 ? (n + length / 2) / length : -((-n + length / 2) / length)));
    }

    // The way wanted, the way it points now, then the 128 directions, the nearest to the one wanted first (a quarter turn
    // either way covers them all: the base is the same from both ends).
    public static IEnumerable<Point2> Candidates(Point2 wanted, Point2? now, Length half)
    {
        yield return wanted;
        if (now is { } keep && keep != wanted)
        {
            yield return keep;
        }
        var nearest = 0;
        Int128 best = Int128.MinValue;
        for (var j = 0; j < Charging.Contacts; j++)
        {
            var p = Charging.RingPoint(Origin, half.Thousandths, j);
            var dot = (Int128)p.X.Thousandths * wanted.X.Thousandths + (Int128)p.Y.Thousandths * wanted.Y.Thousandths;
            if (dot > best)
            {
                (nearest, best) = (j, dot);
            }
        }
        for (var i = 0; i <= Charging.Contacts / 4; i++)
        {
            yield return Charging.RingPoint(Origin, half.Thousandths, (nearest + i) % Charging.Contacts);
            if (i > 0)
            {
                yield return Charging.RingPoint(Origin, half.Thousandths, (nearest - i + Charging.Contacts) % Charging.Contacts);
            }
        }
    }

    // Can the base rest exactly so: more than half on the table, on no other base, clear of terrain nothing stands on,
    // wholly on a tower's platform or clear of every tower, and wholly on or off the Dragon?
    public static bool Rests(Battlefield field, ModelBody body, IEnumerable<ModelBody> others)
    {
        // Under a bridge, or on the ground with an end of the base under it, what stands on the deck is in nobody's way (U197).
        var fits = !body.Under && Fits(field, body)
            || (body.Under || body.Rise == Length.Zero) && Bridges.Any(field) && Fits(Bridges.Below(field), body);
        if (!fits || others.Any(o => o.Id != body.Id && Measure.Overlap(body, o)))
        {
            return false;
        }
        return field.Area.MoreThanHalfInside(body) == AreaDecision.MoreThanHalf;
    }

    private static bool Fits(Battlefield field, ModelBody body)
    {
        foreach (var terrain in field.Terrain)
        {
            if (terrain.IsTower)
            {
                var on = body.Elevation > Length.Zero && terrain.Footprint.ContainsInside(body.Centre);
                if (on ? !terrain.Footprint.Inside(body) : terrain.Footprint.Overlaps(body))
                {
                    return false;
                }
            }
            else if (!terrain.IsWalkable && terrain.Footprint.Overlaps(body))
            {
                return false;
            }
        }
        return Mounts.Straddled(field, body) is null;
    }

    // The base there, pointing the way wanted if it can rest so, else the first way it can; the way wanted when it can
    // rest there in no way at all (the caller's own checks then refuse the place). A round base comes back as it is.
    public static ModelBody Settle(Battlefield? field, ModelBody body, Point2? wanted, IReadOnlyCollection<ModelBody> others, Func<ModelBody, bool>? also = null)
    {
        if (body.Spine is not { } now)
        {
            return body;
        }
        var first = body with { Spine = wanted ?? now };
        if (field is null)
        {
            return first;
        }
        // No way round helps when the narrowest part of the base, a disc about its centre, is already in the way.
        var core = body with { Spine = Origin };
        if (others.Any(o => o.Id != body.Id && Measure.Overlap(core, o))
            || field.Terrain.Any(t => !t.IsWalkable && !t.IsTower && t.Footprint.Overlaps(core)))
        {
            return first;
        }
        foreach (var spine in Candidates(wanted ?? now, now, body.HalfSpine))
        {
            var tried = body with { Spine = spine };
            if ((also is null || also(tried)) && Rests(field, tried, others))
            {
                return tried;
            }
        }
        return first;
    }

    // The way the base points along each leg of a path (path[0] is where it stands): along the leg unless that would take it
    // across an enemy base or over a platform's edge. Empty for a round base.
    public static IReadOnlyList<Point2> ForLegs(Battlefield field, ModelBody mover, IReadOnlyList<Point2> path, IReadOnlyCollection<ModelBody> enemies)
    {
        if (mover.Spine is not { } now)
        {
            return [];
        }
        var spines = new List<Point2>(path.Count - 1);
        for (var i = 1; i < path.Count; i++)
        {
            var (a, b) = (path[i - 1], path[i]);
            var wanted = Along(a, b, mover.HalfSpine, now);
            var platform = Towers.TowerAt(field, a) is { } from && Towers.TowerAt(field, b) == from ? from : null;
            var height = Towers.ElevationAt(field, a);
            var met = enemies.Where(e => e.Id != mover.Id && e.Elevation == height).ToList();
            bool Free(Point2 s) =>
                (platform is null || platform.Footprint.Inside(mover.At(a) with { Spine = s }) && platform.Footprint.Inside(mover.At(b) with { Spine = s }))
                && !met.Any(e => Measure.Sweeps(mover with { Spine = s }, a, b, e, Length.Zero, strict: true));
            now = Candidates(wanted, now, mover.HalfSpine).Where(Free).Select(s => (Point2?)s).FirstOrDefault() ?? wanted;
            spines.Add(now);
        }
        return spines;
    }

    // How far out from the target's centre along `outward` the mover first stands clear of it, pointing as it would coming
    // straight from `from`.
    public static long FirstClear(ModelBody mover, ModelBody target, Point2 from, Func<long, Point2> outward)
    {
        long low = 0, high = (mover.Longest + target.Longest).Thousandths + 4;
        while (low < high)
        {
            var mid = (low + high) / 2;
            var at = outward(mid);
            if (Measure.PlanOverlap(mover.At(at) with { Spine = mover.Spine is { } s ? Along(from, at, mover.HalfSpine, s) : null }, target))
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }
        return low;
    }
}
