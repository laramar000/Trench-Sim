using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// Scenario V, "Armoured Train" (U193), with rules 1.1.
//
// Built: three wagons "wagon-N" (climbable, a ladder on each long side, which is also its door) on a 48" table, standard
// deployment, INFILTRATORS as usual, five Turns, Morale as usual. ACTIONS: Unlock Wagon (within 1" of a door of a locked
// wagon, a Success Roll; then D3 Supply Crates stand at that door), Draw Supplies (within 1" of a crate, a Success Roll:
// a BLESSING MARKER, the crate is emptied, 1 VP), Carry (within 1" of a crate), Drop, Escape (in contact with a table
// edge in a Deployment Zone: the model and crate leave, 3 VP). A carrier may only Move or Retreat (or Drop or Escape); a
// carrier attacked in melee, taken Down or Out of Action leaves the crate where it is. A model within 1" of the Gun
// Battery on the middle wagon may fire it (as Hunt for Heroes' battery: 48", +2 INJURY DICE, HEAVY, IGNORE ARMOUR,
// pushes), if it has not moved.
// Two embankments 5" high with Open sides carry the train, joined by a bridge models pass over or under (U197).
// Our readings (U193): "on an embankment" of King of the Hill is any part of the base on the 12" strip; wagons are 3" tall; an escaped model
// is no casualty for Morale; the book gives no way to destroy a crate, so none is destroyed.
public static class ArmouredTrain
{
    public const string ScenarioId = CampaignTables.ArmouredTrain;
    public const string RulesVersion = ClaimNoMansLand.RulesVersion;
    public const int TurnLimit = 5;
    public const string WagonPrefix = "wagon-";
    public const string GunWagon = "wagon-2";
    public const int DrawPoints = 1;
    public const int EscapePoints = 3;
    public const int HoldsAt = 3;
    public const string Ref = "1.0.2 Armoured Train, 1.1";
    public static readonly Length Reach = Length.Inch;
    public static readonly Length StripMin = Length.FromInches(18);
    public static readonly Length StripMax = Length.FromInches(30);
    private static readonly Length HoldReach = Length.FromInches(3);
    private static readonly Length Contact = Length.FromThousandths(5);

    public static readonly ScenarioDefinition Definition =
        new(ScenarioId, RulesVersion, TurnLimit, [ClaimNoMansLand.West, ClaimNoMansLand.East],
            new MapNeeds([ClaimNoMansLand.West, ClaimNoMansLand.East], 0, Archetype.NoMansLand));

    public static bool Is(MatchSetup? setup) => setup?.ScenarioId == ScenarioId;

    public static IEnumerable<TerrainBlock> Wagons(MatchState state) =>
        !Is(state.Setup) || state.Setup!.Scenario is not { } scenario ? []
        : scenario.Battlefield.Terrain.Where(t => t.Id.StartsWith(WagonPrefix, StringComparison.Ordinal));

    // The Gun Battery marker, on the middle wagon.
    public static IEnumerable<(string Id, bool Battery, Point2 At)> Gun(MatchState state) =>
        Wagons(state).Where(w => w.Id == GunWagon).Select(w =>
        {
            var r = w.Footprint.Bounds;
            return ("train-gun", true, new Point2(Length.FromThousandths((r.Min.X.Thousandths + r.Max.X.Thousandths) / 2), Length.FromThousandths((r.Min.Y.Thousandths + r.Max.Y.Thousandths) / 2)));
        });

    private static bool Near(MatchState state, ModelState model, Point2 at) =>
        Board.BodyOf(state, model) is { Under: false } body && ExactMath.Near(body.Centre, at, body.Radius + Reach, strict: false);

    // The locked wagon whose door the model is within 1" of, and that door.
    public static (string Wagon, Point2 Door)? DoorFor(MatchState state, ModelState model)
    {
        foreach (var wagon in Wagons(state).Where(w => state.Train?.Unlocked.Contains(w.Id) != true && w.Climb is not null))
        {
            foreach (var ladder in wagon.Climb!.Ladders)
            {
                if (Near(state, model, ladder.At))
                {
                    return (wagon.Id, ladder.At);
                }
            }
        }
        return null;
    }

    public static CrateAt? CrateNear(MatchState state, ModelState model) =>
        state.Train?.Loose.FirstOrDefault(c => Near(state, model, c.At)) is { Id: not null } crate ? crate : null;

    public static string? CarriedBy(MatchState state, ModelId model) =>
        state.Train?.Carried.FirstOrDefault(c => c.Model == model) is { Id: not null } held ? held.Id : null;

    public static bool Escaped(MatchState state, ModelId model) => state.Train?.Escaped.Contains(model) == true;

    private static bool AtEdge(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { } body && Board.ScenarioOf(state) is { } scenario
        && (body.Centre.X - body.Radius <= Contact || body.Centre.X + body.Radius >= scenario.Battlefield.Width - Contact);

    // King of the Hill: on the railway strip and within 3" of a wagon.
    public static bool Holding(MatchState state, ModelState model) =>
        Board.BodyOf(state, model) is { Under: false } body && body.Centre.X + body.Radius > StripMin && body.Centre.X - body.Radius < StripMax
        && Wagons(state).Any(w => w.Footprint.CircleWithin(body.Centre, body.Radius, HoldReach));

    public static string? ActionRefusal(MatchState state, ModelState model, SelfActionKind action) =>
        !Is(state.Setup) ? "Wagons are only in the Armoured Train scenario."
        : model.Status != ModelStatus.Standing ? "A Down model cannot do that."
        : CarriedBy(state, model.Id) is not null ? "A model carrying a crate can only Move or Retreat."
        : action == SelfActionKind.UnlockWagon
            ? DoorFor(state, model) is null ? "Unlock Wagon needs the model within 1\" of a locked wagon's door." : null
            : CrateNear(state, model) is null ? "Draw Supplies needs the model within 1\" of a Supply Crate." : null;

    public static string? CrateRefusal(MatchState state, ModelState model, CrateKind kind)
    {
        if (!Is(state.Setup))
        {
            return "Supply Crates are only in the Armoured Train scenario.";
        }
        if (model.Status != ModelStatus.Standing)
        {
            return "A Down model cannot handle a crate.";
        }
        var carried = CarriedBy(state, model.Id);
        return kind switch
        {
            CrateKind.Carry => carried is not null ? "The model already carries a crate." : CrateNear(state, model) is null ? "There is no Supply Crate within 1\"." : null,
            CrateKind.Drop => carried is null ? "The model carries no crate." : null,
            CrateKind.Escape => carried is null ? "The model carries no crate." : !AtEdge(state, model) ? "Escaping needs contact with a table edge in a Deployment Zone." : null,
            _ => "That is not one of the choices on offer.",
        };
    }
}
