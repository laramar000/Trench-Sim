using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Xunit.Abstractions;

namespace Rules.Tests.Match;

// U192: bot matches on the From Below map. Each ends; no pit ever gives more samples than it holds; every Victory
// Point comes from a secured sample or a deed; taking, securing and both pit hazards come up.
public class FromBelowSoakTests(ITestOutputHelper output)
{
    [Fact]
    public void BotMatchesOnTheFromBelowMapEndAndScoreAsTheRulesSay()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.FromBelowMap + ".json"));
        var failures = new List<string>();
        int taken = 0, secured = 0, reacted = 0, injured = 0, deeds = 0;
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models => FromBelow.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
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
                        case SamplesHandled { Kind: SampleKind.Take }:
                            taken++;
                            break;
                        case SamplesHandled { Kind: SampleKind.Secure } s:
                            secured++;
                            points[(int)before.FindModel(s.Model)!.Seat] += s.Count;
                            break;
                        case GloriousDeedCompleted d:
                            points[(int)d.Seat] += Deeds.PointsFor(d.Deed);
                            deeds++;
                            break;
                        case PitReacted:
                            reacted++;
                            break;
                        case PitInjured:
                            injured++;
                            break;
                    }
                    Assert.All(FromBelow.Pits(state), p => Assert.InRange(FromBelow.SamplesIn(state, p.Id), 0, FromBelow.SamplesPerPit));
                }
                Assert.Equal(points[0], state.One.VictoryPoints);
                Assert.Equal(points[1], state.Two.VictoryPoints);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(3)));
        output.WriteLine($"taken {taken}, secured {secured}, reacted {reacted}, injured {injured}, deeds {deeds}");
        Assert.True(taken > 0 && secured > 0 && reacted > 0 && injured > 0, $"taken {taken}, secured {secured}, reacted {reacted}, injured {injured}");
    }
}
