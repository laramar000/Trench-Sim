namespace Rules.Core.Geometry;

public enum Relation
{
    Friendly,
    Enemy,
}

// Another model on the table, as the mover sees it. Down models are included like any other (p. 36).
public sealed record Obstacle(ModelBody Body, Relation Relation);

public enum MoveRefusal
{
    EmptyPath,
    OffBattlefield,
    PathTooLong,
    CrossesBlockingTerrain,
    CrossesEnemyBase,
    EntersEnemyZone,
    LeavesEnemyZone,
    EndsOnBase,

    // A charge only: no route within the 12" a charge can cover reaches the target around the terrain in the way.
    NoRoute,

    // Towers (towers proposal, stage T2): a tower was entered, left or crossed other than by one of its ladders.
    TowerNotByLadder,

    // A model on a tower's platform would have part of its base off the platform.
    OffPlatformEdge,

    // Towers, stage T6: a climb up or down a tower's side (away from its ladders) where none is allowed: in a Retreat or
    // a Charge, a second one in the same move, or one whose starting point the model could not stop at.
    SideClimbNotAllowed,
}

// SideClimb (towers proposal, stage T6, U75): on a legal path that climbs a tower's side away from its ladders, the index
// in the waypoints of the point the climb reaches. The waypoints before it are where the model stops if the Risky
// Success Roll fails (none: it is already at the side). Null for every other path.
public sealed record MoveResult(bool IsLegal, MoveRefusal? Reason, string Text, string RuleRef, Length Cost, string? SubjectId)
{
    public int? SideClimb { get; init; }

    // Rules 1.1 (U198): that leg jumps a gap instead, and where the model lands if the roll fails.
    public JumpFall? Jump { get; init; }

    // Oval bases (U235): the way the base points where the move ends; null for a round base.
    public Point2? Facing { get; init; }

    // Refused only because the model cannot stop there: a longer path may still go through this point (U236). For screens;
    // no rule asks.
    public bool OnlyTheEnd { get; init; }
}

// Checking an ordinary Move (Movement p. 35) along a path of straight legs through the given waypoints.
// The model's centre follows the path and its base sweeps out a strip around it. Confirmed rules are marked
// below; provisional readings are U-numbered in docs/interpretations.md. Everything is integer arithmetic.
//
// Length. Each leg costs its true length, with the part inside Difficult terrain counting double (keyword text;
// proportional for a partial crossing, U8, measured along the centre's path). Each leg is rounded UP to a millionth
// of an inch, the legs are added, and the total is rounded UP once to the next thousandth (U12). The total never
// undercounts, a single leg of exactly the allowance is legal and a thousandth more is not, and splitting a path
// into many short legs costs the same to within a few millionths of an inch per leg, not a thousandth per leg.
//
// Order of refusal (the first that applies wins; ties go to the lowest id): empty path, off the battlefield,
// too long, blocking terrain, towers, enemy base, enemy 1" zone, ending on a base.
//
// Towers (towers proposal, stage T2; U66 to U68, U71). On a battlefield without towers nothing below changes. A tower is
// solid from the ground; on its platform the whole base stays on the platform; the only leg that changes level goes
// from a ladder's foot straight to its top or back (Climb.Foot, Climb.Top), and costs the climb only (rules 1.1; the
// tower's height). Every base is a disc at its elevation: a leg on the ground or on a platform meets only the models
// at its own elevation, and a ladder leg meets the ground models at its foot (the climb happens there) and the models
// at the top along the step over the edge. Towers on one battlefield share one height over 1", so models at different
// elevations are never within 1" of each other (U70).
//
// Climbing a side (stage T6; p. 39, U75, U76). With sideClimb (a Move or a Dash) one leg may also go straight up or down
// a side away from the ladders, shaped and costed like a ladder leg; the result names it (SideClimb) and the turn
// sequence rolls the Risky Success Roll before the model moves. The point where the climb starts must be one the model
// could stop at, since a failed roll leaves it there. Without sideClimb (a Retreat, a Charge's planner) such a leg is
// refused with its own reason.
public static class Movement
{
    public static MoveResult CheckPath(
        Battlefield battlefield,
        ModelBody mover,
        IReadOnlyList<Point2> waypoints,
        Length allowance,
        IEnumerable<Obstacle> others,
        string? chargeTargetId = null,
        bool retreat = false,
        bool sideClimb = false)
    {
        ArgumentNullException.ThrowIfNull(battlefield);
        ArgumentNullException.ThrowIfNull(mover);
        ArgumentNullException.ThrowIfNull(waypoints);
        ArgumentNullException.ThrowIfNull(others);
        if (allowance < Length.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(allowance));
        }

