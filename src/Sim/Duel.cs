using Rules.Core.Commands;
using Rules.Core.State;

namespace Sim;

// The smarter computer player (SmartBot) against the plain Bot, over seeded matches: which warband sits where and which
// seat SmartBot has both alternate, so neither helps it. It sees what its seat would (no secrets of the other's).
public static class Duel
{
    public sealed record Score(string Scenario, int Won, int Drawn, int Lost, int PointsFor, int PointsAgainst, int Took, int Gave, TimeSpan Longest, IReadOnlyList<string> Unfinished)
    {
        public int Played => Won + Drawn + Lost;

        public override string ToString() =>
            $"{Scenario,-34} won {Won} drawn {Drawn} lost {Lost} VP {PointsFor}-{PointsAgainst} took out {Took}-{Gave} longest choice {Longest.TotalMilliseconds:0} ms" + string.Concat(Unfinished.Select(u => "\n  UNFINISHED " + u));
    }

    public static Score Play(string scenario, MatchSetup setup, IReadOnlyList<Warband> warbands, int seeds, int first = 1)
    {
        ArgumentNullException.ThrowIfNull(setup);
        int won = 0, drawn = 0, lost = 0, own = 0, other = 0, took = 0, gave = 0;
        var longest = TimeSpan.Zero;
        var unfinished = new List<string>();

        // The commands as they are asked for (the plain Bot's, at the end, are seldom wanted), and how long the first one took.
        IEnumerable<Command> Timed(IEnumerable<Command> commands)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var command in commands)
            {
                longest = clock.Elapsed > longest ? clock.Elapsed : longest;
                yield return command;
            }
        }

        for (var seed = first; seed < first + seeds; seed++)
        {
            var seat = seed / 2 % 2 == 0 ? Seat.One : Seat.Two;
            var smart = new SmartBot(seat, seed);
            MatchState? last = null;
            var result = Runner.Run(seed, warbands, setupOf: models => new MatchSetup(setup.RulesVersion, setup.ScenarioId, setup.TurnLimit, setup.Profile, setup.ZoneIds, models, setup.Scenario),
                player: state =>
                {
                    last = state;
                    if (SmartBot.Turn(state) != seat)
                    {
                        return null;
                    }
                    return Timed(smart.Propose(Seen(state, seat)));
                });
            if (!result.Terminal)
            {
                unfinished.Add(result.Describe());
                continue;
            }
            took += last!.Models.Count(m => m.Seat != seat && m.Status == ModelStatus.OutOfAction);
            gave += last.Models.Count(m => m.Seat == seat && m.Status == ModelStatus.OutOfAction);
            var winner = result.Outcome!.Winner;
            (won, drawn, lost) = (won + (winner == seat ? 1 : 0), drawn + (winner is null ? 1 : 0), lost + (winner == seat.Opponent() ? 1 : 0));
            own += seat == Seat.One ? result.VictoryPointsOne : result.VictoryPointsTwo;
            other += seat == Seat.One ? result.VictoryPointsTwo : result.VictoryPointsOne;
        }
        return new Score(scenario, won, drawn, lost, own, other, took, gave, longest, unfinished);
    }

    // The match as that seat sees it: the server keeps the same secrets from it (MatchHost.ViewFor).
    public static MatchState Seen(MatchState state, Seat seat)
    {
        ArgumentNullException.ThrowIfNull(state);
        var other = state.SeatFor(seat.Opponent()) with { Priority = null, Marks = default, Asset = null };
        var seen = seat == Seat.One ? state with { Two = other } : state with { One = other };
        if (state.Planted.Any(p => state.FindModel(p.Owner)!.Seat != seat))
        {
            seen = seen with { Planted = [.. seen.Planted.Select(p => state.FindModel(p.Owner)!.Seat == seat ? p : p with { Terrain = null })] };
        }
        return state.Attacker == seat ? seen with { Duds = [], DudsKnown = false } : seen;
    }
}
