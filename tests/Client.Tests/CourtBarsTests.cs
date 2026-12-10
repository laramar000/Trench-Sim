using Client.Core;
using Match.Protocol;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Rules 1.1 (U150, U151): the Court's choices on the battlefield, driven through Interaction in states from whole bot
// matches (one side Court DEMONIC models with the SIN abilities and spells): the Perversion and spell bars offer exactly
// the rules' answers, and Raining Blood's picks (add, drop, at most 3) become the command the preview checks.
public class CourtBarsTests
{
    private static ModelProfile Sinful(ModelProfile p, int n)
    {
        var demon = p with { Traits = p.Traits | ModelTraits.Demonic, MortalSuffering = true, BeaconOfCorruption = true };
        return (n % 3) switch
        {
            0 => demon with { BlackHeart = true, RainingBlood = true, Slavemaster = true, SerpentMoon = true },
            1 => demon with { BloodMagic = true, RainingBlood = true, ChainFiend = true, SerpentMoon = true },
            _ => demon with { BurningInferno = true, BlackHeart = true, ChainFiend = true, SerpentMoon = true },
        };
    }

    private static IEnumerable<MatchState> States(int seeds)
    {
        var warbands = Content.Load(Content.MeleePath());
        for (var seed = 1; seed <= seeds; seed++)
        {
            var mixed = warbands.Select((w, wi) => w with
            {
                Models = [.. w.Models.Select((m, i) => m with { Profile = (seed + wi) % 2 == 0 ? Sinful(m.Profile, i + seed) : m.Profile })],
            }).ToList();
            var state = MatchState.None;
            foreach (var e in Runner.Run(seed, mixed).Log)
            {
                state = Reducer.Apply(state, e);
                yield return state;
            }
        }
    }

    // Rules 1.1 (U152, U153): the Serpent Moon and order bars offer exactly the rules' answers; the activation bar
    // offers a Command button per legal Slavemaster; a commanded Chain Fiend's bar offers only its ordered action.
    [Fact]
    public void TheMoonSlavemasterAndOrderBarsFollowTheRules()
    {
        var seen = new HashSet<string>();
        foreach (var state in States(20))
        {
            var interaction = new Interaction();
            if (state.Pending is { Kind: DecisionKind.SerpentMoon or DecisionKind.FiendOrder } pending)
            {
                interaction.Update(state, pending.Seat);
                var offered = interaction.Bar(null).Items.Where(i => i.Kind == BarKind.Decide).Select(i => i.Command).ToList();
                var legal = TurnSequence.LegalCommands(state).Where(c => CommandSeats.Of(c) == pending.Seat).ToList();
                Assert.Equal(legal.Count, offered.Count);
                Assert.All(legal, c => Assert.Contains(c, offered));
                seen.Add(pending.Kind.ToString());
                continue;
            }
            if (state.Pending is not null || state.Phase != Phase.Activation || state.ActiveModel is not { } active || state.InProgress is not null)
            {
                continue;
            }
            var seat = state.FindModel(active)!.Seat;
            interaction.Update(state, seat);
            var bar = interaction.Bar(null);
            var commands = TurnSequence.LegalCommands(state).OfType<CommandFiend>().ToList();
            Assert.Equal(commands.Count, bar.Items.Count(i => i.Command is CommandFiend));
            if (commands.Count > 0)
            {
                seen.Add("Command");
            }
            if (state.Commanded is { Order: { } order })
            {
                var modes = interaction.Available.Where(m => m != InteractionMode.Combat).ToList();
                var expected = order switch { FiendOrder.Move => InteractionMode.Move, FiendOrder.Shoot => InteractionMode.Shoot, _ => InteractionMode.Fight };
                Assert.Equal([expected], modes);
                Assert.Contains(bar.Items, i => i.Label == "End command");
                seen.Add($"Commanded{order}");
            }
        }
        Assert.Contains("SerpentMoon", seen);
        Assert.Contains("FiendOrder", seen);
        Assert.Contains("Command", seen);
        Assert.Contains(seen, s => s.StartsWith("Commanded", StringComparison.Ordinal));
    }

    [Fact]
    public void ThePerversionAndSpellBarsOfferTheRulesAnswers()
    {
        var seen = new HashSet<DecisionKind>();
        foreach (var state in States(30))
        {
            if (state.Pending is not { Kind: DecisionKind.Perversion or DecisionKind.CastSpell } pending)
            {
                continue;
            }
            var interaction = new Interaction();
            interaction.Update(state, pending.Seat);
            var bar = interaction.Bar(null);
            var offered = bar.Items.Where(i => i.Kind == BarKind.Decide).Select(i => i.Command).ToList();
            var legal = TurnSequence.LegalCommands(state).Where(c => CommandSeats.Of(c) == pending.Seat).ToList();
            Assert.Equal(legal.Count, offered.Count);
            Assert.All(legal, c => Assert.Contains(c, offered));
            Assert.All(bar.Items.Where(i => i.Kind == BarKind.Decide), i => Assert.False(string.IsNullOrWhiteSpace(i.Label)));
            if (pending.Kind == DecisionKind.Perversion)
            {
                Assert.Contains(bar.Items, i => i.Label == "Place Blood");
                Assert.Contains(bar.Items, i => i.Label == "Take 1 Sin");
            }
            else
            {
                var spell = TurnSequence.OfferedSpell(state)!.Value;
                Assert.Contains(bar.Items, i => i.Label == $"Cast {Spells.Name(spell)}");
                Assert.Contains(bar.Items, i => i.Label == "No spell");
            }
            seen.Add(pending.Kind);
        }
        Assert.Contains(DecisionKind.Perversion, seen);
        Assert.Contains(DecisionKind.CastSpell, seen);
    }

    [Fact]
    public void RainingBloodPicksBecomeTheCheckedCommand()
    {
        var tried = 0;
        foreach (var state in States(12))
        {
            if (state.Phase != Phase.Activation || state.Pending is not null || state.InProgress is not null || state.ActiveModel is not { } active
                || state.Setup!.ProfileOf(active) is not { RainingBlood: true } || state.Actions != ActionsTaken.None)
            {
                continue;
            }
            var caster = state.FindModel(active)!;
            var enemies = state.Models.Where(m => m.Seat != caster.Seat && m.Position is not null).Select(m => m.Id).Take(4).ToList();
            var interaction = new Interaction();
            interaction.Update(state, caster.Seat);
            if (!interaction.Start(InteractionMode.RainingBlood) || enemies.Count < 2)
            {
                continue;
            }
            foreach (var enemy in enemies)
            {
                interaction.SetTarget(enemy);
            }
            var kept = enemies.TakeLast(3).ToList();
            Assert.Equal(kept, interaction.RainTargets);
            var command = Assert.IsType<RainBlood>(interaction.Preview!.Command);
            Assert.Equal(kept, command.Targets);
            Assert.Equal(TurnSequence.Check(state, command), interaction.Preview.Refusal);
            // A click on a picked enemy drops it.
            interaction.SetTarget(kept[0]);
            Assert.Equal(kept.Skip(1).ToList(), interaction.RainTargets);
            var fewer = Assert.IsType<RainBlood>(interaction.Preview!.Command);
            Assert.Equal(kept.Skip(1).ToList(), fewer.Targets);
            Assert.Equal(TurnSequence.Check(state, fewer), interaction.Preview.Refusal);
            if (interaction.Preview.Legal)
            {
                Assert.True(TurnSequence.Decide(state, fewer, new SeededDice(tried)).IsAccepted);
            }
            tried++;
        }
        Assert.True(tried > 0, "No Raining Blood activation came up.");
    }
}