        if (waypoints.Count == 0)
        {
            return Refuse(MoveRefusal.EmptyPath, "A move needs at least one point to move to.", "1.0.2 p. 35", Length.Zero);
        }

        var path = new List<Point2>(waypoints.Count + 1) { mover.Centre };
        path.AddRange(waypoints);

        if (battlefield.Airborne)
        {
            return Flight.Check(battlefield, mover, path, allowance, others, chargeTargetId, retreat);
        }

        if (Bridges.Any(battlefield))
        {
            var under = Bridges.PassesUnder(battlefield, mover.Under, path);
            if (!under && Bridges.LeavesDeckBySide(battlefield, path))
            {
                return Refuse(MoveRefusal.OffPlatformEdge, Bridges.SideText, Bridges.Ref, PathCost(battlefield, path, mover.Longest));
            }
            return CheckAtLevel(battlefield, under, mover, waypoints, path, allowance, [.. others], chargeTargetId, retreat, sideClimb);
        }

        // Cost of the whole path, so a refusal can report it.
        var micro = PathMicro(battlefield, path, mover.Longest);
        var cost = ToLength(micro);

        // Oval bases (U235): the way the base points along each leg, and where and how it comes to rest.
        var sorted = others.Where(o => o.Body.Id != mover.Id).OrderBy(o => o.Body.Id, StringComparer.Ordinal).ToList();
        var enemies = sorted.Where(o => o.Relation == Relation.Enemy).Select(o => o.Body).ToList();
        var ways = Headings.ForLegs(battlefield, mover, path, enemies);
        ModelBody Turned(int leg) => mover.IsOval ? mover with { Spine = ways[leg - 1] } : mover;
        ModelBody On(int leg, Point2 at) => mover.IsOval ? mover.At(at) with { Spine = ways[leg - 1] } : mover.At(at);
        ModelBody RestAt(int point) => !mover.IsOval ? mover.At(path[point])
            : Resting(battlefield, mover, path.GetRange(0, point + 1), ways, sorted.Select(o => o.Body).ToList());
        var rest = RestAt(path.Count - 1);

        for (var i = 1; i < path.Count; i++)
        {
            if (battlefield.Area.MoreThanHalfInside(i == path.Count - 1 ? rest : On(i, path[i])) != AreaDecision.MoreThanHalf)
            {
                return Refuse(MoveRefusal.OffBattlefield, "A model cannot move off the battlefield; more than half its base must stay on it.", "1.0.2 pp. 31, 35", cost);
            }
        }

        if (micro > (Int128)allowance.Thousandths * MicroPerThousandth)
        {
            return Refuse(MoveRefusal.PathTooLong, $"The path costs {cost} but the model can move {allowance}.", "1.0.2 p. 35", cost);
        }

        // Rules 1.1 (U136): an opening at least half the base wide can be passed through, so along the legs only a
        // disc of half the base's radius has to keep clear (its strip is half the base wide); where the move ends the
        // whole base must be clear: the opening is cleared in the same move.
        var pass = mover.PassRadius;
        foreach (var terrain in battlefield.Terrain.Where(t => !t.IsWalkable))
        {
            for (var i = 1; i < path.Count; i++)
            {
                if (terrain.Footprint.SweptCircleOverlaps(path[i - 1], path[i], pass))
                {
                    return Refuse(MoveRefusal.CrossesBlockingTerrain, "The base would pass through terrain that cannot be crossed (an opening must be at least half the base wide).", "1.0.2 pp. 31, 38, 39; 1.1", cost, terrain.Id);
                }
            }
        }
        if (battlefield.Terrain.FirstOrDefault(t => !t.IsWalkable && t.Footprint.Overlaps(rest)) is { } stuck)
        {
            return Refuse(MoveRefusal.CrossesBlockingTerrain, OpeningNotClearedText, "1.1", cost, stuck.Id) with { OnlyTheEnd = true };
        }

