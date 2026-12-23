using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Sim;

namespace Rules.Tests.Match;

// Scenario VI, Dragon Hunt (U194): bot matches on its map.
public class DragonHuntSoakTests
{
    [Fact]
    public void BotMatchesWithTheDragonAllEnd()
    {
        var map = Sim.MapFiles.Load(Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), "dragon-hunt.json"));
        var failures = new List<string>();
        int arrived = 0, acted = 0, blows = 0, crushed = 0, attacks = 0, wounds = 0, holds = 0, falls = 0;
        foreach (var path in new[] { Sim.Content.DefaultPath(), Sim.Content.MeleePath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models => DragonHunt.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
                if (!result.Terminal)
                {
                    failures.Add(result.Describe());
                    continue;
                }
                arrived += result.Log.OfType<DragonArrived>().Count();
                acted += result.Log.OfType<DragonStirred>().Count();
                blows += result.Log.OfType<DragonStruck>().Count();
                crushed += result.Log.OfType<DragonMoved>().Sum(m => m.Crushed.Length);
                attacks += result.Log.OfType<DragonAttacked>().Count();
                holds += result.Log.OfType<LedgeRolled>().Count();
                falls += result.Log.OfType<ModelFell>().Count();
                wounds += result.Log.OfType<DragonAttacked>().Count(a => a.Injury is not null);
            }
        }
        Assert.Empty(failures);
        Assert.True(arrived > 0 && acted > 0 && blows > 0 && attacks > 0 && wounds > 0 && holds > 0 && falls > 0, $"arrived {arrived}, acted {acted}, blows {blows}, crushed {crushed}, attacks {attacks}, wounds {wounds}, holds {holds}, falls {falls}");
    }
}
