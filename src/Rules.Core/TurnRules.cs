using Rules.Core.State;

namespace Rules.Core;

// Questions about a state that both TurnSequence (deciding) and Reducer (checking events) ask.
// Pure functions of the state; no dice.
internal static class TurnRules
{
    public static IEnumerable<ModelState> ModelsOf(MatchState state, Seat seat) =>
        state.Models.Where(m => m.Seat == seat);

    public static int WarbandSize(MatchState state, Seat seat) => ModelsOf(state, seat).Count();

    // Models that are Down or Out of Action (rulebook 1.0.2 p. 50).
    public static int DownOrOut(MatchState state, Seat seat) =>
        ModelsOf(state, seat).Count(m => m.Status != ModelStatus.Standing && !Scenarios.ArmouredTrain.Escaped(state, m.Id) && !PerkRules.AwaitedAway(state, m) && !PerkRules.Has(state, m.Id, Perks.Companion));

    // LEADER (p. 55): +1 DICE to the warband's Morale Checks while at least one LEADER model is on the battlefield and
    // neither Down nor Out of Action (U106).
    public static int LeaderDice(MatchState state, Seat seat) =>
        (ModelsOf(state, seat).Any(m => m.Deployed && m.Position is not null && m.Status == ModelStatus.Standing
            && state.Setup?.ProfileOf(m.Id) is { } p && p.Traits.HasFlag(ModelTraits.Leader)) ? 1 : 0) + PerkRules.SteadyDice(state, seat) + state.SeatFor(seat).MoraleDice;

    // Models counted for Initiative. Provisional rule R1 chooses between the two chapters (p. 32 / Core p. 14).
    public static int InitiativeCount(MatchState state, Seat seat)
    {
        var count = state.Setup!.Profile.InitiativeCount;
        return ModelsOf(state, seat).Count(m => m.Deployed && count switch
        {
            InitiativeCounting.ExcludeDownAndOutOfAction => m.Status == ModelStatus.Standing,
            _ => m.Status != ModelStatus.OutOfAction,
        });
    }

    // Supply Raid (U176), Relic Hunt (U177): during Deployment only models within the seat's cap may still be set up.
    public static bool HasUndeployed(MatchState state, Seat seat) =>
        ModelsOf(state, seat).Any(m => !m.Deployed && (state.Phase != Phase.Deployment || Scenarios.Reinforcements.MayDeploy(state, m)));

    // Deployment is over: the order is set and neither seat has a model left to set up.
    public static bool DeploymentDone(MatchState state) =>
        state.DeploymentFirst is not null && !HasUndeployed(state, Seat.One) && !HasUndeployed(state, Seat.Two);

    // Deployment alternates starting with DeploymentFirst; a side with nothing left lets the other continue (p. 152).
    public static Seat? NextDeployer(MatchState state)
    {
        if (state.DeploymentFirst is not { } first)
        {
            return null;
        }
        if (state.LastDeployer is not { } last)
        {
            return HasUndeployed(state, first) ? first : HasUndeployed(state, first.Opponent()) ? first.Opponent() : null;
        }
        if (HasUndeployed(state, last.Opponent()))
        {
            return last.Opponent();
        }
        return HasUndeployed(state, last) ? last : null;
    }

    // A model can be activated if it is in play and has not activated this turn. A Down model can
    // be activated: it stands back up when next activated (Core p. 20).
    public static bool CanActivate(ModelState model) =>
        model.Deployed && model.Status != ModelStatus.OutOfAction && !model.ActivatedThisTurn;

    // Rules 1.1 (U207): Hold Your Fire! names the only model its player may activate next.
    public static bool MayActivate(MatchState state, ModelState model) => CanActivate(model)
        && (state.Called is not { } called || called == model.Id || state.FindModel(called) is not { } named || named.Seat != model.Seat || !CanActivate(named));

    public static bool HasActivatable(MatchState state, Seat seat) =>
        ModelsOf(state, seat).Any(CanActivate);

    // Players alternate; when one side runs out the other activates its remaining models (p. 33).
    public static Seat? NextActivator(MatchState state)
    {
        if (state.Phase != Phase.Activation)
        {
            return null;
        }
        if (state is { CalledNow: true, Called: { } now } && state.FindModel(now) is { } named && CanActivate(named))
        {
            return named.Seat;
        }
        if (state.LastActivator is not { } last)
        {
            if (state.FirstActivator is not { } first)
            {
                return null;
            }
            return HasActivatable(state, first) ? first : HasActivatable(state, first.Opponent()) ? first.Opponent() : null;
        }
        if (HasActivatable(state, last.Opponent()))
        {
            return last.Opponent();
        }
        return HasActivatable(state, last) ? last : null;
    }

    // A check is needed when half the warband (rounded up) is Down or Out of Action, or the warband is
    // Shaken (pp. 21 and 50). 2 * count >= size is "half or more, rounded up".
    // Rules 1.1 Proud Defiance (U165): none while a model of the seat with it is on the battlefield (not Out of Action).
    // Great War (U171) and Relic Hunt (U177): neither side takes Morale Checks.
    // Rules 1.1 Field Shrine (U189): each of the seat's shrines on the battlefield counts as 3 more models not Down or Out
    // of Action for Morale, at most 9.
    public static int ShrineBonus(MatchState state, Seat seat) => Math.Min(9, 3 * state.Shrines.Count(s => s.Seat == seat));

    public static bool NeedsMoraleCheck(MatchState state, Seat seat) =>
        !Scenarios.GreatWar.Is(state.Setup) && !Scenarios.RelicHunt.Is(state.Setup)
        && (state.SeatFor(seat).Shaken || 2 * DownOrOut(state, seat) >= WarbandSize(state, seat) + ShrineBonus(state, seat))
        && !state.Models.Any(m => m.Seat == seat && m.Status != ModelStatus.OutOfAction && state.Setup?.ProfileOf(m.Id) is { ProudDefiance: true });

    // Seats that still have to make a Morale Check this turn.
    public static List<Seat> MoraleRemaining(MatchState state)
    {
        var remaining = new List<Seat>(2);
        foreach (var seat in new[] { Seat.One, Seat.Two })
        {
            var s = state.SeatFor(seat);
            if (!s.MoraleChecked && !s.Fled && NeedsMoraleCheck(state, seat))
            {
                remaining.Add(seat);
            }
        }
        return remaining;
    }

    public static MatchState WithSeat(MatchState state, Seat seat, SeatState value) =>
        seat == Seat.One ? state with { One = value } : state with { Two = value };

    public static MatchState WithModel(MatchState state, ModelState model)
    {
        for (var i = 0; i < state.Models.Length; i++)
        {
            if (state.Models[i].Id == model.Id)
            {
                return state with { Models = state.Models.SetItem(i, model) };
            }
        }
        throw new InvalidOperationException($"Unknown model {model.Id}.");
    }
}