        if (TowerRefusal(battlefield, mover.Longest, On, pass, path, sideClimb, out var climbLeg) is { } tower)
        {
            return tower with { Cost = cost };
        }
        if (PitRefusal(battlefield, path, sideClimb, ref climbLeg) is { } pit)
        {
            return pit with { Cost = cost };
        }
        if (Towers.TowerAt(battlefield, path[^1]) is null
            && battlefield.Terrain.FirstOrDefault(t => t.IsTower && t.Footprint.Overlaps(rest)) is { } leaning)
        {
            return Refuse(MoveRefusal.CrossesBlockingTerrain, OpeningNotClearedText, "1.1", cost, leaning.Id) with { OnlyTheEnd = true };
        }
        if (Mounts.Straddled(battlefield, rest) is { } half)
        {
            return Refuse(MoveRefusal.OffPlatformEdge, MountEdgeText, "1.1", cost, half.Id) with { OnlyTheEnd = true };
        }
        JumpFall? jumpFall = null;
        if (climbLeg is { } jumped && Jumps.Is(battlefield, path[jumped - 1], path[jumped]))
        {
            var jump = Jumps.Across(battlefield, mover.Longest, path[jumped - 1], path[jumped]);
            if (jump is not null && 2 * (jump.Width + jump.Rise).Thousandths > allowance.Thousandths)
            {
                return Refuse(MoveRefusal.SideClimbNotAllowed, Jumps.TooFarText, Jumps.Ref, cost);
            }
            var around = others.Where(o => o.Body.Id != mover.Id).Select(o => o.Body).ToList();
            jumpFall = jump?.Falls.FirstOrDefault(f => Placement.Check(battlefield, Headings.Settle(battlefield, new ModelBody(mover.Id, f.At, mover.Radius) { Narrow = mover.Narrow, HalfSpine = mover.HalfSpine, Spine = mover.Spine }, null, around), around).IsLegal);
            if (jumpFall is null)
            {
                return Refuse(MoveRefusal.SideClimbNotAllowed, Jumps.BlockedText, Jumps.Ref, cost);
            }
        }
        if (climbLeg is { } climbFrom && path[climbFrom - 1] is var climbStart
            && battlefield.Terrain.FirstOrDefault(t => (!t.IsWalkable || t.IsTower && Towers.TowerAt(battlefield, climbStart) is null) && t.Footprint.Overlaps(RestAt(climbFrom - 1))) is { } inGap)
        {
            // A failed climb stops the model where the climb starts, so its whole base must fit there.
            return Refuse(MoveRefusal.SideClimbNotAllowed, SideClimbStopText, RefSideClimb, cost, inGap.Id);
        }

        // What the base travels along, each at one elevation; on a flat battlefield, the legs themselves at the ground.
        var segments = Segments(battlefield, path);
        Length ElevationOf(Point2 p) => Towers.ElevationAt(battlefield, p);

        // 1" is measured between bases and "within" includes exactly 1" (pp. 30, 36).
        bool StartedWithin(ModelBody enemy) => Measure.IsWithin(mover, enemy, Length.Inch);

        foreach (var enemy in enemies)
        {
            foreach (var segment in segments.Where(g => g.Meets(enemy)))
            {
                if (Measure.Sweeps(Turned(segment.Leg), segment.A, segment.B, enemy, Length.Zero, strict: true))
                {
                    return Refuse(MoveRefusal.CrossesEnemyBase, "A model cannot move through an enemy model's base.", "1.0.2 pp. 31, 35", cost, enemy.Id);
                }
            }
        }

        foreach (var enemy in enemies)
        {
            if (StartedWithin(enemy))
            {
                if (retreat)
                {
                    // A retreat is the one move that may leave the enemies a model starts next to (p. 35, 37).
                    continue;
                }
                // The zone is a disc, which is convex, so staying within at every waypoint keeps the whole path within.
                // A waypoint at another elevation is out of it (U70).
                // An oval base may turn at a waypoint, so both ends of each leg count, and how it rests.
                bool Leaves(int i) => ElevationOf(path[i]) != enemy.Elevation || !Measure.PlanNear(On(i, path[i]), enemy, Length.Inch, strict: false)
                    || mover.IsOval && !Measure.PlanNear(On(i, path[i - 1]), enemy, Length.Inch, strict: false);
                if (Enumerable.Range(1, path.Count - 1).Any(Leaves) || mover.IsOval && !Measure.PlanNear(rest, enemy, Length.Inch, strict: false))
                {
                    return Refuse(MoveRefusal.LeavesEnemyZone, "A model that starts within 1\" of an enemy must stay within 1\" of it throughout (or retreat).", "1.0.2 p. 35", cost, enemy.Id);
                }
            }
            else
            {
                if (enemy.Id == chargeTargetId)
                {
                    // A charge is the one move that may enter its target's 1" (p. 36).
                    continue;
                }
                var target = chargeTargetId is null ? null : enemies.FirstOrDefault(e => e.Id == chargeTargetId);
                foreach (var segment in segments.Where(g => g.Meets(enemy)))
                {
                    // Once a charging model is within 1" of its target, other enemy models no longer interpose (p. 36);
                    // a leg that starts there is the tail of the charge. Their bases still cannot be crossed.
                    if (target is not null && Measure.PlanNear(On(segment.Leg, segment.A), target, Length.Inch, strict: false))
                    {
                        continue;
                    }
                    if (Measure.Sweeps(Turned(segment.Leg), segment.A, segment.B, enemy, Length.Inch, strict: false))
                    {
                        return Refuse(MoveRefusal.EntersEnemyZone, "A model can only move within 1\" of an enemy by charging.", "1.0.2 pp. 35, 36", cost, enemy.Id);
                    }
                }
                if (mover.IsOval && target is null && enemy.Elevation == ElevationOf(path[^1]) && Measure.PlanNear(rest, enemy, Length.Inch, strict: false))
                {
                    return Refuse(MoveRefusal.EntersEnemyZone, "A model can only move within 1\" of an enemy by charging.", "1.0.2 pp. 35, 36", cost, enemy.Id);
                }
            }
        }

