using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario X, "Don't Breathe" (Digital Rulebook 1.0.2, pp. 187-189; U179). It runs on Trench Warfare's machinery
// (TrenchWarfare.Rules): an attacker and a defender, the defender's zone is the one holding the trench sections, the
// attacker deploys first and the players alternate, the trench sections score at the end of every Turn exactly as in
// Trench Warfare, and at the end of Turn 5 the attacker rolls a D6 (1-2 ends the game, otherwise Turn 6 is the last).
//
// Built: the attacker is the warband with more models; equal warbands roll off and the winner chooses. A 48" x 48"
// table (content/maps/dont-breathe.json): the attacker's 10" zone along the west edge, the defender's 18" zone along
// the east edge holding six 8" trench sections and four Bunkers, the 20" Gas Mine Placement Area between them. The
// defender sets up 12 Gas Mine Markers (at least 8 wholly within the placement area, at most 4 wholly within its own
// zone) and secretly names 4 duds. A model halts as soon as it moves within 3" of a marker; a live one detonates as a
// MINED piece does (an Injury Roll with SHRAPNEL) and becomes a Gas Cloud Marker. When a cloud is set up, and whenever a
// model is Activated, each model within 6" of a cloud's centre takes 1 BLOOD MARKER (GasBreathed). The defender sets up
// at most 6 models and the attacker at most 6 + D3; the rest are reinforcements (Reinforcements). INFILTRATORS on the
// attacking side may not use their deployment rule within 8" of a Bunker. At the end of the game each player scores
// 4 VP per Bunker it controls (more friendly models within 1" than enemy models; BunkersScored) and 1 per Glorious Deed.
// Our readings (U179): the terrain is fixed (no terrain roll-off and no extra trench sections); a Bunker is its whole
// terrain piece and "within 1" of it" is measured from the base edge to the piece; a model takes a cloud's BLOOD MARKER
// at most once per cloud when it is set up and once per Activation however many clouds are near (one each).
// Stage B: a Gas Cloud within a BLAST attack's radius explodes once the attack's Injury Rolls are done (Explosion,
// GasExploded, ExplosionInjury: +2 INJURY DICE and FIRE within 3", survivors blown a D3" away); an attacking ELITE
// model places a Demo Charge on a Bunker it touches and detonates it in a later ACTION (DemoPlaced, DemoDetonated: the
// Bunker is destroyed, Injury Rolls with IGNORE ARMOUR within 3", 2 VP to the attacker at the Turn's end).
public static class DontBreathe
{
    public const string ScenarioId = CampaignTables.DontBreathe;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const string West = ClaimNoMansLand.West;
    public const string East = ClaimNoMansLand.East;
    public const int TrenchSections = 6;
    public const int Duds = 4;
    public const int MinesInArea = 8;
    public const int MinesInZone = 4;
    public const int DefenderCap = 6;
    public const int AttackerBaseCap = 6;
    public const int BunkerPoints = 4;
    public const string Ref = "1.0.2 pp. 187-189";
    public static readonly Length PlacementDepth = Length.FromInches(20);
    public static readonly Length GasReach = Length.FromInches(6);
    public static readonly Length BunkerReach = Length.Inch;
    public static readonly Length InfiltratorGap = Length.FromInches(8);

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TrenchWarfare.TurnLimit, [West, East],
            new MapNeeds([West, East], 0, Archetype.NoMansLand) { TrenchLines = TrenchSections });

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    // The attacker by warband size; null when the sizes are equal (a roll-off and a choice decide).
    public static Seat? AttackerBySize(MatchState state)
    {
        var one = TurnRules.WarbandSize(state, Seat.One);
        var two = TurnRules.WarbandSize(state, Seat.Two);
        return one == two ? null : one > two ? Seat.One : Seat.Two;
    }

    public static string GasId(string mine) => $"gas-{mine}";

    public const string BunkerPrefix = "bunker-";

    // The Bunkers still standing, in id order.
    public static ImmutableArray<TerrainBlock> Bunkers(MatchState state) =>
        Board.ScenarioOf(state) is not { } scenario ? []
        : [.. scenario.Battlefield.Terrain.Where(t => t.Id.StartsWith(BunkerPrefix, StringComparison.Ordinal) && !state.BunkersDown.Contains(t.Id))
            .OrderBy(t => t.Id, StringComparer.Ordinal)];

    // The model's base is within reach of the piece (from the base edge to the piece).
    public static bool Near(MatchState state, ModelState model, TerrainBlock piece, Length reach) =>
        Board.BodyOf(state, model) is { } body && piece.Footprint.CircleTouches(body.Centre, body.Radius + reach);

    // Who controls the Bunker: more friendly models within 1" of it than enemy models; null on a tie.
    public static Seat? Controller(MatchState state, TerrainBlock bunker)
    {
        var count = new int[2];
        foreach (var model in Board.OnTable(state))
        {
            if (Near(state, model, bunker, BunkerReach))
            {
                count[(int)model.Seat]++;
            }
        }
        return count[0] == count[1] ? null : count[0] > count[1] ? Seat.One : Seat.Two;
    }

    // The end-of-game points for the Bunkers each seat controls.
    public static (int One, int Two) BunkerPointsNow(MatchState state)
    {
        var bunkers = Bunkers(state);
        return (BunkerPoints * bunkers.Count(b => Controller(state, b) == Seat.One), BunkerPoints * bunkers.Count(b => Controller(state, b) == Seat.Two));
    }

    // The models on the table within 6" of the cloud's centre (from the base edge), in id order.
    public static ImmutableArray<ModelId> InGas(MatchState state, Point2 cloud) =>
        [.. Board.OnTable(state).Where(m => Board.BodyOf(state, m) is { } body && ExactMath.Near(body.Centre, cloud, body.Radius + GasReach, strict: false))
            .Select(m => m.Id).OrderBy(id => id.Value, StringComparer.Ordinal)];

    // The model's base is within 6" of some Gas Cloud's centre.
    public static bool Breathes(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { } body && state.GasClouds.Any(c => ExactMath.Near(body.Centre, c.At, body.Radius + GasReach, strict: false));

    // The Gas Mine Placement Area and the defender's zone, or null before the roles are set.
    public static (Rect Area, Rect Zone)? MineAreas(MatchState state)
    {
        if (Board.ScenarioOf(state) is not { } scenario || state.Attacker is not { } attacker
            || state.SeatFor(attacker.Opponent()).ZoneId is not { } defending || scenario.Battlefield.Zone(defending) is not { } zone
            || Board.MinePlacementArea(state) is not { } area)
        {
            return null;
        }
        return (area, zone.Area.Bounds);
    }

    // Why this set of Gas Mine Markers cannot be set up; null when it can: 12 markers, each wholly within the placement
    // area or the defender's zone, at least 8 in the area and at most 4 in the zone, as Mines.Problem otherwise allows.
    public static string? MineProblem(MatchState state, IReadOnlyList<Point2> markers)
    {
        ArgumentNullException.ThrowIfNull(markers);
        if (MineAreas(state) is not { } areas || Board.ScenarioOf(state) is not { } scenario)
        {
            return "The roles must be set before the Gas Mine Markers.";
        }
        if (markers.Count != Mines.Count)
        {
            return $"The defender sets up {Mines.Count} Gas Mine Markers.";
        }
        var inZone = 0;
        for (var i = 0; i < markers.Count; i++)
        {
            var area = Footprint.Of(areas.Area).CircleInside(markers[i], Mines.MarkerRadius) ? areas.Area : areas.Zone;
            if (area == areas.Zone)
            {
                inZone++;
            }
            if (Mines.Problem(scenario.Battlefield, area, markers[i], markers.Take(i)) is { } problem)
            {
                return problem.Replace("the Mine Placement Area", "the Gas Mine Placement Area or the defender's zone", StringComparison.Ordinal);
            }
        }
        return inZone > MinesInZone ? $"At most {MinesInZone} Gas Mine Markers go in the defender's zone; at least {MinesInArea} go in the placement area." : null;
    }

    // ---- stage B: Gas Cloud explosions and Demo Charges (U179) ----

    public static readonly Length ExplosionReach = Length.FromInches(3);
    public const int ExplosionDice = 2;
    public const int DemolitionPoints = 2;
    public static readonly Length BurningSightReach = Length.FromInches(14);
    private static readonly long Step = 50;

    // The models on the table within 3" of the point (from the base edge), in id order.
    public static ImmutableArray<ModelId> InBlast(MatchState state, Point2 at) =>
        [.. Board.OnTable(state).Where(m => Board.BodyOf(state, m) is { } body && ExactMath.Near(body.Centre, at, body.Radius + ExplosionReach, strict: false))
            .Select(m => m.Id).OrderBy(id => id.Value, StringComparer.Ordinal)];

    // The models on the table within 3" of the Bunker piece (from the base edge), in id order.
    public static ImmutableArray<ModelId> NearBunker(MatchState state, TerrainBlock bunker) =>
        [.. Board.OnTable(state).Where(m => Near(state, m, bunker, ExplosionReach)).Select(m => m.Id).OrderBy(id => id.Value, StringComparer.Ordinal)];

    // The Gas Clouds caught in a blast of that radius round the point (the cloud's centre within it), in id order, not
    // already waiting to explode.
    public static ImmutableArray<GasCloud> CloudsCaught(MatchState state, Point2 at, int radius) =>
        radius <= 0 ? []
        : [.. state.GasClouds.Where(c => ExactMath.Near(c.At, at, Length.FromInches(radius), strict: false) && !state.Explosions.Any(x => x.Source == c.Id))
            .OrderBy(c => c.Id, StringComparer.Ordinal)];

    // Where a model is blown, straight away from the explosion's centre, `inches` inches: it stops before it would overlap
    // another model's base, leave the table, or enter a piece it could not walk across without climbing (blocking
    // terrain, a tower, a platform or a trench) that it does not already stand on. A model on a tower or platform is not
    // moved (U179). Null when it does not move.
    public static Point2? BlownTo(MatchState state, ModelState model, Point2 from, int inches)
    {
        if (inches <= 0 || Board.BodyOf(state, model) is not { } body || Board.ScenarioOf(state) is not { } scenario || body.Elevation > Length.Zero)
        {
            return null;
        }
        var field = scenario.Battlefield;
        double dx = body.Centre.X.Thousandths - from.X.Thousandths, dy = body.Centre.Y.Thousandths - from.Y.Thousandths;
        var length = Math.Sqrt(dx * dx + dy * dy);
        (dx, dy) = length < 1 ? (1d, 0d) : (dx / length, dy / length);
        var r = body.Radius;
        // U197: a model under a bridge or beside one is pushed below it, one on the deck stops at its long sides.
        var below = Bridges.Any(field) && body.Rise == Length.Zero;
        var decked = Bridges.Any(field) && !below;
        var whole = field;
        field = below ? Bridges.Below(field) : field;
        var others = Board.AllBodies(state, model.Id).Where(o => Measure.SameLevel(o, body)).ToList();
        var start = field.Terrain.Where(t => t.Footprint.CircleOverlaps(body.Centre, r)).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        Point2? last = null;
        var total = (long)inches * Length.Inch.Thousandths;
        for (var d = Step; d <= total; d += Step)
        {
            var at = new Point2(Length.FromThousandths(body.Centre.X.Thousandths + (long)Math.Round(dx * d)), Length.FromThousandths(body.Centre.Y.Thousandths + (long)Math.Round(dy * d)));
            var onTable = at.X.Thousandths - r.Thousandths >= 0 && at.Y.Thousandths - r.Thousandths >= 0
                && at.X.Thousandths + r.Thousandths <= field.Width.Thousandths && at.Y.Thousandths + r.Thousandths <= field.Height.Thousandths;
            if (!onTable || decked && Bridges.LeavesDeckBySide(whole, [body.Centre, at]) || others.Any(o => ExactMath.Near(o.Centre, at, o.Radius + r, strict: true))
                || field.Terrain.Any(t => !start.Contains(t.Id) && (!t.IsWalkable || t.IsTower || t.IsPlatform || t.IsTrench) && t.Footprint.CircleOverlaps(at, r)))
            {
                break;
            }
            last = at;
            // Hunt for Heroes Deep Craters (U191): pushed over a pit's edge, it goes in (and Falls).
            if (field.Pits.Any(p => !p.Holds(body.Centre) && p.Holds(at)))
            {
                break;
            }
        }
        return last;
    }

    // The middle of a Bunker's footprint (where its explosion is drawn and blows from).
    public static Point2 CentreOf(TerrainBlock bunker) =>
        new(Length.FromThousandths((bunker.Footprint.Bounds.Min.X.Thousandths + bunker.Footprint.Bounds.Max.X.Thousandths) / 2),
            Length.FromThousandths((bunker.Footprint.Bounds.Min.Y.Thousandths + bunker.Footprint.Bounds.Max.Y.Thousandths) / 2));

    // An attacking ELITE model carries one Demo Charge until it places it.
    public static bool HasCharge(MatchState state, ModelState model) =>
        Is(state.Setup) && state.Attacker == model.Seat && state.Setup!.ProfileOf(model.Id)!.Traits.HasFlag(ModelTraits.Elite) && !state.DemosUsed.Contains(model.Id);

    // The Bunker the model is in contact with (its base touching the piece), first by id; null when none.
    public static TerrainBlock? BunkerTouched(MatchState state, ModelState model) =>
        Bunkers(state).FirstOrDefault(b => Near(state, model, b, Length.Zero));

    // A Gas Cloud chosen as the target of an attack with FIRE (1.0.2 p. 188): why the active model cannot shoot at it now,
    // or null. A Ranged Attack with a FIRE weapon of its own (not BLAST: a BLAST weapon is aimed at the cloud's point,
    // ShootPoint, and its blast catches the cloud), not a grenade or a spell; standing, not within 1" of an enemy, the
    // cloud's centre in its Line of Sight and in range.
    public static string? CloudShotRefusal(MatchState state, ModelState attacker, string cloudId, int weapon)
    {
        if (!Is(state.Setup))
        {
            return "Gas Clouds are only in the Don't Breathe scenario.";
        }
        if (state.GasClouds.FirstOrDefault(c => c.Id == cloudId) is not { } cloud)
        {
            return "There is no such Gas Cloud.";
        }
        if (Board.BodyOf(state, attacker) is not { } from || attacker.Status != ModelStatus.Standing)
        {
            return "Only a standing model on the battlefield can shoot at a Gas Cloud.";
        }
        var owned = state.Setup!.ProfileOf(attacker.Id)!;
        if (!owned.Has(AttackKind.Ranged, weapon) || weapon >= ModelProfile.GrenadeWeapon)
        {
            return Board.NoSuchGun(weapon);
        }
        var profile = Reducer.Elemental(state, attacker.Id, AttackKind.Ranged, weapon);
        if (profile.RangedWeaponBlast > 0 || owned.Flames(weapon))
        {
            return "A BLAST weapon is aimed at the Gas Cloud's point: its blast sets the cloud off.";
        }
        if (!profile.AttackKeywords(AttackKind.Ranged).HasFlag(WeaponKeywords.Fire))
        {
            return "Only an attack with the FIRE keyword can choose a Gas Cloud as its target.";
        }
        if (Board.IsEngaged(state, attacker))
        {
            return "A model within 1\" of an enemy cannot make a Ranged Attack.";
        }
        if (!HeightSight.SeesPoint(Board.ScenarioOf(state)!.Battlefield, from, cloud.At))
        {
            return "The Gas Cloud is not in the attacker's Line of Sight.";
        }
        return ExactMath.Near(from.Centre, cloud.At, from.Radius + Board.RangeOf(state, profile), strict: false) ? null : "The Gas Cloud is beyond the weapon's range.";
    }

    // The net DICE of a shot at a Gas Cloud: the model's and weapon's own DICE, -1 at Long Range (a marker has no cover).
    public static int CloudShotDice(MatchState state, ModelState attacker, string cloudId, int weapon)
    {
        var profile = Reducer.Elemental(state, attacker.Id, AttackKind.Ranged, weapon);
        var cloud = state.GasClouds.First(c => c.Id == cloudId);
        var from = Board.BodyOf(state, attacker)!;
        var longRange = !ExactMath.Near(from.Centre, cloud.At, from.Radius + Length.FromThousandths(Board.RangeOf(state, profile).Thousandths / 2), strict: false);
        return Dice.AttackDice.OwnDice(profile, AttackKind.Ranged) - (longRange ? 1 : 0);
    }

    public static string? PlaceRefusal(MatchState state, ModelState model) =>
        !Is(state.Setup) ? "Demo Charges are only in the Don't Breathe scenario."
        : !HasCharge(state, model) ? "Only an attacking ELITE model that still has its Demo Charge can place it."
        : BunkerTouched(state, model) is null ? "A Demo Charge is placed by a model in contact with a Bunker."
        : null;

    // The Demo Charge this model placed and can detonate, on a Bunker still standing; null when none.
    public static DemoCharge? ChargeOf(MatchState state, ModelId model) =>
        state.Demos.FirstOrDefault(c => c.Model == model && !state.BunkersDown.Contains(c.Bunker));

    public static string? DetonateRefusal(MatchState state, ModelState model) =>
        !Is(state.Setup) ? "Demo Charges are only in the Don't Breathe scenario."
        : ChargeOf(state, model.Id) is null ? "Only a model that has placed a Demo Charge on a Bunker still standing can detonate it."
        : null;

    // How many models the seat may set up during Deployment; null before the attacker's D3 is rolled.
    public static int? DeployCap(MatchState state, Seat seat) =>
        state.Attacker is not { } attacker ? null
        : seat != attacker ? DefenderCap
        : state.GasExtra is > 0 and var extra ? AttackerBaseCap + extra : null;
}

// A Gas Cloud Marker (Don't Breathe, U179): where a live Gas Mine went off.
public sealed record GasCloud(string Id, Point2 At);

// An explosion waiting to be resolved (U179): a Gas Cloud caught in a blast (Gas, not yet Started: its GasExploded
// names who it hits) or a detonated Demo Charge (Source is the Bunker). Left: the models still owed their Injury Roll, in
// order. Causer: the model whose attack or ACTION set it off. Killed: enemy models of the causer it has taken Out of
// Action so far; Far: the causer was more than 14" from the cloud (Burning Sight).
public sealed record Explosion(string Source, Point2 At, ModelId? Causer, bool Gas, bool Started, ImmutableArray<ModelId> Left, int Killed = 0, bool Far = false);

// A Demo Charge placed on a Bunker by an attacking ELITE model (U179).
public sealed record DemoCharge(ModelId Model, string Bunker);
