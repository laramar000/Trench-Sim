using System.Collections.Immutable;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Rules.Core;

// Rules 1.1: battlekit that changes the table: a Winged Barricade (U216), a Golden Calf Altar (U217), Explosive Charges (U218)
// and the push of a Wall-Shard Kalkan (U219).
public static partial class GearRules
{
    // ---- Pieces set up on their own ----

    internal static string PieceId(Gear what, ModelId owner) => $"{(what == Gear.Barricade ? "barricade" : "altar")}-{owner.Value}";

    // Why the owner's piece cannot go there, or null: in its deployment zone while the players deploy, else within 1" of its
    // owner; clear of terrain and bases either way.
    private static string? PieceRefusal(MatchState state, Gear what, ModelState owner, Point2 at)
    {
        var radius = SetPiece.RadiusOf(what);
        var field = Board.ScenarioOf(state)!.Battlefield;
        if (Board.BodyOf(state, owner) is not { } body)
        {
            return "Its bearer must be on the battlefield.";
        }
        if (state.Phase == Phase.Deployment)
        {
            if (state.SeatFor(owner.Seat).ZoneId is not { } zoneId || field.Zone(zoneId) is not { } zone || !Board.Disc(at, radius).IsWithin(zone.Area))
            {
                return "It is set up wholly within its deployment zone.";
            }
        }
        else if (body.Elevation + body.Rise != Length.Zero || !ExactMath.Near(body.Centre, at, body.Radius + radius + Touch, strict: false))
        {
            return "It is set up within 1\" of its bearer.";
        }
        return at.X < radius || at.Y < radius || at.X + radius > field.Width || at.Y + radius > field.Height ? "Off the battlefield."
            : field.Terrain.Any(t => t.Footprint.CircleOverlaps(at, radius)) || field.Raised.Any(r => r.Footprint.CircleOverlaps(at, radius)) || field.Pits.Any(p => ExactMath.Near(p.Centre, at, Pit.Radius + radius, strict: true))
                ? "It is set up clear of terrain."
            : Board.AllBodies(state).Any(b => b.Elevation == Length.Zero && ExactMath.Near(b.Centre, at, b.Radius + radius, strict: true)) ? "It cannot be set up on a model's base." : null;
    }

    // Around its bearer, half an inch off.
    private static IEnumerable<GearAnswer> Beside(MatchState state, ModelId owner, Gear what) =>
        state.FindModel(owner) is { Position: { } centre }
            ? Ways.Select(d => new GearAnswer(Blast.RayPoint(centre, state.Setup!.ProfileOf(owner)!.BaseRadius + SetPiece.RadiusOf(what) + Length.FromThousandths(500), d))) : [];

    // Still with its bearer, not standing on the table.
    internal static bool Carried(MatchState state, ModelState bearer, Gear what) => Has(state, bearer.Id, what) && !bearer.GearOn.HasFlag(what);

    // Rules 1.1 (U217): the points (with their radius) the enemy altars slow the ground round.
    internal static IEnumerable<(Point2 At, Length Radius)> Altars(MatchState state, Seat mover) =>
        state.SetPieces.Where(p => p.What == Gear.Altar && p.Seat != mover).Select(p => (p.At, p.Radius));

    // ---- Explosive Charges ----

    private static readonly Length Mineable = Length.FromInches(8);

    // Whether charges can go in that piece: up to 8" by 8", and none a scenario is fought over or built round.
    private static bool CanBlow(MatchSetup setup, TerrainBlock t) =>
        !t.Smoke && !t.IsTrench && t.Footprint.Bounds.Width <= Mineable && t.Footprint.Bounds.Height <= Mineable && !setup.Scenario!.ObjectiveIds.Contains(t.Id)
        && !setup.Scenario.Battlefield.Raised.Any(r => r.Footprint.OverlapsInside(t.Footprint))
        && !new[] { ArmouredTrain.WagonPrefix, DontBreathe.BunkerPrefix, FromBelow.PitPrefix, "works-g", "works-m" }.Any(p => t.Id.StartsWith(p, StringComparison.Ordinal));

    private static IEnumerable<TerrainBlock> Blowable(MatchState state) => state.Setup!.Scenario!.Battlefield.Terrain.Where(t => CanBlow(state.Setup, t));

    // The pieces to choose from: the nearest to the middle of the table first.
    private static IEnumerable<GearAnswer> ToPlant(MatchState state)
    {
        var field = state.Setup!.Scenario!.Battlefield;
        double Off(TerrainBlock t) => Math.Pow(t.Footprint.Bounds.Min.X.Thousandths + t.Footprint.Bounds.Max.X.Thousandths - field.Width.Thousandths, 2)
            + Math.Pow(t.Footprint.Bounds.Min.Y.Thousandths + t.Footprint.Bounds.Max.Y.Thousandths - field.Height.Thousandths, 2);
        return Blowable(state).OrderBy(Off).ThenBy(t => t.Id, StringComparer.Ordinal).Take(8).Select(t => new GearAnswer(Terrain: t.Id));
    }

