using Match.Protocol;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Server.Tests;

// Hunt for Heroes over the wire (U178): a practice match is played to its end with both connections keeping the
// server's hashes; the picks, the Unforeseen Event rolls and both kinds of scoring reach both seats. (The practice
// warbands have no ELITE model, so each seat names no Mark and no Asset; the hiding of real picks is checked by
// HuntForHeroesSoakTests, which hashes each seat's view.)
public class HuntWireTests
{
    private const string Name = "ranged-2v2" + ScenarioSetups.HuntForHeroesSuffix;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void APracticeMatchPlaysToItsEndOnBothSeats(int seed)
    {
        var harness = new Harness(seed);
        var (one, two) = harness.Pair(Name);
        Play.ToEnd(one, two, seed);
        Assert.Equal(Phase.Ended, one.Mirror.State.Phase);
        Assert.Equal(one.Mirror.Hash, two.Mirror.Hash);
        foreach (var client in new[] { one, two })
        {
            var events = client.Inbox.OfType<EventPublished>().Select(p => p.Event).ToList();
            Assert.Equal(2, events.OfType<AssetChosen>().Count());
            Assert.All(events.OfType<AssetChosen>(), a => Assert.Null(a.Model));
            Assert.NotEmpty(events.OfType<HeroesScored>());
        }
        var log = harness.Lobby.LogOf(one.Welcome!.Code)!.Select(p => p.Event).ToList();
        if (one.Mirror.State.Outcome!.Reason == OutcomeReason.VictoryPoints)
        {
            Assert.Single(log.OfType<MarksScored>());
            Assert.Equal(4, log.OfType<UnforeseenRolled>().Count());
        }
    }
}
