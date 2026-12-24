using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core;

// Rules 1.1 (U208 on): what the battlekit and abilities named by Gear do. A roll they ask for goes through RollInProgress
// (RollStage.GearRoll), so markers, Blessings and spells count on it as on any Success Roll.
public static class GearRules
{
    public const string Ref = "1.1";

    private static readonly Length Touch = Length.Inch;

    public static bool Has(MatchState state, ModelId model, Gear gear) => state.Setup?.ProfileOf(model) is { } p && (p.Gear & gear) != 0;

    internal static bool Any(MatchState state, Gear gear) => state.Setup is { } setup && setup.Models.Any(m => m.Profile is { } p && (p.Gear & gear) != 0);

    // The nearest-listed enemy of the model with that gear on the battlefield within reach of it, or null.
    private static ModelState? EnemyNear(MatchState state, ModelState model, Gear gear, Length reach) =>
        Board.BodyOf(state, model) is { } body
            ? state.Models.FirstOrDefault(m => m.Seat != model.Seat && Has(state, m.Id, gear) && Board.BodyOf(state, m) is { } other && Measure.IsWithin(body, other, reach))
            : null;

    // ---- Rolls ----

    internal static bool IsRisky(Gear what) => what is Gear.BirdHeld;

    // After every event: the rolls it makes models take, then the next of them is brought up once nothing
    // else is under way.
    internal static MatchState After(MatchState before, GameEvent e, MatchState next)
    {
        if (next.Setup is null)
        {
            return next;
        }
        switch (e)
        {
            case RetreatDeclared r when Any(next, Gear.BirdHeld) && EnemyNear(before, before.FindModel(r.Model)!, Gear.BirdHeld, Touch) is { } bird:
                next = next with { GearChecks = next.GearChecks.Add(new(r.Model, Gear.BirdHeld, bird.Id)) };
                break;
            case ChargeMoved or ChargeCarriedOn or ChargeStopped when Any(next, Gear.GreedFells):
                var charger = e switch { ChargeMoved c => c.Model, ChargeCarriedOn c => c.Model, _ => ((ChargeStopped)e).Model };
                // A charge that may still carry on has not finished; one a mine halted is asked once it is over (Settle).
                if (next.InProgress is null && next.FindModel(charger) is { Position: not null } arrived
                    && (next.MineStop is null ? EnemyNear(next, arrived, Gear.GreedFells, Touch) : EnemyNear(next, arrived, Gear.GreedFells, Length.FromInches(12))) is { } standard)
                {
                    next = next with { GearChecks = next.GearChecks.Add(new(charger, Gear.GreedFells, standard.Id)) };
                }
                break;
        }
        return Settle(next);
    }

    private static bool Idle(MatchState state) =>
        state.InProgress is null && state.Pending is null && state.MineStop is null && state.PushOwed is null && state.Phase is not (Phase.Ended or Phase.None);

    private static MatchState Settle(MatchState state)
    {
        while (!state.GearChecks.IsEmpty && Idle(state))
        {
            var check = state.GearChecks[0];
            state = state with { GearChecks = state.GearChecks.RemoveAt(0) };
            if (state.FindModel(check.Model) is { Status: ModelStatus.Standing, Position: not null } model && (check.What != Gear.GreedFells || EnemyNear(state, model, Gear.GreedFells, Touch) is not null))
            {
                return state with { InProgress = new RollInProgress(RollStage.GearRoll, check.Model, Gear: check.What) };
            }
        }
        return state;
    }

    internal static MatchState Tested(MatchState state, GearTested e)
    {
        var next = state with { InProgress = null };
        if (e.Check.Outcome != SuccessOutcome.Failure)
        {
            return next;
        }
        return e.What switch
        {
            Gear.BirdHeld => next with { Retreat = null, MustEndActivation = Reducer.RiskyEnds(next, e.Model) },
            _ => TurnRules.WithModel(next, next.FindModel(e.Model)! with { Status = ModelStatus.Down }),
        };
    }
}
