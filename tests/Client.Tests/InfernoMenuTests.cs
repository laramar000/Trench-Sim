using Client.Core;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Rules 1.1 (U151): the Combat menu offers Burning Inferno at 1, 2 or 3 Sin Markers, at a model and at a point; an entry
// is open exactly when the rules would take it, and the point's command carries the inferno weapon.
public class InfernoMenuTests
{
    private static List<Warband> Sorcerers() =>
        Content.Load(Content.DefaultPath()).Select(w => w with
        {
            Models = w.Models.Select(m => m with { Profile = m.Profile with { Traits = m.Profile.Traits | ModelTraits.Demonic, BurningInferno = true } }).ToList(),
        }).ToList();

    private static IEnumerable<MatchState> Activations(int sins)
    {
        for (var seed = 1; seed <= 3; seed++)
        {
            var state = MatchState.None;
            foreach (var e in Runner.Run(seed, Sorcerers()).Log)
            {
                state = Reducer.Apply(state, e);
                if (e is ActivationStarted && state.Pending is null && state.InProgress is null && state.ActiveModel is { } active)
                {
                    var i = state.Models.IndexOf(state.FindModel(active)!);
                    yield return state with { Models = state.Models.SetItem(i, state.Models[i] with { SinMarkers = sins }) };
                }
            }
        }
    }

    [Fact]
    public void InfernoEntriesFollowTheSinHeldAndAimAtAPoint()
    {
        var aimed = 0;
        foreach (var sins in new[] { 1, 3 })
        {
            foreach (var state in Activations(sins).Take(12))
            {
                var active = state.FindModel(state.ActiveModel!.Value)!;
                var interaction = new Interaction();
                interaction.Update(state, active.Seat);
                Assert.True(interaction.Start(InteractionMode.Combat));
                var entries = interaction.CombatEntries();
                for (var cost = 1; cost <= 3; cost++)
                {
                    var weapon = ModelProfile.InfernoWeapon + cost - 1;
                    var point = entries.Single(e => e.Mode == InteractionMode.Blast && e.Weapon == weapon);
                    Assert.Equal($"Burning Inferno at a point, {cost} Sin", point.Label);
                    Assert.Equal(Previews.ActionOpen(state, active.Seat, active.Id, PreviewKind.Point, weapon) is null, point.Enabled);
                    if (cost > sins)
                    {
                        Assert.False(point.Enabled);
                    }
                }
                var first = entries.Single(e => e.Mode == InteractionMode.Blast && e.Weapon == ModelProfile.InfernoWeapon);
                if (!first.Enabled || interaction.ChooseCombat(InteractionMode.Blast, weapon: ModelProfile.InfernoWeapon) != CombatPick.Target)
                {
                    continue;
                }
                var enemy = state.Models.First(m => m.Seat != active.Seat && m.Position is not null);
                var at = TablePoint.Of(enemy.Position!.Value);
                interaction.SetCursor(Math.Round(at.X, 1), Math.Round(at.Y, 1));
                var command = Assert.IsType<ShootPoint>(interaction.Preview!.Command);
                Assert.Equal(ModelProfile.InfernoWeapon, command.Weapon);
                Assert.Equal(TurnSequence.Check(state, command), interaction.Preview.Refusal);
                aimed++;
            }
        }
        Assert.True(aimed > 0, "No activation could aim the inferno at a point.");
    }

    // The Windows UI run at b8a98bb: the model-target entries were open and the preview legal at a cost the Court could
    // not pay, and the server refused. Each entry and each target's preview now say what the rules say.
    [Fact]
    public void InfernoAtAModelFollowsTheSinHeld()
    {
        var checkedTargets = 0;
        foreach (var sins in new[] { 1, 3 })
        {
            foreach (var state in Activations(sins).Take(12))
            {
                var active = state.FindModel(state.ActiveModel!.Value)!;
                for (var cost = 1; cost <= 3; cost++)
                {
                    var weapon = ModelProfile.InfernoWeapon + cost - 1;
                    foreach (var enemy in state.Models.Where(m => m.Seat != active.Seat && m.Position is not null && m.Status != ModelStatus.OutOfAction))
                    {
                        var preview = Previews.Target(state, active.Seat, PreviewKind.Shoot, active.Id, enemy.Id, weapon);
                        var rules = TurnSequence.Check(state, new Shoot(active.Seat, active.Id, enemy.Id) { Weapon = weapon });
                        Assert.Equal(rules is null, preview.Legal);
                        if (cost > sins)
                        {
                            Assert.False(preview.Legal);
                        }
                        checkedTargets++;
                    }
                    if (cost > sins)
                    {
                        Assert.NotNull(Previews.ActionOpen(state, active.Seat, active.Id, PreviewKind.Shoot, weapon));
                    }
                }
            }
        }
        Assert.True(checkedTargets > 0);
    }
}