        // Friendly models may be passed over but the base may not finish on one (p. 35, provisional U10).
        var end = path[^1];
        var friends = sorted.Where(o => o.Relation == Relation.Friendly).Select(o => o.Body).ToList();
        foreach (var friend in friends)
        {
            if (friend.Elevation == ElevationOf(end) && Measure.PlanOverlap(rest, friend))
            {
                return Refuse(MoveRefusal.EndsOnBase, "A model cannot finish its move overlapping another model's base.", "1.0.2 pp. 31, 35", cost, friend.Id) with { OnlyTheEnd = true };
            }
        }

        if (climbLeg is { } leg)
        {
            // A failed climb stops the model where the climb starts (p. 39), so it must be a place it could stop at (U76).
            var stop = path[leg - 1];
            var stopped = RestAt(leg - 1);
            foreach (var friend in friends)
            {
                if (friend.Elevation == ElevationOf(stop) && Measure.PlanOverlap(stopped, friend))
                {
                    return Refuse(MoveRefusal.SideClimbNotAllowed, SideClimbStopText, RefSideClimb, cost, friend.Id);
                }
            }
            return new MoveResult(true, null, "The move is legal.", "1.0.2 p. 35", cost, null) { SideClimb = leg - 1, Jump = jumpFall, Facing = rest.Spine };
        }

