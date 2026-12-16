using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Xunit.Abstractions;

namespace Rules.Tests.Match;

// U178: bot matches on the Hunt for Heroes map, each side's first two models made ELITE. Each match ends; both seats name
// their picks before Turn 1; every Turn after the first rolls once for an Unforeseen Event; every Turn's Objectives score
// once as the rules say; the picks are revealed once and score as the rules say; every Victory Point comes from the
// Objectives, the picks or a deed; and each seat's view, with the other seat's picks hidden, hashes like the full state.
public class HuntForHeroesSoakTests(ITestOutputHelper output)
{
    private static GameEvent ViewFor(Seat seat, GameEvent e) => e switch
    {
        MarkChosen m when m.Seat != seat => m.Secret(),
        AssetChosen a when a.Seat != seat => a.Secret(),
        _ => e,
    };

    [Fact]
    public void BotMatchesOnTheHuntForHeroesMapEndAndScoreAsTheRulesSay()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.HuntForHeroesMap + ".json"));
        var failures = new List<string>();
        int marks = 0, events = 0, fog = 0, mud = 0, deeds = 0, marksOut = 0, craters = 0, pitFalls = 0, climbsOut = 0;
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models =>
                {
                    var list = models.ToList();
                    foreach (var seat in new[] { Seat.One, Seat.Two })
                    {
                        foreach (var m in list.Where(m => m.Seat == seat).Take(2).ToList())
                        {
                            list[list.IndexOf(m)] = m with { Profile = m.Profile! with { Traits = m.Profile!.Traits | ModelTraits.Elite } };
                        }
                    }
                    return HuntForHeroes.Definition.Setup(map.ToScenario(), map.ArchetypeKind, list);
                });
                if (!result.Terminal)
                {
                    failures.Add(result.Describe());
                    continue;
                }
                var state = MatchState.None;
                var views = new[] { MatchState.None, MatchState.None };
                var points = new int[2];
                foreach (var e in result.Log)
                {
                    var before = state;
                    state = Reducer.Apply(state, e);
                    for (var v = 0; v < 2; v++)
                    {
                        views[v] = Reducer.Apply(views[v], ViewFor((Seat)v, e));
                        Assert.Equal(StateHash.Compute(state), StateHash.Compute(views[v]));
                    }
                    switch (e)
                    {
                        case HeroesScored h:
                            Assert.Equal(HuntForHeroes.TurnPoints(before, Seat.One), h.One);
                            Assert.Equal(HuntForHeroes.TurnPoints(before, Seat.Two), h.Two);
                            points[0] += h.One;
                            points[1] += h.Two;
                            break;
                        case MarksScored m:
                            Assert.Equal(HuntForHeroes.EndPoints(before, m.OneMarks, m.OneAsset), m.OnePoints);
                            Assert.Equal(HuntForHeroes.EndPoints(before, m.TwoMarks, m.TwoAsset), m.TwoPoints);
                            Assert.Equal(HuntForHeroes.MarksOf(before.One).ToArray(), m.OneMarks.ToArray());
                            Assert.Equal(before.Two.Asset, m.TwoAsset);
                            points[0] += m.OnePoints;
                            points[1] += m.TwoPoints;
                            marksOut += m.OneMarks.Concat(m.TwoMarks).Count(id => before.FindModel(id)!.Status == ModelStatus.OutOfAction);
                            break;
                        case GloriousDeedCompleted d:
                            points[(int)d.Seat] += Deeds.PointsFor(d.Deed);
                            deeds++;
                            break;
                        case MarkChosen:
                            marks++;
                            break;
                        // U191: Deep Craters placed, models falling into the pits and climbing out.
                        case CraterPlaced { At: not null }:
                            craters++;
                            break;
                        case ModelFell f when f.Tower.StartsWith("crater-", StringComparison.Ordinal):
                            pitFalls++;
                            break;
                        case SideClimbDeclared c when before.FindModel(c.Model)?.Position is { } climbFrom && Rules.Core.Geometry.Pits.At(Board.ScenarioOf(before)!.Battlefield, climbFrom) is not null:
                            climbsOut++;
                            break;
                        case UnforeseenRolled u:
                            events++;
                            fog += u.Event == UnforeseenEvent.RisingFog ? 1 : 0;
                            mud += u.Event == UnforeseenEvent.RainMudAndGuts ? 1 : 0;
                            break;
                        case TurnStarted { Turn: 1 }:
                            Assert.True(before.One.HuntPicked && before.Two.HuntPicked);
                            break;
                    }
                }
                var rolls = result.Log.OfType<UnforeseenRolled>().Select(u => u.Turn).ToList();
                Assert.Equal(rolls.Distinct().Count(), rolls.Count);
                Assert.DoesNotContain(1, rolls);
                Assert.True(result.Log.OfType<MarksScored>().Count() <= 1);
                Assert.Equal(points[0], state.One.VictoryPoints);
                Assert.Equal(points[1], state.Two.VictoryPoints);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(3)));
        output.WriteLine($"marks {marks}, marks out {marksOut}, unforeseen rolls {events} (fog {fog}, mud {mud}), deeds {deeds}, craters {craters}, pit falls {pitFalls}, climbs out {climbsOut}");
        Assert.True(craters > 0, "No Deep Craters came up.");
        Assert.True(marks > 0, "No Mark was named.");
        Assert.True(fog > 0 && mud > 0, "Fog or mud never came up.");
    }
}
