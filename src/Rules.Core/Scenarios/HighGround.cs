using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario XI, "The High Ground" (Digital Rulebook 1.0.2, pp. 192-194; U174).
//
// Built: five Objectives, each a whole tower at least 6" tall (the central one the tallest); a warband controls one with
// more of its models on it or within 1" of it than enemy models, and a warband with models on it beats one with none
// on it (Controls); five Turns; the usual deployment; after deployment each player secretly picks a Top Priority
// Objective (DecisionKind.TopPriority). Victory Points: 2 for each Objective controlled at the end of each Turn; 1 each
// time a model takes an enemy Out of Action with a Melee Attack that has the Diving Charge modifier; at the end of the
// game 3 for controlling the opponent's Top Priority and 3 for controlling one's own (PrioritiesScored); 1 per
// Glorious Deed (Death From Above, Down with You, King of the Hill). INFILTRATORS set up by their own rule not within
// 3" of an Objective.
// Not built: Back to the Mud (nothing in the engine makes an enemy fall), Victory or Death (campaigns only), the
// terrain roll-off (the map is fixed).
public static class HighGround
{
    public const string ScenarioId = CampaignTables.HighGround;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const int TurnLimit = 5;
    public const int PriorityBonus = 3;
    public static readonly Length InfiltratorGap = Length.FromInches(3);

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 5, null));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    // The Objective tower the model stands on (its centre over the platform), if any.
    public static TerrainBlock? ObjectiveUnder(MatchState state, ModelState model)
    {
        if (Board.ScenarioOf(state) is not { } scenario || Board.BodyOf(state, model) is not { } body || body.Elevation == Length.Zero)
        {
            return null;
        }
        foreach (var id in scenario.ObjectiveIds)
        {
            var piece = scenario.Battlefield.Terrain.First(t => t.Id == id);
            if (piece.Climb is not null && piece.Footprint.ContainsInside(body.Centre))
            {
                return piece;
            }
        }
        return null;
    }

    // Who controls the Objective piece (p. 193): more friendly models on, in or within 1" of it than enemy models; a
    // warband with models on the piece beats one with none on it. Down models count, Out of Action ones are off the table.
    public static Seat? Controller(MatchState state, string objectiveId)
    {
        var piece = Board.ScenarioOf(state)!.Battlefield.Terrain.First(t => t.Id == objectiveId);
        var on = new int[2];
        var near = new int[2];
        foreach (var model in Board.OnTable(state))
        {
            var body = Board.BodyOf(state, model)!;
            if (body.Elevation != Length.Zero)
            {
                if (piece.Footprint.ContainsInside(body.Centre))
                {
                    on[(int)model.Seat]++;
                }
                continue;
            }
            if (piece.Footprint.Parts.Any(p => Deeds.Near(body.Centre, p, body.Radius + Length.Inch, strict: false)))
            {
                near[(int)model.Seat]++;
            }
        }
        if ((on[0] > 0) != (on[1] > 0))
        {
            return on[0] > 0 ? Seat.One : Seat.Two;
        }
        var one = on[0] + near[0];
        var two = on[1] + near[1];
        return one == two ? null : one > two ? Seat.One : Seat.Two;
    }

    // The end-of-game points for the Top Priority Objectives: each seat scores 3 if it controls its opponent's pick and 3
    // if it controls its own (so 6 when both picked the same one and it holds it).
    public static (int One, int Two) PriorityPoints(MatchState state, string onePick, string twoPick)
    {
        var onePickHolder = Controller(state, onePick);
        var twoPickHolder = Controller(state, twoPick);
        int For(Seat seat) => (onePickHolder == seat ? PriorityBonus : 0) + (twoPickHolder == seat ? PriorityBonus : 0);
        return (For(Seat.One), For(Seat.Two));
    }
}
