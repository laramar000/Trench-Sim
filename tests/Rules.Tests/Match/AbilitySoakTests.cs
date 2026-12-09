using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Rules.Tests.Match;

// Rules 1.1 (U137-U149): whole bot matches in which the melee warbands carry the newer abilities (spread over the models,
// a different mix per seed). Runner checks every event against the rules, the invariants and a replay of the log; this
// requires every match to end and each ability to come up at least once over the seeds.
public class AbilitySoakTests
{
    [Fact]
    [Trait("Rule", "Rules 1.1 abilities in whole simulated matches")]
    public void BotMatchesWithTheNewerAbilitiesEnd()
    {
        var warbands = Content.Load(Content.MeleePath());
        var failures = new List<string>();
        var seen = new HashSet<string>();
        for (var seed = 1; seed <= 60; seed++)
        {
            var mixed = warbands.Select((w, wi) => w with
            {
                Models = [.. w.Models.Select((m, i) => m with { Profile = Mix(m.Profile, i + seed + wi) })],
            }).ToList();
            var result = Runner.Run(seed, mixed);
            if (!result.Terminal)
            {
                failures.Add(result.Describe());
            }
            for (var i = 0; i < result.Log.Count; i++)
            {
                var e = result.Log[i];
                // After a split, the next attack the Assassin declares is at its second target.
                if (e is TimeSplit split && result.Log.Skip(i + 1).OfType<MeleeAttackDeclared>().FirstOrDefault(m => m.Attacker == split.Model) is { } next
                    && next.Target == split.Target)
                {
                    seen.Add("SecondFight");
                }
                seen.Add(e is SelfActionDeclared declared ? $"{declared.Action}" : e.GetType().Name);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        string[] expected = ["PuppetMoved", "RallyMoved", "TimeSplit", "TimeSlipped", "HitTakenByGuard", "BlessingsSpent", "MineExploded",
            "Ram", "SetMine", "Defuse", "Hide", "SecondFight"];
        Assert.Empty(expected.Where(e => !seen.Contains(e)));
    }

    private static ModelProfile Mix(ModelProfile p, int n)
    {
        var keywords = p.Traits | ModelTraits.Pilgrim | ModelTraits.Cult;
        return (n % 6) switch
        {
            0 => p with { PuppetMaster = true, Guards = true, Traits = keywords },
            1 => p with { Loudspeakers = true, Absorbs = true, Traits = keywords },
            2 => p with { TemporalAssassin = true, TimeSlip = true, Traits = keywords },
            3 => p with { SetsMines = true, Defuses = true, BatteringRam = true, Traits = keywords },
            4 => p with { FlyLord = true, ParasiteHost = true, GreedyHearts = true, Valuable = true, Traits = keywords },
            _ => p with { Hides = true, Valuable = true, PathOfRighteousness = true, Traits = keywords },
        };
    }
}
