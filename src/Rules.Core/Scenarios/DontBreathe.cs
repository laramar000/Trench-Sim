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

    // How many models the seat may set up during Deployment; null before the attacker's D3 is rolled.
    public static int? DeployCap(MatchState state, Seat seat) =>
        state.Attacker is not { } attacker ? null
        : seat != attacker ? DefenderCap
        : state.GasExtra is > 0 and var extra ? AttackerBaseCap + extra : null;
}

// A Gas Cloud Marker (Don't Breathe, U179): where a live Gas Mine went off.
public sealed record GasCloud(string Id, Point2 At);
