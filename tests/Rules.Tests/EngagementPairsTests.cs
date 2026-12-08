using Rules.Core;
using Rules.Core.Geometry;
using Rules.Core.State;
using Sim;

namespace Rules.Tests;

// QoL I5: Engagement.Pairs, the read-only door the client draws melee links from, agrees with the rules' own engaged
// test (Board.IsEngaged) after every event of the simulated melee matches, and lists each enemy pair once, from Seat One to Seat Two.
public class EngagementPairsTests
{
    [Fact]
    public void ThePairsAreExactlyTheModelsTheRulesSayAreEngaged()
    {
        var states = 0;
        var withPairs = 0;
        var warbands = Content.Load(Content.MeleePath());
        for (var seed = 1; seed <= 10; seed++)
        {
            var state = MatchState.None;
            foreach (var e in Runner.Run(seed, warbands).Log)
            {
                state = Reducer.Apply(state, e);
                var pairs = Engagement.Pairs(state);
                states++;
                withPairs += pairs.Count > 0 ? 1 : 0;
                Assert.Equal(pairs.Count, pairs.Distinct().Count());
                foreach (var pair in pairs)
                {
                    var one = state.FindModel(pair.One)!;
                    var two = state.FindModel(pair.Two)!;
                    Assert.Equal(Seat.One, one.Seat);
                    Assert.Equal(Seat.Two, two.Seat);
                    Assert.True(Measure.IsWithin(Board.BodyOf(state, one)!, Board.BodyOf(state, two)!, Board.EngagementRange));
                }
                foreach (var model in Board.OnTable(state))
                {
                    Assert.Equal(Board.IsEngaged(state, model), pairs.Any(p => p.One == model.Id || p.Two == model.Id));
                }
            }
        }
        Assert.True(withPairs > 20, $"{withPairs} of {states} states had engaged models");
    }

    [Fact]
    public void AMatchWithoutASetupHasNoPairs() => Assert.Empty(Engagement.Pairs(MatchState.None));
}

// Proposal J2b (decision D2): the free attackers the Retreat preview names are exactly those the rules offer once the
// Retreat is declared, at every Retreat of the simulated melee matches.
public class FreeAttackersTests
{
    [Fact]
    public void ThePreviewsFreeAttackersAreTheOnesOfferedWhenTheRetreatIsDeclared()
    {
        var (retreats, offered) = (0, 0);
        var warbands = Content.Load(Content.MeleePath());
        for (var seed = 1; seed <= 30; seed++)
        {
            var state = MatchState.None;
            foreach (var e in Runner.Run(seed, warbands).Log)
            {
                if (e is Rules.Core.Events.RetreatDeclared declared)
                {
                    var preview = Engagement.FreeAttackersIfRetreating(state, declared.Model);
                    var after = Reducer.Apply(state, e);
                    var rules = Board.FreeFighters(after, after.Retreat!).Select(m => m.Id).ToList();
                    // The same models; the preview has no path yet, so it cannot know the order the path leaves them in
                    // (rules 1.1, U130), and lists them by id.
                    Assert.Equal(rules.Select(m => m.Value).Order(StringComparer.Ordinal), preview.Select(m => m.Value).Order(StringComparer.Ordinal));
                    retreats++;
                    offered += preview.Count;
                }
                state = Reducer.Apply(state, e);
            }
        }
        Assert.True(retreats > 5 && offered > 0, $"{retreats} retreats, {offered} free attackers");
    }

    [Fact]
    public void NoMatchOrModelMeansNoFreeAttackers() => Assert.Empty(Engagement.FreeAttackersIfRetreating(MatchState.None, new ModelId("a1")));
}
