using System.Collections.Immutable;

namespace Rules.Core.Geometry;

// Rules 1.1 FLYING (U202): a model that flies moves over models and terrain of any kind; only where it lands counts. The
// distance is the way over the table, each leg rounded up, and the difference in height between where it takes off and where it lands. It
// lands as any move ends: on the battlefield, clear of terrain nothing stands on and of every base, wholly on or off a
// platform, and more than 1" from enemies unless it charges or was within 1" of them. It needs no roll to go up or down.
internal static class Flight
{
    internal static MoveResult Check(Battlefield field, ModelBody mover, IReadOnlyList<Point2> path, Length allowance, IEnumerable<Obstacle> others, string? chargeTargetId, bool retreat)
    {
        var landed = Landed(field, mover, path[^1]);
        if (mover.IsOval)
        {
            landed = landed with { Spine = Facing(field, mover, path, [.. others.Select(o => o.Body)]) };
        }
        var cost = Cost(mover, path, landed);
        // Past the table's edge and the distance, only where it lands is refused.
        MoveResult No(MoveRefusal reason, string text, string rule, string? subject = null) => new(false, reason, text, rule, cost, subject) { OnlyTheEnd = reason is not (MoveRefusal.OffBattlefield or MoveRefusal.PathTooLong) };
        if (path.Skip(1).Any(p => field.Area.MoreThanHalfInside(mover.At(p)) != AreaDecision.MoreThanHalf))
        {
            return No(MoveRefusal.OffBattlefield, "A model cannot move off the battlefield; more than half its base must stay on it.", "1.0.2 pp. 31, 35");
        }
        if (cost > allowance)
        {
            return No(MoveRefusal.PathTooLong, $"The path costs {cost} but the model can move {allowance}.", "1.0.2 p. 35");
        }
        var met = others.Where(o => o.Body.Id != mover.Id).OrderBy(o => o.Body.Id, StringComparer.Ordinal).ToList();
        if (Placement.Check(field with { Airborne = false }, landed, met.Select(o => o.Body)) is { IsLegal: false } place)
        {
            return No(place.Reason == PlacementRefusal.OverlapsBase ? MoveRefusal.EndsOnBase : MoveRefusal.CrossesBlockingTerrain, place.Text, place.RuleRef);
        }
        foreach (var enemy in met.Where(o => o.Relation == Relation.Enemy).Select(o => o.Body))
        {
            var (before, after) = (Measure.IsWithin(mover, enemy, Length.Inch), Measure.IsWithin(landed, enemy, Length.Inch));
            if (before && !after && !retreat)
            {
                return No(MoveRefusal.LeavesEnemyZone, "A model that starts within 1\" of an enemy must stay within 1\" of it throughout (or retreat).", "1.0.2 p. 35", enemy.Id);
            }
            if (!before && after && enemy.Id != chargeTargetId && (chargeTargetId is null || !retreat && !Near(landed, met, chargeTargetId)))
            {
                return No(MoveRefusal.EntersEnemyZone, "A model can only move within 1\" of an enemy by charging.", "1.0.2 pp. 35, 36", enemy.Id);
            }
        }
        return new MoveResult(true, null, "The move is legal.", "1.0.2 p. 35", cost, null) { Facing = landed.Spine };
    }

    // Oval bases (U235): it lands pointing the way it flew, or the nearest way it fits there.
    internal static Point2? Facing(Battlefield field, ModelBody mover, IReadOnlyList<Point2> path, IReadOnlyCollection<ModelBody> others) =>
        Headings.Settle(field, Landed(field, mover, path[^1]), Headings.Along(path[^2], path[^1], mover.HalfSpine, mover.Spine!.Value), others).Spine;

    // A charge that reaches its target may end near other enemies too.
    private static bool Near(ModelBody landed, List<Obstacle> met, string id) => met.FirstOrDefault(o => o.Body.Id == id)?.Body is { } target && Measure.IsWithin(landed, target, Length.Inch);

    private static ModelBody Landed(Battlefield field, ModelBody mover, Point2 at) =>
        new(mover.Id, at, mover.Radius, Towers.ElevationAt(field, at)) { Narrow = mover.Narrow, HalfSpine = mover.HalfSpine, Spine = mover.Spine, Rise = RaisedGrounds.HeightAt(field, at) };

