namespace Rules.Core.Geometry;

public enum AreaDecision
{
    MoreThanHalf,
    HalfOrLess,

    // The area is within the method's numeric resolution of exactly half. Callers must treat this as
    // "not more than half" (the conservative answer); it is reported separately so the limit is visible.
    TooCloseToCall,
}

// The rulebook lets part of a base hang over the edge of the battlefield only if MORE THAN HALF of the
// base is on the battlefield (Model Placement, p. 31). This decides that exactly where it can and by
// guaranteed-bound integer integration elsewhere, with no floating point.
//
//  * Circle wholly inside, or not overlapping at all: exact.
//  * Circle crossing exactly one edge line: exact. More than half is inside if and only if the centre is
//    strictly inside that edge.
//  * Circle crossing two or more edge lines (a corner, or a rectangle narrower than the circle): the
//    inside area is bracketed between a lower and an upper bound from slicing the circle into vertical
//    strips (SliceCount), each bound rounded in the safe direction, then compared with the bracket for
//    half the circle's area. Only if the brackets overlap is the answer TooCloseToCall.
internal static class BaseArea
{
    public const int SliceCount = 4000;

    // Pi bracketed by 15 decimal places.
    private const long PiLowE15 = 3_141_592_653_589_793;
    private const long PiHighE15 = 3_141_592_653_589_794;

    public static AreaDecision MoreThanHalfInside(Point2 centre, Length radius, Rect rect)
    {
        if (!Shapes.CircleOverlapsRect(centre, radius, rect))
        {
            return AreaDecision.HalfOrLess;
        }

        long cx = centre.X.Thousandths, cy = centre.Y.Thousandths, r = radius.Thousandths;
        long minX = rect.Min.X.Thousandths, maxX = rect.Max.X.Thousandths;
        long minY = rect.Min.Y.Thousandths, maxY = rect.Max.Y.Thousandths;
        var left = cx - r < minX;
        var right = cx + r > maxX;
        var bottom = cy - r < minY;
        var top = cy + r > maxY;
        var crossed = (left ? 1 : 0) + (right ? 1 : 0) + (bottom ? 1 : 0) + (top ? 1 : 0);

        if (crossed == 0)
        {
            return AreaDecision.MoreThanHalf;
        }
        if (crossed == 1)
        {
            var strictlyInside = left ? cx > minX : right ? cx < maxX : bottom ? cy > minY : cy < maxY;
            return strictlyInside ? AreaDecision.MoreThanHalf : AreaDecision.HalfOrLess;
        }
        return Numeric(cx, cy, r, minX, maxX, minY, maxY);
    }

    // Inside length of the vertical chord at horizontal offset dx from the centre, using a square-root
    // bound that is rounded up (high) or down (low). The chord's half-height is h; the rectangle clips it.
    private static long ChordLength(long cy, long h, long minY, long maxY) =>
        Math.Max(0, Math.Min(cy + h, maxY) - Math.Max(cy - h, minY));

    // Trench-maps stage S2: a footprint of joined rectangles that do not overlap. More than half is inside the whole
    // shape if it is inside one part; otherwise the parts' guaranteed brackets are added up (the parts do not overlap,
    // so the inside area is the sum) and compared with half the circle as for one rectangle.
    public static AreaDecision MoreThanHalfInside(Point2 centre, Length radius, IReadOnlyList<Rect> parts)
    {
        if (parts.Count == 1)
        {
            return MoreThanHalfInside(centre, radius, parts[0]);
        }
        if (parts.Any(part => MoreThanHalfInside(centre, radius, part) == AreaDecision.MoreThanHalf))
        {
            return AreaDecision.MoreThanHalf;
        }
        long cx = centre.X.Thousandths, cy = centre.Y.Thousandths, r = radius.Thousandths;
        Int128 lower = 0, upper = 0;
        foreach (var part in parts.Where(part => Shapes.CircleOverlapsRect(centre, radius, part)))
        {
            var (low, high) = Bracket(cx, cy, r, part.Min.X.Thousandths, part.Max.X.Thousandths, part.Min.Y.Thousandths, part.Max.Y.Thousandths);
            lower += low;
            upper += high;
        }
        return Decide(lower, upper, r);
    }

