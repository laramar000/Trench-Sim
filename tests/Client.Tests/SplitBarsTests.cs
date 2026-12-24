using Client.Core;
using Match.Protocol;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Rules 1.1 (U149): the Temporal Assassin's two decision bars, driven through Interaction in states from whole bot
// matches where every model of the melee warbands is a Temporal Assassin: the split question and the redeploy offer
// exactly the rules' answers, with their words, at the Assassin; the old action-bar Split mode is gone.
public class SplitBarsTests
{
    private static IEnumerable<MatchState> States(int seeds)
    {
        var warbands = Content.Load(Content.MeleePath()).Select(w => w with
        {
            Models = [.. w.Models.Select(m => m with { Profile = m.Profile with { TemporalAssassin = true } })],
        }).ToList();
        for (var seed = 1; seed <= seeds; seed++)
        {
            var state = MatchState.None;
            foreach (var e in Runner.Run(seed, warbands).Log)
            {
                state = Reducer.Apply(state, e);
                yield return state;
            }
        }
    }

    [Fact]
    public void TheSplitBarsOfferTheRulesAnswers()
    {
        var seen = new HashSet<DecisionKind>();
        foreach (var state in States(12))
        {
            if (state.Pending is not { Kind: DecisionKind.SplitTarget or DecisionKind.SplitPlace } pending)
            {
                continue;
            }
            var interaction = new Interaction();
            interaction.Update(state, pending.Seat);
            var bar = interaction.Bar(null);
            var holder = pending.Kind == DecisionKind.SplitTarget ? state.InProgress!.Actor : state.Split!.Model;
            Assert.Equal(holder, bar.Anchor);
            var items = bar.Items.Where(i => i.Kind == BarKind.Decide).ToList();
            var legal = TurnSequence.LegalCommands(state).Where(c => CommandSeats.Of(c) == pending.Seat).ToList();
            Assert.Equal(legal.Count, items.Count);
            Assert.All(legal, c => Assert.Contains(c, items.Select(i => i.Command)));
            if (pending.Kind == DecisionKind.SplitTarget)
            {
                Assert.Contains(items, i => i.Command is DeclineSplit && i.Label == "No split");
                Assert.All(items.Where(i => i.Command is NameSplitTarget), i => Assert.Equal($"Split to {((NameSplitTarget)i.Command!).Target.Value.ToUpperInvariant()}", i.Label));
            }
            else
            {
                Assert.All(items, i => Assert.StartsWith("Appear ", i.Label, StringComparison.Ordinal));
            }
            // The opponent sees no buttons for it.
            var other = new Interaction();
            other.Update(state, pending.Seat.Opponent());
            Assert.DoesNotContain(other.Bar(null).Items, i => i.Command is NameSplitTarget or DeclineSplit or SplitThroughTime);
            seen.Add(pending.Kind);
        }
        Assert.Contains(DecisionKind.SplitTarget, seen);
        Assert.Contains(DecisionKind.SplitPlace, seen);
    }

    [Fact]
    public void NoSplitModeIsOfferedOnTheActionBar()
    {
        Assert.DoesNotContain("Split", Enum.GetNames<InteractionMode>());
        Assert.DoesNotContain("Split", Enum.GetNames<PreviewKind>());
    }
}
