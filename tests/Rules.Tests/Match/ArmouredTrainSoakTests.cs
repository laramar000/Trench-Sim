using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Sim;

namespace Rules.Tests.Match;

// Scenario V, Armoured Train (U193): bot matches on the train map.
public class ArmouredTrainSoakTests
{
    [Fact]
    public void BotMatchesOnTheTrainAllEnd()
    {
        var map = Sim.MapFiles.Load(Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), "armoured-train.json"));
        var failures = new List<string>();
        int unlocked = 0, taken = 0, drawn = 0, escaped = 0, pushed = 0, deeds = 0;
        foreach (var path in new[] { Sim.Content.DefaultPath(), Sim.Content.MeleePath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models => ArmouredTrain.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
                if (!result.Terminal)
                {
                    failures.Add(result.Describe());
                    continue;
                }
                unlocked += result.Log.OfType<CratesFound>().Count();
                taken += result.Log.OfType<CrateHandled>().Count(c => c.Kind == CrateKind.Carry);
                escaped += result.Log.OfType<CrateHandled>().Count(c => c.Kind == CrateKind.Escape);
                drawn += result.Log.OfType<SelfActionRolled>().Count(r => r.Action == SelfActionKind.DrawSupplies && r.Succeeded);
                pushed += result.Log.OfType<CannonPushed>().Count();
                deeds += result.Log.OfType<GloriousDeedCompleted>().Count();
            }
        }
        Assert.Empty(failures);
        Assert.True(unlocked > 0 && taken > 0 && drawn > 0 && escaped > 0, $"unlocked {unlocked}, taken {taken}, drawn {drawn}, escaped {escaped}, pushed {pushed}, deeds {deeds}");
    }
}