        return new MoveResult(true, null, "The move is legal.", "1.0.2 p. 35", cost, null) { Facing = rest.Spine };
    }

    // The way an oval base points once it has walked this path (path[0] is where it started), for the server's record of the
    // move: the same answer CheckPath gives (U235). Null for a round base.
    internal static Point2? FacingAfter(Battlefield battlefield, ModelBody mover, IReadOnlyList<Point2> path, IReadOnlyList<Obstacle> others)
    {
        if (!mover.IsOval || path.Count < 2)
        {
            return mover.Spine;
        }
        if (battlefield.Airborne)
        {
            return Flight.Facing(battlefield, mover, path, [.. others.Select(o => o.Body)]);
        }
        if (Bridges.Any(battlefield))
        {
            var under = Bridges.PassesUnder(battlefield, mover.Under, path);
            others = Met(battlefield, under, mover, path, others);
            battlefield = Level(battlefield, under);
            mover = mover with { Under = false, Rise = Length.Zero };
        }
        return Resting(battlefield, mover, path, Headings.ForLegs(battlefield, mover, path, [.. others.Where(o => o.Relation == Relation.Enemy).Select(o => o.Body)]), [.. others.Select(o => o.Body)]).Spine;
    }

    // The table a move over a bridge, or under it, sees.
    private static Battlefield Level(Battlefield field, bool under) => under ? Bridges.Below(field)
        : new Battlefield(field.Width, field.Height, field.Terrain, field.Zones) { SureFooted = field.SureFooted, SlowGround = field.SlowGround, Pits = field.Pits, Mounts = field.Mounts };

    // Bodies on the deck are out of the way of a model that passes below, and the other way round.
    private static List<Obstacle> Met(Battlefield field, bool under, ModelBody mover, IReadOnlyList<Point2> path, IReadOnlyList<Obstacle> others)
    {
        var rise = Bridges.EndsUnder(field, mover.Under, path, path[^1]) ? Length.Zero : RaisedGrounds.HeightAt(field, path[^1]);
        return others.Where(o => under ? o.Body.Rise == Length.Zero || !mover.Under && !field.Raised.Any(r => r.Bridge && r.Holds(o.Body.Centre)) : !o.Body.Under || mover.Rise == Length.Zero && rise == Length.Zero)
            .Select(o => o with { Body = o.Body with { Under = false, Rise = Length.Zero } }).ToList();
    }

    // How it comes to rest: an oval base along the last leg if it can lie so, else as it lay before that leg, else the
    // nearest way it fits. Others are every other base on the table.
    private static ModelBody Resting(Battlefield battlefield, ModelBody mover, IReadOnlyList<Point2> path, IReadOnlyList<Point2> ways, IReadOnlyCollection<ModelBody> others)
    {
        var at = path[^1];
        var before = path.Count > 2 ? ways[path.Count - 3] : mover.Spine!.Value;
        var there = mover.At(at).AtElevation(Towers.ElevationAt(battlefield, at)) with { Spine = before };
        var from = path.Count > 1 ? path[^2] : at;
        return Headings.Settle(battlefield, there, Headings.Along(from, at, mover.HalfSpine, before), others);
    }

    // A move on a battlefield with a bridge (U197): over it with the models on the raised ground, or under it with those on
    // the ground, on the table that level sees; then where it ends is judged against everyone.
    private static MoveResult CheckAtLevel(Battlefield field, bool under, ModelBody mover, IReadOnlyList<Point2> waypoints, List<Point2> path, Length allowance,
        IReadOnlyList<Obstacle> others, string? chargeTargetId, bool retreat, bool sideClimb)
    {
        var end = path[^1];
        var endsUnder = Bridges.EndsUnder(field, mover.Under, path, end);
        var landed = mover.At(end) with { Under = endsUnder, Rise = endsUnder ? Length.Zero : RaisedGrounds.HeightAt(field, end) };
        var met = Met(field, under, mover, path, others);
        var level = Level(field, under);
        var result = CheckPath(level, mover with { Under = false, Rise = Length.Zero }, waypoints, allowance, met, chargeTargetId, retreat, sideClimb);
        if (!result.IsLegal)
        {
            return result;
        }
        landed = landed with { Spine = result.Facing };
        foreach (var other in others.Where(o => o.Body.Id != mover.Id).OrderBy(o => o.Body.Id, StringComparer.Ordinal))
        {
            var target = other.Body.Id == chargeTargetId;
            if (Measure.Overlap(landed, other.Body) || target && !Measure.IsWithin(landed, other.Body, Length.Inch))
            {
                return Refuse(target ? MoveRefusal.NoRoute : MoveRefusal.EndsOnBase, target ? Bridges.SideText : "A model cannot finish its move overlapping another model's base.", "1.0.2 pp. 31, 35", result.Cost, other.Body.Id) with { OnlyTheEnd = !target };
            }
            if (chargeTargetId is null && !retreat && other.Relation == Relation.Enemy && !Measure.IsWithin(mover, other.Body, Length.Inch) && Measure.IsWithin(landed, other.Body, Length.Inch))
            {
                return Refuse(MoveRefusal.EntersEnemyZone, "A model can only move within 1\" of an enemy by charging.", "1.0.2 pp. 35, 36", result.Cost, other.Body.Id);
            }
        }
        return result;
    }

    public const string OpeningNotClearedText = "A model can pass through an opening at least half its base wide, but it must clear the opening in the same move: its base cannot end over terrain that cannot be crossed.";

    // Rules 1.1 (U136): the disc a base keeps clear of terrain while it moves, half its radius (rounded down to the
    // thousandth), so a strip half the base wide.
    public static Length PassRadius(Length radius) => Length.FromThousandths(radius.Thousandths / 2);

    public const string MountEdgeText = "A move ends with the whole base on the Dragon, or wholly off it.";
    public const string TowerNotByLadderText = "A tower can be climbed only by its ladders: from a ladder's foot straight to its top, or back.";
    public const string SideClimbText = "A tower is reached or left by its ladders, or by climbing straight up or down one of its sides with a Risky Success Roll: from the ground touching the side to the platform touching it from inside, or back.";
    public const string SideClimbOnlyMoveText = "Climbing a tower's side takes a Risky Success Roll and is part of a Move or a Dash only, not a Retreat or a Charge.";
    public const string SideClimbOnceText = "A move can climb a tower's side only once in this version.";
    public const string SideClimbStopText = "A failed climb stops the model where the climb starts, and it cannot stop on another model's base.";
    private const string RefSideClimb = "1.0.2 p. 39";
    public const string OffPlatformEdgeText = "A model on a tower must stay wholly on its platform.";
    private const string RefTowers = "1.0.2 pp. 39-40";

    // The first leg that enters, leaves or crosses a tower other than by a ladder, or puts part of the base off a
    // platform; null when there is none (always null on a battlefield without towers).
    // With sideClimb, one leg straight up or down a side away from a ladder is allowed and its index in the path is given
    // back (U75, U76); without, such a leg is refused with its own reason.
    // Hunt for Heroes Deep Craters (U191): a leg may go into a pit (a Jump Down: Mines.Stops halts it for the Fall) or out
    // of one (a Climb up its sheer side, a Move or Dash only, one climb a move; its Risky Success Roll as for a tower's
    // side), not across one, and a move that goes into a pit climbs out with a later move.
    private static MoveResult? PitRefusal(Battlefield battlefield, IReadOnlyList<Point2> path, bool sideClimb, ref int? climbLeg)
    {
        if (battlefield.Pits.IsDefaultOrEmpty)
        {
            return null;
        }
        Pit? entered = null;
        for (var i = 1; i < path.Count; i++)
        {
            var (a, b) = (path[i - 1], path[i]);
            var from = Pits.At(battlefield, a);
            var to = Pits.At(battlefield, b);
            if (from is null && to is null)
            {
                // Over the pit: a jump (U198). Between towers the pit below does not matter.
                if (Towers.TowerAt(battlefield, a) is null && Jumps.Is(battlefield, a, b))
                {
                    if (!sideClimb)
                    {
                        return Refuse(MoveRefusal.CrossesBlockingTerrain, PitCrossText, RefPits, Length.Zero);
                    }
                    if (climbLeg is not null)
                    {
                        return Refuse(MoveRefusal.SideClimbNotAllowed, SideClimbOnceText, RefSideClimb, Length.Zero);
                    }
                    climbLeg = i;
                }
            }
            else if (from is null)
            {
                entered = to;
            }
            else if (to != from)
            {
                if (to is not null || entered == from)
                {
                    return Refuse(MoveRefusal.SideClimbNotAllowed, entered == from ? PitSameMoveText : PitCrossText, RefPits, Length.Zero, from.Id);
                }
                if (!sideClimb)
                {
                    return Refuse(MoveRefusal.SideClimbNotAllowed, PitClimbText, RefPits, Length.Zero, from.Id);
                }
                if (climbLeg is not null)
                {
                    return Refuse(MoveRefusal.SideClimbNotAllowed, SideClimbOnceText, RefSideClimb, Length.Zero, from.Id);
                }
                climbLeg = i;
            }
        }
        return null;
    }

    public const string RefPits = "1.0.2 p. 155 (Deep Craters), p. 39";
    public const string PitCrossText = "Only a Move or Dash jumps across a pit.";
    public const string PitSameMoveText = "A model that jumps down into a pit climbs out with a later move.";
    public const string PitClimbText = "A model leaves a pit only by climbing out, with a Move or Dash.";

    private static MoveResult? TowerRefusal(Battlefield battlefield, Length radius, Func<int, Point2, ModelBody> on, Length pass, IReadOnlyList<Point2> path, bool sideClimb, out int? climbLeg)
    {
        climbLeg = null;
        var towers = battlefield.Terrain.Where(t => t.IsTower).ToList();
        if (towers.Count == 0)
        {
            return null;
        }
        for (var i = 1; i < path.Count; i++)
        {
            var (a, b) = (path[i - 1], path[i]);
            var from = Towers.TowerAt(battlefield, a);
            var to = Towers.TowerAt(battlefield, b);
            if (from is null && to is null)
            {
                // On the ground a tower is solid (its base cannot pass over the footprint's inside).
                if (towers.FirstOrDefault(t => t.Footprint.SweptCircleOverlaps(a, b, pass)) is { } solid)
                {
                    return Refuse(MoveRefusal.TowerNotByLadder, TowerNotByLadderText, RefTowers, Length.Zero, solid.Id);
                }
            }
            else if (from is not null && from == to)
            {
                // On the platform: the base wholly on it at both ends, so along the whole leg (the set of such centres is
                // a rectangle, which is convex).
                if (!from.Footprint.Inside(on(i, a)) || !from.Footprint.Inside(on(i, b)))
                {
                    return Refuse(MoveRefusal.OffPlatformEdge, OffPlatformEdgeText, RefTowers, Length.Zero, from.Id);
                }
            }
            else if (from is null || to is null)
            {
                var tower = (from ?? to)!;
                var (ground, top) = from is null ? (a, b) : (b, a);
                var rect = tower.Footprint.Bounds;
                if (!tower.Climb!.Ladders.Any(l => Climb.Foot(rect, l, radius) == ground && Climb.Top(rect, l, radius) == top))
                {
                    // Jumping down (rules p. 40, U167): a leg straight off a side, from the platform to the ground, needs
                    // no roll; from 3" it is a Fall (U172), made where the move lands.
                    if (from is not null && Towers.IsSideClimb(tower, radius, ground, top))
                    {
                        continue;
                    }
                    if (!Towers.IsSideClimb(tower, radius, ground, top))
                    {
                        return Refuse(MoveRefusal.TowerNotByLadder, sideClimb ? SideClimbText : TowerNotByLadderText, RefTowers, Length.Zero, tower.Id);
                    }
                    if (!sideClimb)
                    {
                        return Refuse(MoveRefusal.SideClimbNotAllowed, SideClimbOnlyMoveText, RefSideClimb, Length.Zero, tower.Id);
                    }
                    if (climbLeg is not null)
                    {
                        return Refuse(MoveRefusal.SideClimbNotAllowed, SideClimbOnceText, RefSideClimb, Length.Zero, tower.Id);
                    }
                    climbLeg = i;
                }
            }
            else
            {
                // From one tower straight to another: a jump across the gap (U198), in a Move or Dash.
                if (!sideClimb)
                {
                    return Refuse(MoveRefusal.TowerNotByLadder, TowerNotByLadderText, RefTowers, Length.Zero, to!.Id);
                }
                if (climbLeg is not null)
                {
                    return Refuse(MoveRefusal.SideClimbNotAllowed, SideClimbOnceText, RefSideClimb, Length.Zero, to!.Id);
                }
                if ((from!.Footprint.Inside(on(i, a)) ? to!.Footprint.Inside(on(i, b)) ? null : to : from) is { } edge)
                {
                    return Refuse(MoveRefusal.OffPlatformEdge, OffPlatformEdgeText, RefTowers, Length.Zero, edge.Id);
                }
                climbLeg = i;
            }
        }
        return null;
    }

    // A stretch of the move at one elevation (Low == High), or the climb at a ladder's foot (A == B, Low below High).
    private readonly record struct Segment(int Leg, Point2 A, Point2 B, Length Low, Length High)
    {
        // Does a base at this elevation share a height with this stretch?
        public bool Meets(ModelBody other) => other.Elevation >= Low && other.Elevation <= High;
    }

    private static List<Segment> Segments(Battlefield battlefield, IReadOnlyList<Point2> path)
    {
        var segments = new List<Segment>(path.Count);
        for (var i = 1; i < path.Count; i++)
        {
            var (a, b) = (path[i - 1], path[i]);
            var za = Towers.ElevationAt(battlefield, a);
            var zb = Towers.ElevationAt(battlefield, b);
            if (za == zb)
            {
                segments.Add(new Segment(i, a, b, za, za));
            }
            else if (za < zb)
            {
                // Up a ladder: climb at the foot, then step over the edge at the top's height.
                segments.Add(new Segment(i, a, a, za, zb));
                segments.Add(new Segment(i, a, b, zb, zb));
            }
            else
            {
                // Down: step back over the edge at the top's height, then climb down at the foot.
                segments.Add(new Segment(i, a, b, za, za));
                segments.Add(new Segment(i, b, b, zb, za));
            }
        }
        return segments;
    }

    private static MoveResult Refuse(MoveRefusal reason, string text, string rule, Length cost, string? subject = null) =>
        new(false, reason, text, rule, cost, subject);

    // Cost of a whole path (starting at the model's centre), rounded up once to the next thousandth.
    public static Length Cost(Battlefield battlefield, ModelBody mover, IReadOnlyList<Point2> waypoints)
    {
        var path = new List<Point2>(waypoints.Count + 1) { mover.Centre };
        path.AddRange(waypoints);
        return PathCost(battlefield, path, mover.Longest);
    }

    private static Length PathCost(Battlefield battlefield, IReadOnlyList<Point2> path, Length radius) => ToLength(PathMicro(battlefield, path, radius));

    private static Int128 PathMicro(Battlefield battlefield, IReadOnlyList<Point2> path, Length radius)
    {
        var difficult = battlefield.Terrain.Where(t => t.IsDifficult && !battlefield.SureFooted).Select(t => t.Footprint).Concat(battlefield.SlowGround).ToList();
        var towers = battlefield.Terrain.Any(t => t.IsTower);
        Int128 micro = 0;
        for (var i = 1; i < path.Count; i++)
        {
            // U191: climbing out of a pit costs its depth (only the vertical part of a climb counts).
            if (!battlefield.Pits.IsDefaultOrEmpty && Pits.At(battlefield, path[i - 1]) is { } pit && !pit.Holds(path[i]))
            {
                micro += (Int128)pit.Depth.Thousandths * MicroPerThousandth;
            }
            // Climbing a ladder or a side costs its height only (rules 1.1: only the vertical part of a climb counts; the
            // step onto the surface reached is free; U66 changed). Only ladder and side-climb legs change level.
            // A jump from tower to tower (U198): the gap, and the height gained.
            if (towers && Towers.TowerAt(battlefield, path[i - 1]) is { Climb: { } off } leaving && Towers.TowerAt(battlefield, path[i]) is { Climb: { } onto } reaching && leaving.Id != reaching.Id)
            {
                // The base is put down beyond the edge for nothing: only the way up to the gap and the gap itself count.
                var leg = LegCostMicro(path[i - 1], path[i], []) - 2 * (Int128)radius.Thousandths * MicroPerThousandth;
                var gap = (Int128)(Jumps.Across(battlefield, radius, path[i - 1], path[i])?.Width.Thousandths ?? 0) * MicroPerThousandth;
                micro += Int128.Max(leg, gap) + Int128.Max(0, onto.Height.Thousandths - off.Height.Thousandths) * MicroPerThousandth;
                continue;
            }
            var climb = towers ? Towers.ElevationAt(battlefield, path[i]).Thousandths - Towers.ElevationAt(battlefield, path[i - 1]).Thousandths : 0;
            // Going down (U167): the model may jump down instead of climbing, and a jump down does not count the drop,
            // only the step off the edge; it pays the cheaper of the two.
            // U172: from 3" the two differ: a ladder leg is a climb down and costs the height; any other leg off the
            // tower is a jump down (a Fall) and costs the step.
            micro += climb > 0 ? (Int128)climb * MicroPerThousandth
                : climb < 0 && -climb >= Towers.FallHeight.Thousandths
                    ? (Towers.JumpDrop(battlefield, radius, path[i - 1], path[i]) > Length.Zero ? LegCostMicro(path[i - 1], path[i], difficult) : (Int128)(-climb) * MicroPerThousandth)
                : climb < 0 ? Int128.Min((Int128)(-climb) * MicroPerThousandth, LegCostMicro(path[i - 1], path[i], difficult))
                : LegCostMicro(path[i - 1], path[i], difficult);
        }
        return micro;
    }

    // Rounds up to a thousandth. A path longer than a Length can hold (1,000,000 inches) reports that largest
    // Length; it is far above any allowance, so such a path is refused as too long, not thrown at the caller.
    private static Length ToLength(Int128 micro) =>
        Length.FromThousandths((long)Int128.Min(ExactMath.CeilDiv(micro, MicroPerThousandth), Length.MaxThousandths));

    // Leg costs are carried in millionths of an inch (U12).
    internal const int MicroPerThousandth = 1000;

    // The cost of one straight leg in millionths of an inch, rounded up, with the part inside Difficult terrain
    // counting double. Every step rounds in the safe direction, so the cost is never below the true cost and is
    // above it by under three millionths of an inch per leg.
    internal static Int128 LegCostMicro(Point2 a, Point2 b, IReadOnlyList<Footprint> difficult)
    {
        Int128 dx = b.X.Thousandths - a.X.Thousandths;
        Int128 dy = b.Y.Thousandths - a.Y.Thousandths;
        var lengthSquared = dx * dx + dy * dy;
        if (lengthSquared == 0)
        {
            return 0;
        }

        // The part of the leg inside Difficult terrain, as inside / den of its length, on a common denominator.
        var den = dx == 0 ? Int128.Abs(dy) : dy == 0 ? Int128.Abs(dx) : Int128.Abs(dx) * Int128.Abs(dy);
        var spans = new List<(Int128 Start, Int128 End)>();
        foreach (var footprint in difficult)
        {
            foreach (var (lo, hi) in footprint.Crossings(a, b))
            {
                spans.Add((lo.Num * (den / lo.Den), hi.Num * (den / hi.Den)));
            }
        }
        spans.Sort((x, y) => x.Start.CompareTo(y.Start));
        Int128 inside = 0;
        Int128 coveredTo = 0;
        foreach (var (start, end) in spans)
        {
            var from = Int128.Max(start, coveredTo);
            if (end > from)
            {
                inside += end - from;
                coveredTo = end;
            }
        }

        // length in millionths, rounded up, times (den + inside) / den, rounded up.
        var length = ExactMath.CeilSqrt(lengthSquared * 1_000_000);
        return ExactMath.CeilDiv(length * (den + inside), den);
    }
}