    // An oval base (U235). It is the same from both ends, so as for a circle the centre decides when at most one edge line
    // crosses it; at a corner its area is sliced into columns, evaluated in integers, and an area within a thousandth of
    // half the base is too close to call.
    public static AreaDecision MoreThanHalfInside(ModelBody body, IReadOnlyList<Rect> parts)
    {
        long cx = body.Centre.X.Thousandths, cy = body.Centre.Y.Thousandths, r = body.Cap.Thousandths;
        long sx = body.Front.X.Thousandths - cx, sy = body.Front.Y.Thousandths - cy;
        long wide = Math.Abs(sx) + r, tall = Math.Abs(sy) + r;
        Point2[] spine = [body.Back, body.Front];
        var touched = new List<Rect>();
        foreach (var p in parts)
        {
            if (!Convex.Near(spine, [p.Min, new Point2(p.Max.X, p.Min.Y), p.Max, new Point2(p.Min.X, p.Max.Y)], body.Cap, strict: true))
            {
                continue;
            }
            touched.Add(p);
            bool left = cx - wide < p.Min.X.Thousandths, right = cx + wide > p.Max.X.Thousandths, bottom = cy - tall < p.Min.Y.Thousandths, top = cy + tall > p.Max.Y.Thousandths;
            var crossed = (left ? 1 : 0) + (right ? 1 : 0) + (bottom ? 1 : 0) + (top ? 1 : 0);
            var strictlyInside = body.Centre.X > p.Min.X && body.Centre.X < p.Max.X && body.Centre.Y > p.Min.Y && body.Centre.Y < p.Max.Y;
            if (crossed == 0 || crossed == 1 && strictlyInside)
            {
                return AreaDecision.MoreThanHalf;
            }
            if (crossed == 1 && parts.Count == 1)
            {
                return AreaDecision.HalfOrLess;
            }
        }
        if (touched.Count == 0)
        {
            return AreaDecision.HalfOrLess;
        }

        // Columns in tenths of a thousandth, from the base's left end to its right.
        const int Fine = 10;
        if (sx < 0)
        {
            (sx, sy) = (-sx, -sy);
        }
        long fx = sx * Fine, fy = sy * Fine, fr = r * Fine, reach = fx + fr;
        var length = (long)ExactMath.FloorSqrt((Int128)fx * fx + (Int128)fy * fy);
        // How high the base's outline stands above its centre at this column; its foot is the same column's from the other end.
        long Top(long x)
        {
            long Arc(long end, long height) => height + (long)ExactMath.FloorSqrt(Int128.Max(0, (Int128)fr * fr - (Int128)(x - end) * (x - end)));
            if (fx == 0)
            {
                return Arc(0, Math.Abs(fy));
            }
            // Where the straight side meets each round end.
            var lean = (long)((Int128)(-fy) * fr / length);
            return x > fx + lean ? Arc(fx, fy) : x < -fx + lean ? Arc(-fx, -fy) : (long)(((Int128)fy * x + (Int128)fr * length) / fx);
        }
        Int128 inside = 0, whole = 0;
        for (var i = 0; i < SliceCount; i++)
        {
            long from = -reach + 2 * reach * i / SliceCount, to = -reach + 2 * reach * (i + 1) / SliceCount;
            var x = (from + to) / 2;
            long high = Top(x), low = -Top(-x);
            whole += (Int128)(high - low) * (to - from);
            var column = cx * Fine + x;
            foreach (var p in touched)
            {
                if (column > p.Min.X.Thousandths * Fine && column < p.Max.X.Thousandths * Fine)
                {
                    inside += (Int128)Math.Max(0, Math.Min(cy * Fine + high, p.Max.Y.Thousandths * Fine) - Math.Max(cy * Fine + low, p.Min.Y.Thousandths * Fine)) * (to - from);
                }
            }
        }
        var over = 2 * inside - whole;
        return over * 500 > whole ? AreaDecision.MoreThanHalf : -over * 500 > whole ? AreaDecision.HalfOrLess : AreaDecision.TooCloseToCall;
    }

    private static AreaDecision Numeric(long cx, long cy, long r, long minX, long maxX, long minY, long maxY)
    {
        var (lower, upper) = Bracket(cx, cy, r, minX, maxX, minY, maxY);
        return Decide(lower, upper, r);
    }

    // Lower and upper bounds on the area of the circle inside the rectangle, in square thousandths.
    private static (Int128 Lower, Int128 Upper) Bracket(long cx, long cy, long r, long minX, long maxX, long minY, long maxY)
    {
        var xlo = Math.Max(cx - r, minX);
        var xhi = Math.Min(cx + r, maxX);
        var width = xhi - xlo;

        long Low(long x) => ChordLengthAt(x, round: false);
        long High(long x) => ChordLengthAt(x, round: true);
        long ChordLengthAt(long x, bool round)
        {
            var dx = x - cx;
            var rest = (Int128)r * r - (Int128)dx * dx;
            if (rest < 0)
            {
                return 0;
            }
            var h = (long)(round ? ExactMath.CeilSqrt(rest) : ExactMath.FloorSqrt(rest));
            return ChordLength(cy, h, minY, maxY);
        }

        Int128 lower = 0, upper = 0;
        var previous = xlo;
        for (var i = 1; i <= SliceCount; i++)
        {
            var next = xlo + width * i / SliceCount;
            var w = next - previous;
            if (w > 0)
            {
                lower += (Int128)w * Math.Min(Low(previous), Low(next));
                // The chord length rises to the centre column and falls after it, so a strip holding the
                // centre column is bounded by the centre's own length and any other by its larger end.
                upper += (Int128)w * (previous <= cx && cx <= next
                    ? High(cx)
                    : Math.Max(High(previous), High(next)));
            }
            previous = next;
        }

        return (lower, upper);
    }

    private static AreaDecision Decide(Int128 lower, Int128 upper, long r)
    {
        Int128 r2 = (Int128)r * r;
        // Half the circle is pi * r^2 / 2.
        if (lower * 2 * 1_000_000_000_000_000 > (Int128)PiHighE15 * r2)
        {
            return AreaDecision.MoreThanHalf;
        }
        if (upper * 2 * 1_000_000_000_000_000 <= (Int128)PiLowE15 * r2)
        {
            return AreaDecision.HalfOrLess;
        }
        return AreaDecision.TooCloseToCall;
    }
}
