using Rules.Core;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Xunit.Abstractions;

namespace Rules.Tests.Match;

// U179: bot matches on the Don't Breathe map, with extra models on both sides so the sizes differ (or tie) and both hold
// some back. Each match ends; the bigger warband attacks; 12 Gas Mine Markers are laid with 4 duds; deployment stops at
// the caps; every Gas Cloud places a BLOOD MARKER on each model within 6" of it; the Bunkers score once at the end; every
// Victory Point comes from the trenches, the Bunkers or a deed.
public class DontBreatheSoakTests(ITestOutputHelper output)
{
    [Fact]
    public void BotMatchesOnTheDontBreatheMapEndAndScoreAsTheRulesSay()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.DontBreatheMap + ".json"));
        var failures = new List<string>();
        int shots = 0, ignited = 0, clouds = 0, breaths = 0, reinforced = 0, bunkerPoints = 0, scored = 0, explosions = 0, blasted = 0, placed = 0, demolished = 0;
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models =>
                {
                    var list = models.ToList();
                    var firstOne = list.First(m => m.Seat == Seat.One);
                    var firstTwo = list.First(m => m.Seat == Seat.Two);
                    for (var i = 0; i < seed % 4 * 2; i++)
                    {
                        // Every other extra model is ELITE, so the attacker has Demo Charges.
                        // The others carry a BLAST 2 gun or a FIRE gun, to set Gas Clouds off (a blast catches them, FIRE
                        // shoots at them).
                        list.Add(new SetupModel(new ModelId($"x{i + 1}"), Seat.One, i % 2 == 0 ? firstOne.Profile! with { Traits = firstOne.Profile.Traits | ModelTraits.Elite }
                            : i % 4 == 1 ? firstOne.Profile! with { RangedWeaponBlast = 2 } : firstOne.Profile! with { RangedWeaponKeywords = firstOne.Profile.RangedWeaponKeywords | WeaponKeywords.Fire }));
                    }
                    for (var i = 0; i < (seed / 4) % 4 + (seed % 3 == 0 ? 3 : 0); i++)
                    {
                        list.Add(new SetupModel(new ModelId($"y{i + 1}"), Seat.Two, i % 2 == 0 ? firstTwo.Profile! with { Traits = firstTwo.Profile.Traits | ModelTraits.Elite }
                            : i % 4 == 1 ? firstTwo.Profile! with { RangedWeaponBlast = 2 } : firstTwo.Profile! with { RangedWeaponKeywords = firstTwo.Profile.RangedWeaponKeywords | WeaponKeywords.Fire }));
                    }
                    return DontBreathe.Definition.Setup(map.ToScenario(), map.ArchetypeKind, list);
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
                        case AttackerChosen a:
                            var one = before.Models.Count(m => m.Seat == Seat.One);
                            var two = before.Models.Count(m => m.Seat == Seat.Two);
                            if (one != two)
                            {
                                Assert.Equal(one > two ? Seat.One : Seat.Two, a.Attacker);
                            }
                            break;
                        case MinesLaid laid:
                            Assert.Equal(12, laid.Markers.Length);
                            Assert.Equal(DontBreathe.Duds, laid.Duds.Length);
                            break;
                        case GasCloudRose g:
                            Assert.Equal(DontBreathe.InGas(before, g.At).ToArray(), g.Breathers.ToArray());
                            clouds++;
                            break;
                        case GasBreathed:
                            breaths++;
                            break;
                        case GasExploded x:
                            Assert.Equal(DontBreathe.InBlast(before, x.At).ToArray(), x.Hit.ToArray());
                            explosions++;
                            break;
                        case ExplosionInjury:
                            blasted++;
                            break;
                        case CloudShot c:
                            shots++;
                            ignited += c.Ignited ? 1 : 0;
                            break;
                        case DemoPlaced:
                            placed++;
                            break;
                        case DemoDetonated:
                            demolished++;
                            break;
                        case DemolitionsScored ds:
                            Assert.Equal(before.Attacker, ds.Seat);
                            points[(int)ds.Seat] += ds.Points;
                            break;
                        case ReinforcementPlaced:
                            reinforced++;
                            break;
                        case TrenchesScored t:
                            var attacking = (int)before.Attacker!.Value;
                            foreach (var r in t.Results)
                            {
                                points[attacking] += r.AttackerPoints;
                                points[1 - attacking] += r.DefenderPoints;
                            }
                            break;
                        case BunkersScored b:
                            Assert.Equal(DontBreathe.BunkerPointsNow(before), (b.One, b.Two));
                            points[0] += b.One;
                            points[1] += b.Two;
                            bunkerPoints += b.One + b.Two;
                            scored++;
                            break;
                        case GloriousDeedCompleted d:
                            points[(int)d.Seat] += Deeds.PointsFor(d.Deed);
                            break;
                    }
                }
                Assert.True(result.Log.OfType<BunkersScored>().Count() <= 1);
                Assert.Equal(points[0], state.One.VictoryPoints);
                Assert.Equal(points[1], state.Two.VictoryPoints);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(3)));
        output.WriteLine($"gas clouds {clouds}, breaths {breaths}, reinforcements {reinforced}, bunker scorings {scored} ({bunkerPoints} VP), "
            + $"explosions {explosions} ({blasted} Injury Rolls), demo charges placed {placed}, detonated {demolished}, FIRE shots at clouds {shots} ({ignited} ignited)");
        Assert.True(clouds > 0, "No Gas Cloud rose.");
        Assert.True(reinforced > 0, "No reinforcement came on.");
        Assert.True(scored > 0, "The Bunkers never scored.");
        Assert.True(explosions > 0, "No Gas Cloud exploded.");
        Assert.True(demolished > 0, "No Demo Charge went off.");
        Assert.True(ignited > 0, "No FIRE shot set a Gas Cloud off.");
    }
}
