using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario II, "Hunt for Heroes" (Digital Rulebook 1.0.2, pp. 154-156; U178).
//
// Built: four Objectives, each a whole ruined building (the map puts them on the printed marker places); five Turns; the
// usual deployment; INFILTRATORS set up by their own rule not within 8" of an Objective. After deployment each player
// secretly names up to three enemy ELITE models as Marks and one friendly ELITE model as its Asset
// (DecisionKind.HuntPicks; MatchHost sends the other seat MarkChosen and AssetChosen without the model). At the start of
// each Turn after the first a D6 is rolled; on a 5 or 6 a D3 picks an Unforeseen Event: Rising Fog (Ranged Weapons' Range
// halved this Turn and the next, Board.RangeOf), Rain, Mud and Guts (-2 DICE to Melee Attacks this Turn and the next,
// MeleeAttackDeclared.Mud). Victory Points: at the end of each Turn 1 for each Objective with one of the seat's models
// within 1" of it and 1 for each it controls (more models on, in or within 1" of it than the enemy: Controller); at the
// end of the game 2 for each enemy Mark taken Out of Action and 3 if the Asset was not (MarksScored, which reveals the
// picks); 1 per Glorious Deed: Sharp Shooter, Death From Above, High Risk High Reward and Kill their Leaders (the last two
// are worked out when the picks are revealed, from who took whom Out of Action).
// The defence works are built (U190: Works, Board.WorksRefusal), Deep Craters and Dangerous Fall too (U191: CraterRefusal,
// Geometry.Pit). Not built: the terrain roll-off (the map is fixed).
public static class HuntForHeroes
{
    public const string ScenarioId = CampaignTables.HuntForHeroes;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const string Ref = "1.0.2 pp. 154-156";
    public const int TurnLimit = 5;
    public const int MaxMarks = 3;
    public const int MarkPoints = 2;
    public const int AssetPoints = 3;
    public const int MudPenalty = 2;
    public const int EventFrom = 5;
    public static readonly Length InfiltratorGap = Length.FromInches(8);

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 4, Archetype.NoMansLand));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    // Rising Fog and Rain, Mud and Guts last the Turn they are rolled in and the next one.
    public static bool Foggy(MatchState state) => Is(state.Setup) && state.Turn > 0 && state.Turn <= state.FogUntil;
    public static bool Muddy(MatchState state) => Is(state.Setup) && state.Turn > 0 && state.Turn <= state.MudUntil;

    // A ranged weapon's Range: halved while Rising Fog lasts (Long Range is then half of that).
    public static Length RangeOf(MatchState state, ModelProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return Foggy(state) ? Length.FromThousandths(profile.RangedRange.Thousandths / 2) : profile.RangedRange;
    }

    // The Unforeseen Event a D6 and D3 give (null on a D6 of 1-4).
    public static UnforeseenEvent? EventOf(int roll, int? table) =>
        roll < EventFrom || table is not (>= 1 and <= 3) ? null : (UnforeseenEvent)table.Value;

    public static string Name(UnforeseenEvent e) => e switch
    {
        UnforeseenEvent.RisingFog => "Rising Fog",
        UnforeseenEvent.RainMudAndGuts => "Rain, Mud and Guts",
        UnforeseenEvent.DeepCraters => "Deep Craters",
        _ => throw new ArgumentOutOfRangeException(nameof(e)),
    };

    // Whether a model is on, in or within 1" of the Objective piece: its base within 1" of the footprint (a model on top
    // stands over it).
    public static bool AtObjective(MatchState state, ModelState model, string objectiveId)
    {
        var piece = Board.ScenarioOf(state)!.Battlefield.Terrain.First(t => t.Id == objectiveId);
        var body = Board.BodyOf(state, model);
        return body is not null && piece.Footprint.Parts.Any(p => Deeds.Near(body.Centre, p, body.Radius + Length.Inch, strict: false));
    }

    // Who controls the Objective piece (p. 154): more friendly models on, in or within 1" of it than enemy models. Down
    // models count, Out of Action ones are off the table.
    public static Seat? Controller(MatchState state, string objectiveId)
    {
        var count = new int[2];
        foreach (var model in Board.OnTable(state))
        {
            if (AtObjective(state, model, objectiveId))
            {
                count[(int)model.Seat]++;
            }
        }
        return count[0] == count[1] ? null : count[0] > count[1] ? Seat.One : Seat.Two;
    }

    // A seat's points at the end of a Turn: 1 for each Objective within 1" of one of its models, 1 for each it controls.
    public static int TurnPoints(MatchState state, Seat seat)
    {
        var points = 0;
        foreach (var id in Board.ScenarioOf(state)!.ObjectiveIds)
        {
            if (Board.OnTable(state).Any(m => m.Seat == seat && AtObjective(state, m, id)))
            {
                points++;
            }
            if (Controller(state, id) == seat)
            {
                points++;
            }
        }
        return points;
    }

    public static bool IsElite(MatchState state, ModelId id) => state.Setup?.ProfileOf(id)?.Traits.HasFlag(ModelTraits.Elite) == true;

    // The enemy ELITE models the seat may still name as Marks (at most three, each once), in id order.
    public static ImmutableArray<ModelId> MarkCandidates(MatchState state, Seat seat)
    {
        var picker = state.SeatFor(seat);
        if (picker.HuntPicked || picker.MarkCount >= MaxMarks)
        {
            return [];
        }
        var marked = picker.Marks.IsDefault ? [] : picker.Marks;
        return [.. state.Models.Where(m => m.Seat != seat && m.Status != ModelStatus.OutOfAction && IsElite(state, m.Id) && !marked.Contains(m.Id))
            .Select(m => m.Id).OrderBy(id => id.Value, StringComparer.Ordinal)];
    }

    // The friendly ELITE models the seat may name as its Asset, in id order (none: it names no Asset).
    public static ImmutableArray<ModelId> AssetCandidates(MatchState state, Seat seat) =>
        [.. state.Models.Where(m => m.Seat == seat && m.Status != ModelStatus.OutOfAction && IsElite(state, m.Id))
            .Select(m => m.Id).OrderBy(id => id.Value, StringComparer.Ordinal)];

    // The end-of-game points for one seat's picks: 2 for each of its Marks taken Out of Action, 3 if its Asset was not.
    public static int EndPoints(MatchState state, ImmutableArray<ModelId> marks, ModelId? asset) =>
        MarkPoints * marks.Count(m => state.FindModel(m)?.Status == ModelStatus.OutOfAction)
        + (asset is { } a && state.FindModel(a)?.Status != ModelStatus.OutOfAction ? AssetPoints : 0);

    public static ImmutableArray<ModelId> MarksOf(SeatState seat) => seat.Marks.IsDefault ? [] : seat.Marks;

    // U191 Deep Craters: six Crater Markers, placed alternately from the roll-off's winner.
    public const int Craters = 6;

    public static string CraterId(int index) => $"crater-{index + 1}";

    // Why a Crater Marker cannot go there, or null: its pit wholly on the table, not in a deployment zone, its marker
    // more than 2" from every terrain piece (other pits too, so pits never overlap: their markers stand 6" apart) and
    // every model's base.
    public static string? CraterRefusal(MatchState state, Point2 at)
    {
        if (Board.ScenarioOf(state) is not { } scenario)
        {
            return "There is no battlefield.";
        }
        var field = scenario.Battlefield;
        var r = Pit.Radius;
        if (at.X < r || at.Y < r || at.X > field.Width - r || at.Y > field.Height - r)
        {
            return "A crater lies wholly on the battlefield.";
        }
        if (field.Zones.Any(z => z.Area.CircleTouches(at, r)))
        {
            return "A Crater Marker cannot be placed within a deployment zone.";
        }
        if (field.Terrain.Any(t => t.Footprint.CircleTouches(at, CraterGap)) || field.Pits.Any(p => ExactMath.Near(p.Centre, at, Pit.Radius * 2 + CraterGap, strict: false)))
        {
            return "A Crater Marker cannot be placed within 2\" of a terrain piece.";
        }
        return Board.AllBodies(state).Any(b => ExactMath.Near(b.Centre, at, b.Radius + CraterGap, strict: false))
            ? "A Crater Marker cannot be placed within 2\" of a model." : null;
    }

    public static readonly Length CraterGap = Length.FromInches(2);

    // Legal places on a 1" grid, for LegalCommands and the bot (the table's middle first).
    public static IEnumerable<Point2> CraterPoints(MatchState state)
    {
        if (Board.ScenarioOf(state) is not { } scenario)
        {
            return [];
        }
        var field = scenario.Battlefield;
        var mid = new Point2(Length.FromThousandths(field.Width.Thousandths / 2), Length.FromThousandths(field.Height.Thousandths / 2));
        var points = new List<Point2>();
        for (var x = 2000L; x <= field.Width.Thousandths - 2000; x += 1000)
        {
            for (var y = 2000L; y <= field.Height.Thousandths - 2000; y += 1000)
            {
                points.Add(new Point2(Length.FromThousandths(x), Length.FromThousandths(y)));
            }
        }
        return points.OrderBy(p => ExactMath.DistanceSquared(p, mid)).ThenBy(p => p.X.Thousandths).ThenBy(p => p.Y.Thousandths).Where(p => CraterRefusal(state, p) is null);
    }

    // U190: the defence works: a marker at the centre of each "works-g-*" (Gun Battery) and "works-m-*" (Machine Gun
    // Emplacement) ruin of the map.
    public static IEnumerable<(string Id, bool Battery, Point2 At)> Works(MatchState state) =>
        !Is(state.Setup) || state.Setup!.Scenario is not { } scenario ? []
        : scenario.Battlefield.Terrain.Where(t => t.Id.StartsWith("works-g", StringComparison.Ordinal) || t.Id.StartsWith("works-m", StringComparison.Ordinal))
            .Select(t => (t.Id, t.Id.StartsWith("works-g", StringComparison.Ordinal), Centre(t.Footprint.Bounds)));

    private static Point2 Centre(Rect r) => new(Length.FromThousandths((r.Min.X.Thousandths + r.Max.X.Thousandths) / 2), Length.FromThousandths((r.Min.Y.Thousandths + r.Max.Y.Thousandths) / 2));
}

public enum UnforeseenEvent
{
    RisingFog = 1,
    RainMudAndGuts = 2,
    DeepCraters = 3,

}