    private static Length Cost(ModelBody mover, IReadOnlyList<Point2> path, ModelBody landed)
    {
        var way = 0L;
        for (var i = 1; i < path.Count; i++)
        {
            way += CeilingDistance(path[i - 1], path[i]);
        }
        return Length.FromThousandths(way + Math.Abs((landed.Elevation + landed.Rise).Thousandths - (mover.Elevation + mover.Rise).Thousandths));
    }

    private static long CeilingDistance(Point2 a, Point2 b)
    {
        var squared = ExactMath.DistanceSquared(a, b);
        var root = (long)ExactMath.FloorSqrt(squared);
        return (Int128)root * root == squared ? root : root + 1;
    }

    // A charge through the air: straight at the target into base contact, or else to the free place in contact nearest to
    // that; falling short, as far along the straight way as it can land.
    internal static ChargePlan Plan(Battlefield field, ModelBody mover, ModelBody target, Length reach, IReadOnlyList<Obstacle> others)
    {
        foreach (var at in Contacts(field, mover, target))
        {
            if (Check(field, mover, [mover.Centre, at], reach, others, target.Id, retreat: true) is { IsLegal: true } whole && Measure.IsWithin(Landed(field, mover, at) with { Spine = whole.Facing }, target, Length.Inch))
            {
                return new ChargePlan([at], whole.Cost, true);
            }
        }
        var distance = (long)ExactMath.FloorSqrt(ExactMath.DistanceSquared(mover.Centre, target.Centre));
        for (var d = Math.Min(reach.Thousandths, distance - 1); d >= Step; d -= Step)
        {
            var at = Along(mover.Centre, target.Centre, d, distance);
            if (Check(field, mover, [mover.Centre, at], reach, others, null, retreat: true) is { IsLegal: true } part)
            {
                return new ChargePlan([at], part.Cost, false);
            }
        }
        return new ChargePlan([], Length.Zero, false);
    }

    internal static MoveResult Route(Battlefield field, ModelBody mover, ModelBody target, IReadOnlyList<Obstacle> others)
    {
        var plan = Plan(field, mover, target, Charging.MaxMovement, others);
        return plan.Reached
            ? new MoveResult(true, null, "The move is legal.", "1.0.2 p. 36", plan.Cost, null)
            : new MoveResult(false, MoveRefusal.NoRoute, "There is no place in contact with the target within 12\" for a flying model to land.", "1.0.2 p. 36", plan.Cost, target.Id);
    }

    private const long Step = 100;

    private static Point2 Along(Point2 from, Point2 to, long part, long whole) => new(
        Length.FromThousandths(from.X.Thousandths + (long)((Int128)(to.X.Thousandths - from.X.Thousandths) * part / whole)),
        Length.FromThousandths(from.Y.Thousandths + (long)((Int128)(to.Y.Thousandths - from.Y.Thousandths) * part / whole)));

    private static IEnumerable<Point2> Contacts(Battlefield field, ModelBody mover, ModelBody target)
    {
        if (mover.IsOval || target.IsOval)
        {
            // Oval bases (U235): the places round the target where the bases just touch, nearest first.
            foreach (var at in Enumerable.Range(0, Charging.Contacts)
                .Select(j => Charging.RingPoint(target.Centre, Headings.FirstClear(mover, target, mover.Centre, d => Charging.RingPoint(target.Centre, d, j)), j))
                .OrderBy(p => ExactMath.DistanceSquared(p, mover.Centre)))
            {
                yield return at;
            }
            yield break;
        }
        var ring = (mover.Radius + target.Radius).Thousandths + 2;
        var whole = (long)ExactMath.FloorSqrt(ExactMath.DistanceSquared(target.Centre, mover.Centre));
        if (whole > 0)
        {
            yield return Along(target.Centre, mover.Centre, ring, whole);
        }
        foreach (var at in Enumerable.Range(0, Charging.Contacts).Select(j => Charging.RingPoint(target.Centre, ring + 1, j))
            .OrderBy(p => ExactMath.DistanceSquared(p, mover.Centre)))
        {
            yield return at;
        }
    }
}
