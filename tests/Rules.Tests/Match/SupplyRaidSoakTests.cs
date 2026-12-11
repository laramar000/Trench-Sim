using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Xunit.Abstractions;

namespace Rules.Tests.Match;

// U176: bot matches on the Supply Raid map. Each match ends; six caches are set up; deployment stops at the caps and
// the rest come in as reinforcements; the caches score once at the end; every Victory Point comes from an enemy model
// taken Out of Action, the caches or a deed.
public class SupplyRaidSoakTests(ITestOutputHelper output)
{
    [Fact]
    public void BotMatchesOnTheSupplyRaidMapEndAndScoreAsTheRulesSay()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.SupplyRaidMap + ".json"));
        var failures = new List<string>();
        int reinforced = 0, destroyed = 0, scored = 0, deeds = 0;
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                // Seat One gets two extra models (copies of its first) so the warbands differ in size and some are held back.
                var result = Sim.Runner.Run(seed, warbands, setupOf: models =>
                {
                    var list = models.ToList();
                    if (seed % 2 == 0)
                    {
                        var first = list.First(m => m.Seat == Seat.One);
                        for (var i = 0; i < 4; i++)
                        {
                            list.Add(new SetupModel(new ModelId($"x{i + 1}"), Seat.One, first.Profile));
                        }
                    }
                    return SupplyRaid.Definition.Setup(map.ToScenario(), map.ArchetypeKind, list);
                });
                if (!result.Terminal)
                {
                    failures.Add(result.Describe());
                    continue;
                }
                var state = MatchState.None;
                var points = new int[2];
                foreach (var e in result.Log)
                {
                    var before = state;
                    state = Reducer.Apply(state, e);
                    foreach (var m in state.Models)
                    {
                        if (m.Status == ModelStatus.OutOfAction && before.FindModel(m.Id) is { Status: not ModelStatus.OutOfAction })
                        {
                            points[(int)m.Seat.Opponent()]++;
                        }
                    }
                    switch (e)
                    {
                        case CachesScored c:
                            points[(int)state.Raid!.Attacker] += c.AttackerPoints;
                            points[(int)state.Raid!.Defender] += c.DefenderPoints;
                            scored++;
                            break;
                        case GloriousDeedCompleted d:
                            points[(int)d.Seat] += Deeds.PointsFor(d.Deed);
                            deeds++;
                            break;
                        case ReinforcementPlaced:
                            reinforced++;
                            break;
                        case CacheAttacked { Destroyed: true }:
                            destroyed++;
                            break;
                    }
                }
                Assert.Equal(SupplyRaid.CacheCount, result.Log.OfType<CachePlaced>().Count());
                Assert.True(result.Log.OfType<CachesScored>().Count() <= 1);
                Assert.Equal(points[0], state.One.VictoryPoints);
                Assert.Equal(points[1], state.Two.VictoryPoints);
            }
        }
        Assert.Empty(failures);
        output.WriteLine($"reinforcements {reinforced}, caches destroyed {destroyed}, scored {scored}, deeds {deeds}");
        Assert.True(reinforced > 0, "No reinforcement came in.");
        Assert.True(destroyed > 0, "No cache was destroyed.");
    }
}
