using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario III, "Relic Hunt" (Digital Rulebook 1.0.2, pp. 158-159; U177).
//
// Built: six Reliquary Markers at the map's points (the No Man's Land archetype, zones 24" apart): 1 and 2 are removed
// at the end of Turn 1, 3 and 4 at the end of Turn 2. Claim Reliquary ACTION: a model within 1" of a Reliquary makes a
// plain Success Roll; a Success or Critical Success claims it for its side for the rest of the Turn (no one else may
// claim it that Turn, even if the model goes Down or Out of Action); it may be claimed again in later Turns. Deployment
// as usual (zones by roll-off, more models first), but each player sets up at most 6 models, a model on a base of
// 40 mm or larger counting as 2; the rest are reinforcements (Reinforcements). INFILTRATORS deploy normally. No Morale
// Checks and no fleeing. Four Turns. Victory Points: Turns 1-3, 1 per Reliquary claimed, at most 4 a Turn; Turn 4, 2 per
// Reliquary claimed (scored at the end of each Turn, RelicsScored); 1 per Glorious Deed. A warband with no model on
// the table after the reinforcements (and none left to come) loses at once.
// Our readings (U177): the Reliquary is a point, "within 1"" measured from the base edge; the map's terrain is fixed
// (no terrain roll-off), the walls of the Claim No Man's Land map moved clear of Reliquaries 5 and 6.
public static class RelicHunt
{
    public const string ScenarioId = CampaignTables.RelicHunt;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const int TurnLimit = 4;
    public const int DeployCap = 6;
    public const int MaxEarlyPoints = 4;
    public const int LatePoints = 2;
    public const int BloodSacrificeAt = 3;
    public const string Ref = "1.0.2 pp. 158-159";
    public static readonly Length Reach = Length.Inch;

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 0, Archetype.NoMansLand));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    // The six Reliquaries as the map places them (36" table, zones along the west and east edges).
    public static readonly ImmutableArray<(string Id, Point2 At)> Relics =
    [
        ("relic-1", At(12, 6)), ("relic-2", At(24, 30)), ("relic-3", At(24, 6)),
        ("relic-4", At(12, 30)), ("relic-5", At(18, 12)), ("relic-6", At(18, 24)),
    ];

    private static Point2 At(int x, int y) => new(Length.FromInches(x), Length.FromInches(y));

    // The Reliquaries still on the table in that Turn.
    public static IEnumerable<(string Id, Point2 At)> Active(int turn) =>
        Relics.Skip(turn <= 1 ? 0 : turn == 2 ? 2 : 4);

    // The Reliquary within 1" of the model that is on the table and not yet claimed this Turn, or null.
    public static string? ClaimableBy(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is not { } body ? null
        : Active(state.Turn).Where(r => !state.RelicClaims.Any(c => c.Relic == r.Id) && ExactMath.Near(body.Centre, r.At, body.Radius + Reach, strict: false))
            .Select(r => r.Id).FirstOrDefault();

    // Why the model may not take a Claim Reliquary ACTION now; null when it may.
    public static string? ClaimRefusal(MatchState state, ModelState model) =>
        !Is(state.Setup) ? "Reliquaries are only in the Relic Hunt scenario."
        : model.Status != ModelStatus.Standing ? "A Down model cannot claim a Reliquary."
        : ClaimableBy(state, model) is null ? "There is no unclaimed Reliquary within 1\" of the model."
        : null;

    // The model's base is within 1" of a Reliquary still on the table (Protect the Relic).
    public static bool NearRelic(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { } body && Active(state.Turn).Any(r => ExactMath.Near(body.Centre, r.At, body.Radius + Reach, strict: false));

    // The Victory Points the seat's claims of this Turn score.
    public static int PointsFor(MatchState state, Seat seat)
    {
        var claimed = state.RelicClaims.Count(c => c.Seat == seat);
        return state.Turn >= TurnLimit ? claimed * LatePoints : Math.Min(claimed, MaxEarlyPoints);
    }
}
