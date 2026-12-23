using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Scenarios;

// What a model set up outside its zone by its own rule (INFILTRATOR, Forward Positions) must keep clear of, scenario by
// scenario; the server and the client's preview both use it. The High Ground (U174): 3" from the Objectives. Hunt for
// Heroes (U178): 8" from the Objectives. Don't Breathe (U179): the attacker's 8" from the Bunkers.
public static class ScenarioDeployment
{
    public static IReadOnlyCollection<string>? ClearOf(MatchState state, Seat seat)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (DontBreathe.Is(state.Setup))
        {
            return seat == state.Attacker ? [.. DontBreathe.Bunkers(state).Select(b => b.Id)] : null;
        }
        if (FromBelow.Is(state.Setup))
        {
            return [.. FromBelow.Pits(state).Select(p => p.Id)];
        }
        return (HighGround.Is(state.Setup) || HuntForHeroes.Is(state.Setup)) && Board.ScenarioOf(state) is { } scenario ? scenario.ObjectiveIds : null;
    }

    public static Length? Gap(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return HuntForHeroes.Is(state.Setup) ? HuntForHeroes.InfiltratorGap : DontBreathe.Is(state.Setup) ? DontBreathe.InfiltratorGap : FromBelow.Is(state.Setup) ? FromBelow.InfiltratorGap : null;
    }
}
