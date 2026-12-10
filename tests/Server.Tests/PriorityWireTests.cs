using Match.Protocol;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Server.Tests;

// The High Ground's secret Top Priority picks on the wire (U174): each connection is told its own pick and only that the
// other seat picked; both copies keep the server's hashes; the picks are revealed to both by PrioritiesScored.
public class PriorityWireTests
{
    private const string Name = "ranged-2v2" + ScenarioSetups.HighGroundSuffix;

    private static List<PriorityChosen> Picks(TestClient client) =>
        [.. client.Inbox.OfType<EventPublished>().Select(p => p.Event).OfType<PriorityChosen>()];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void EachSeatIsToldOnlyItsOwnPickUntilTheEnd(int seed)
    {
        var harness = new Harness(seed);
        var (one, two) = harness.Pair(Name);
        Play.ToEnd(one, two, seed);
        Assert.Equal(Phase.Ended, one.Mirror.State.Phase);
        foreach (var (client, seat) in new[] { (one, Seat.One), (two, Seat.Two) })
        {
            var picks = Picks(client);
            Assert.Equal(2, picks.Count);
            Assert.NotNull(picks.Single(p => p.Seat == seat).Objective);
            Assert.Null(picks.Single(p => p.Seat != seat).Objective);
        }
        Assert.Equal(one.Mirror.Hash, two.Mirror.Hash);
        var log = harness.Lobby.LogOf(one.Welcome!.Code)!.Select(p => p.Event).ToList();
        Assert.All(log.OfType<PriorityChosen>(), p => Assert.NotNull(p.Objective));
        if (one.Mirror.State.Outcome!.Reason == OutcomeReason.VictoryPoints)
        {
            var scored = log.OfType<PrioritiesScored>().Single();
            Assert.Equal(scored.OnePick, one.Mirror.State.One.Priority);
            Assert.Equal(scored.TwoPick, one.Mirror.State.Two.Priority);
        }
    }
}