    // The model's charges, still to go off, or null.
    public static PlantedCharge? ChargesOf(MatchState state, ModelId owner) => state.Planted.FirstOrDefault(p => p.Owner == owner);

    // Every model on or touching the piece, the one that sets it off last.
    public static ImmutableArray<ModelId> BlownUp(MatchState state, string terrain, ModelId by) =>
        state.Setup!.Scenario!.Battlefield.Terrain.FirstOrDefault(t => t.Id == terrain) is not { } piece ? []
            : [.. state.Models.Where(m => m.Status != ModelStatus.OutOfAction && Board.BodyOf(state, m) is { } body && piece.Footprint.CircleWithin(body.Centre, body.Radius, Contact)).OrderBy(m => m.Id == by).Select(m => m.Id)];

    // As near as models get to a piece they stand against (Reducer.HideContact).
    private static readonly Length Contact = Length.Parse("0.1");

    // ---- Wall-Shard Kalkan ----

    // Where the push ends: the bearer's and the enemy's places, and whether terrain over 1/2" stopped it. Null: not possible now.
    // The bearer moves straight at the enemy until their bases touch, then drives it on for what is left of its Movement.
    internal static (Point2 Bearer, Point2 Enemy, bool Wall)? Shove(MatchState state, ModelState bearer, ModelState enemy)
    {
        if (Board.BodyOf(state, bearer) is not { } body || Board.BodyOf(state, enemy) is not { } to || !Measure.SameLevel(body, to) || body.Elevation != Length.Zero || body.Rise != Length.Zero || body.Under || to.Under)
        {
            return null;
        }
        double dx = to.Centre.X.Thousandths - body.Centre.X.Thousandths, dy = to.Centre.Y.Thousandths - body.Centre.Y.Thousandths;
        var apart = Math.Sqrt(dx * dx + dy * dy);
        (dx, dy) = (dx / apart, dy / apart);
        Point2 Along(Point2 start, double d) => new(Length.FromThousandths(start.X.Thousandths + (long)Math.Round(dx * d)), Length.FromThousandths(start.Y.Thousandths + (long)Math.Round(dy * d)));
        // A hair of room, so rounding never puts one base on the other.
        var gap = Math.Max(0, apart - (body.Radius + to.Radius).Thousandths - 2);
        var reach = Board.Allowance(state, bearer);
        var met = Along(body.Centre, gap);
        if (gap >= 1 && (Board.StraightRefusal(state, bearer, met, reach) is not null || Board.MineStops(state, bearer, [met]).Length > 0))
        {
            return null;
        }
        var left = reach.Thousandths - (gap >= 1 ? Movement.Cost(Board.MoveField(state, bearer), body, [met]).Thousandths : 0);
        var field = Board.ScenarioOf(state)!.Battlefield;
        var others = Board.AllBodies(state, enemy.Id).Where(b => b.Id != bearer.Id.Value && Measure.SameLevel(b, to)).ToList();
        var under = field.Terrain.Where(t => t.Footprint.CircleOverlaps(to.Centre, to.Radius)).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        var (end, wall) = (to.Centre, false);
        for (var d = PushStep; d <= left; d += PushStep)
        {
            var at = Along(to.Centre, d);
            if (at.X < to.Radius || at.Y < to.Radius || at.X + to.Radius > field.Width || at.Y + to.Radius > field.Height || others.Any(o => ExactMath.Near(o.Centre, at, o.Radius + to.Radius, strict: true))
                || field.Pits.Any(p => p.Holds(at)) || field.Raised.Any(r => r.Footprint.CircleOverlaps(at, to.Radius)))
            {
                break;
            }
            if (field.Terrain.FirstOrDefault(t => !under.Contains(t.Id) && !t.Smoke && (!t.IsWalkable || t.IsTower || t.IsPlatform || t.IsTrench) && t.Footprint.CircleOverlaps(at, to.Radius)) is { } hit)
            {
                wall = hit.Profile == TerrainProfile.Wall || hit.IsTower || hit.IsPlatform;
                break;
            }
            end = at;
        }
        if (end == to.Centre && !wall)
        {
            return null;
        }
        // The bearer comes after it, base to base, as far as it may stand.
        var pushed = Math.Sqrt(Math.Pow(end.X.Thousandths - to.Centre.X.Thousandths, 2) + Math.Pow(end.Y.Thousandths - to.Centre.Y.Thousandths, 2));
        for (var d = gap + Math.Max(0, pushed - 1); d >= gap; d -= PushStep)
        {
            var at = d < 1 ? body.Centre : Along(body.Centre, d);
            if (Placement.Check(field, BodyAt(state, bearer, at), others.Append(BodyAt(state, enemy, end))) is { IsLegal: true })
            {
                return (at, end, wall);
            }
        }
        return (gap >= 1 ? met : body.Centre, end, wall);
    }

    private const long PushStep = 50; // 0.05"

    // ---- What an Injury Roll with no weapon has (RollInProgress.Martyrdom with its Gear) ----

