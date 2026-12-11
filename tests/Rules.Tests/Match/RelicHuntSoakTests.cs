using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Xunit.Abstractions;

namespace Rules.Tests.Match;

// U177: bot matches on the Relic Hunt map. Each match ends; deployment stops at the cap (a large base counting 2) and
// the rest come in as reinforcements; every Turn's claims score once, as the rules say; no Morale Check is taken; every
// Victory Point comes from a claim or a deed.
public class RelicHuntSoakTests(ITestOutputHelper output)
{
    [Fact]
    public void BotMatchesOnTheRelicHuntMapEndAndScoreAsTheRulesSay()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.RelicHuntMap + ".json"));
        var failures = new List<string>();
        int reinforced = 0, claims = 0, deeds = 0;
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                // Extra models (copies of each seat's first) so most matches hold some back as reinforcements.
                var result = Sim.Runner.Run(seed, warbands, setupOf: models =>
                {
                    var list = models.ToList();
                    foreach (var seat in new[] { Seat.One, Seat.Two })
                    {
                        var first = list.First(m => m.Seat == seat);
                        var extra = seat == Seat.One ? seed % 5 : (seed / 3) % 5;
                        for (var i = 0; i < extra; i++)
                        {
                            list.Add(new SetupModel(new ModelId($"{(seat == Seat.One ? "x" : "y")}{i + 1}"), seat, first.Profile));
                        }
                    }
                    return RelicHunt.Definition.Setup(map.ToScenario(), map.ArchetypeKind, list);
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
                    switch (e)
                    {
                        case RelicsScored r:
                            Assert.Equal(RelicHunt.PointsFor(before, Seat.One), r.One);
                            Assert.Equal(RelicHunt.PointsFor(before, Seat.Two), r.Two);
                            points[0] += r.One;
                            points[1] += r.Two;
                            break;
                        case GloriousDeedCompleted d:
                            points[(int)d.Seat] += Deeds.PointsFor(d.Deed);
                            deeds++;
                            break;
                        case ReinforcementPlaced:
                            reinforced++;
                            break;
                        case SelfActionRolled { Action: SelfActionKind.ClaimRelic, Succeeded: true }:
                            claims++;
                            break;
                        case ModelDeployed:
                            foreach (var seat in new[] { Seat.One, Seat.Two })
                            {
                                Assert.True(Reinforcements.Used(state, seat) <= RelicHunt.DeployCap);
                            }
                            break;
                    }
                }
                Assert.DoesNotContain(result.Log, e => e is MoraleCheckRolled);
                Assert.True(result.Log.OfType<RelicsScored>().Select(r => r.Turn).Distinct().Count() == result.Log.OfType<RelicsScored>().Count());
                Assert.Equal(points[0], state.One.VictoryPoints);
                Assert.Equal(points[1], state.Two.VictoryPoints);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(3)));
        output.WriteLine($"reinforcements {reinforced}, claims {claims}, deeds {deeds}");
        Assert.True(reinforced > 0, "No reinforcement came in.");
        Assert.True(claims > 0, "No Reliquary was claimed.");
    }
}
