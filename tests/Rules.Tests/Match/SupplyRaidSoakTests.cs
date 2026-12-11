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
                // Both seats get extra models (copies of their first) in varying numbers, so the sizes differ (or tie) and
                // both the attacker and the defender hold some back as reinforcements.
                var result = Sim.Runner.Run(seed, warbands, setupOf: models =>
                {
                    var list = models.ToList();
                    var oneExtra = seed % 4;
                    var twoExtra = (seed / 4) % 4 + (seed % 3 == 0 ? 3 : 0);
                    var firstOne = list.First(m => m.Seat == Seat.One);
                    var firstTwo = list.First(m => m.Seat == Seat.Two);
                    for (var i = 0; i < oneExtra * 2; i++)
                    {
                        list.Add(new SetupModel(new ModelId($"x{i + 1}"), Seat.One, firstOne.Profile));
                    }
                    for (var i = 0; i < twoExtra; i++)
                    {
                        list.Add(new SetupModel(new ModelId($"y{i + 1}"), Seat.Two, firstTwo.Profile));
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
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(3)));
        output.WriteLine($"reinforcements {reinforced}, caches destroyed {destroyed}, scored {scored}, deeds {deeds}");
        Assert.True(reinforced > 0, "No reinforcement came in.");
        Assert.True(destroyed > 0, "No cache was destroyed.");
    }
}