    internal static ModelProfile? Bare(MatchState state, RollInProgress progress) => progress.Gear is not (Gear.Charges or Gear.Kalkan) ? null
        : new ModelProfile(state.Setup!.ProfileOf(progress.Actor)!.Movement, state.Setup.ProfileOf(progress.Actor)!.BaseRadius, Length.FromInches(3))
        {
            RangedWeaponKeywords = progress.Gear == Gear.Charges ? WeaponKeywords.Shrapnel : WeaponKeywords.None,
        };

    // The use as the rules work it out: the event a UseRite makes.
    internal static RiteUsed UseOf(MatchState state, ModelId model, Rites rite, ModelId? target)
    {
        var used = new RiteUsed(model, rite) { Target = target };
        return rite switch
        {
            Rites.Detonate => used with { Terrain = ChargesOf(state, model)?.Terrain },
            Rites.Shove when target is { } enemy && Shove(state, state.FindModel(model)!, state.FindModel(enemy)!) is { } shove => used with { At = shove.Bearer, Pushed = shove.Enemy, Slammed = shove.Wall },
            _ => used,
        };
    }

    // Whether the event is what the state makes of it (Explosive Charges the other player planted are only known from it).
    internal static bool Fits(MatchState state, RiteUsed e) =>
        UseOf(state, e.Model, e.Rite, e.Target) is var worked && (worked == e || e.Rite == Rites.Detonate && worked.Terrain is null && worked with { Terrain = e.Terrain } == e && e.Terrain is not null);

    internal static string? UseRefusal(MatchState state, ModelState model, Rites rite, ModelState? target) => rite switch
    {
        Rites.PlaceAltar => state.Actions.HasFlag(ActionsTaken.PlaceAltar) ? "A Place Altar ACTION can be taken only once per activation."
            : !Carried(state, model, Gear.Altar) ? "The altar is set down already."
            : Answers(state, new(model.Id, Gear.Altar)).Any() ? null : "There is no room for the altar within 1\".",
        Rites.Detonate => ChargesOf(state, model.Id)?.Terrain is null ? "This model has no charges to set off." : null,
        Rites.Together => TogetherRefusal(state, model, target),
        Rites.Drag => state.Dragging is not null ? "It drags a friend already." : state.Actions.HasFlag(ActionsTaken.Move) ? "The model has Moved already."
            : target is null || target.Seat != model.Seat || target.Id == model.Id || target.Status != ModelStatus.Down ? "The target must be a Down friendly model."
            : !RiteRules.Within(state, model, target, 1) ? "The target must be within 1\"." : ActionLimits.MoveExcluded(state, model.Id),
        _ => target is null || target.Seat == model.Seat || target.Status == ModelStatus.OutOfAction || target.Position is null ? "The target must be an enemy model on the battlefield."
            : state.Actions.HasFlag(ActionsTaken.Move) ? "The model has Moved already."
            : state.Setup!.ProfileOf(target.Id)!.BaseRadius > SmallRadius ? "Only a model on a base of 40 mm or less can be pushed."
            : state.MustCharge is not null ? "This model must charge."
            : ActionLimits.MoveExcluded(state, model.Id) ?? (EngagedElsewhere(state, model, target) ? "It is within 1\" of another enemy."
            : Shove(state, model, target) is null ? "It cannot be pushed from here." : null),
    };

    private static bool EngagedElsewhere(MatchState state, ModelState model, ModelState target) =>
        Board.BodyOf(state, model) is { } body && state.Models.Any(m => m.Seat != model.Seat && m.Id != target.Id && m.Status == ModelStatus.Standing && Board.BodyOf(state, m) is { } other && Measure.IsWithin(body, other, Touch));

    internal static MatchState Use(MatchState state, RiteUsed e)
    {
        var model = state.FindModel(e.Model)!;
        switch (e.Rite)
        {
            case Rites.PlaceAltar:
                return state with { Actions = state.Actions | ActionsTaken.PlaceAltar, GearChoices = state.GearChoices.Add(new(e.Model, Gear.Altar)) };
            case Rites.Detonate:
                var hit = BlownUp(state, e.Terrain!, e.Model);
                state = state with { Actions = state.Actions | ActionsTaken.SetOff, Planted = state.Planted.RemoveAll(p => p.Owner == e.Model), Razed = state.Razed.Add(e.Terrain!), Mined = state.Mined.RemoveAll(id => id == e.Terrain) };
                return hit.IsEmpty ? state : state with { InProgress = Reducer.NextBlastRoll(state, new RollInProgress(RollStage.InjuryRoll, e.Model, Martyrdom: true, MartyrClose: [], Gear: Gear.Charges), hit) };
            case Rites.Drag:
                return state with { Dragging = e.Target, MovementHalved = true };
            case Rites.Together:
                return state with { Together = e.Target };
            default:
                state = TurnRules.WithModel(state, model with { Position = e.At });
                state = TurnRules.WithModel(state, state.FindModel(e.Target!.Value)! with { Position = e.Pushed }) with { Actions = state.Actions | ActionsTaken.Move };
                return !e.Slammed ? state : state with { InProgress = Reducer.NextBlastRoll(state, new RollInProgress(RollStage.InjuryRoll, e.Model, Martyrdom: true, MartyrClose: [], Gear: Gear.Kalkan), [e.Target.Value]) };
        }
    }
}
