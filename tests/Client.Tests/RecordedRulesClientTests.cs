using Client.Core;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Hallucinogen Disguise (U244), the Bombardment Horde's swap (U245) and Abyssal Claws after a free strike (U246) as the
// player meets them: the placement preview, the action bar and the decision bar, in states from whole bot matches.
public class RecordedRulesClientTests
{
    private static IEnumerable<MatchState> States(int seeds, Func<ModelProfile, ModelProfile> with)
    {
        var warbands = Content.Load(Content.MeleePath()).Select(w => w with { Models = [.. w.Models.Select(m => m with { Profile = with(m.Profile) })] }).ToList();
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
    public void ThePlacementPreviewAgreesWithTheRulesForADisguise()
    {
        var (near, far) = (0, 0);
        foreach (var state in States(2, p => p with { Traits = p.Traits | ModelTraits.Infiltrator, Gear = Gear.Disguised }).Where(s => s.Phase == Phase.Deployment && s.Pending is null))
        {
            if (MatchView.NextDeployer(state) is not { } seat || state.Models.FirstOrDefault(m => m.Seat == seat && !m.Deployed) is not { } model)
            {
                continue;
            }
            for (var x = 2; x < 36; x += 3)
            {
                for (var y = 2; y < 36; y += 3)
                {
                    var at = Previews.PointAt(x, y);
                    var rules = TurnSequence.Check(state, new PlaceModel(seat, model.Id, at));
                    var preview = Previews.Place(state, seat, model.Id, at);
                    Assert.Equal(rules?.Text, preview.Refusal?.Text);
                    near += rules?.Text == Placement.DisguiseText ? 1 : 0;
                    far += rules is null ? 1 : 0;
                }
            }
        }
        Assert.True(near > 0 && far > 0, $"{near} {far}");
    }

    [Fact]
    public void TheBarOffersABombardmentAndThenAPointToAimAt()
    {
        var seen = false;
        foreach (var state in States(2, p => p.HasRangedWeapon ? p with { RangedWeaponKeywords = WeaponKeywords.Automatic3 | WeaponKeywords.Bombards, Rites = Rites.Overdrive } : p))
        {
            if (state.Pending is not null || state.InProgress is not null || state.ActiveModel is not { } active
                || TurnSequence.Check(state, new UseRite(state.FindModel(active)!.Seat, active, Rites.Overdrive)) is not null)
            {
                continue;
            }
            var seat = state.FindModel(active)!.Seat;
            var interaction = new Interaction();
            interaction.Update(state, seat);
            var button = Assert.Single(interaction.Bar(null).Items, i => i.Label == "Bombard");
            Assert.Empty(Previews.BlastWeaponsOf(state, active));
            var ready = Reducer.Apply(state, TurnSequence.Decide(state, button.Command!, new SeededDice(1)).Events.Single());
            Assert.Equal([0], Previews.BlastWeaponsOf(ready, active));
            interaction.Update(ready, seat);
            Assert.DoesNotContain(interaction.Bar(null).Items, i => i.Label == "Bombard");
            seen = true;
        }
        Assert.True(seen);
    }

    [Fact]
    public void TheClawsPlayerIsAskedAndThenOffersOnlyTheFight()
    {
        var (asked, lent) = (0, 0);
        foreach (var state in States(25, p => p with { AbyssalClaws = p.HasMeleeWeapon, Gear = Gear.ClawsStrike }))
        {
            var interaction = new Interaction();
            if (state is { Pending: { Kind: DecisionKind.ClawMove } pending, ActiveModel: { } struck } && state.FindModel(struck)!.Seat != pending.Seat)
            {
                interaction.Update(state, pending.Seat);
                var bar = interaction.Bar(null);
                Assert.Equal(state.ClawsOwed!.Model, bar.Anchor);
                Assert.Equal(TurnSequence.LegalCommands(state), bar.Items.Select(i => i.Command!));
                asked++;
            }
            else if (state is { Commanded.Claws: true, Pending: null, InProgress: null, ActiveModel: { } clawer } && !state.Actions.HasFlag(ActionsTaken.Fight))
            {
                interaction.Update(state, state.FindModel(clawer)!.Seat);
                Assert.Equal([InteractionMode.Fight, InteractionMode.Combat], interaction.Available);
                Assert.Contains(interaction.Bar(null).Items, i => i.Label == "End fight");
                lent++;
            }
        }
        Assert.True(asked > 0 && lent > 0, $"{asked} {lent}");
    }
}
