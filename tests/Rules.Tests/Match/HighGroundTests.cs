using System.Collections.Immutable;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U174: Scenario XI, The High Ground (1.0.2 pp. 192-194): five Objective towers, control by models on or within 1" (a
// warband with models on the tower beats one with none on it), a secret Top Priority Objective each, 1 VP for each enemy
// taken Out of Action by a Diving Charge's Melee Attack, and the deeds Death From Above, Down with You, King of the Hill.
public class HighGroundTests
{
    private static Scenario Map()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.HighGroundMap + ".json"));
        return map.ToScenario();
    }

    // Deploys A1.. west and B1.. east as ToActivation does, answers the two Top Priority picks, and starts Turn 1.
    internal static BoardPlay Started(Scenario scenario, string onePick = "obj-5", string twoPick = "obj-1", int perSide = 2, ModelProfile? profile = null)
    {
        var play = new BoardPlay(perSide, _ => profile ?? Rifleman, HighGround.TurnLimit, scenario, HighGround.ScenarioId);
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West), 5, 2);
        while (play.State.Models.Any(m => !m.Deployed))
        {
            var seat = play.State.DeploymentFirst == Seat.One
                ? (play.State.Models.Count(m => m.Seat == Seat.One && m.Deployed) <= play.State.Models.Count(m => m.Seat == Seat.Two && m.Deployed) ? Seat.One : Seat.Two)
                : (play.State.Models.Count(m => m.Seat == Seat.Two && m.Deployed) <= play.State.Models.Count(m => m.Seat == Seat.One && m.Deployed) ? Seat.Two : Seat.One);
            var next = play.State.Models.First(m => m.Seat == seat && !m.Deployed);
            var index = int.Parse(next.Id.Value[1..]);
            play.Do(new PlaceModel(seat, next.Id, P(seat == Seat.One ? "2" : "34", (3 + 8 * (index - 1)).ToString())));
        }
        Assert.Equal(new PendingDecision(DecisionKind.TopPriority, Seat.One), play.State.Pending);
        play.Do(new ChoosePriority(Seat.One, onePick));
        Assert.Equal(new PendingDecision(DecisionKind.TopPriority, Seat.Two), play.State.Pending);
        play.Do(new ChoosePriority(Seat.Two, twoPick), 6, 1);
        play.Do(new ChooseFirstActivation(Seat.One, Seat.One));
        return play;
    }

    [Fact]
    public void TheScenarioIsBuiltWithItsCardAndDeeds()
    {
        var play = new BoardPlay(1, null, HighGround.TurnLimit, Map(), HighGround.ScenarioId);
        Assert.Contains(HighGround.ScenarioId, CampaignTables.Built);
        Assert.Equal([GloriousDeed.BackToTheMud, GloriousDeed.DeathFromAbove, GloriousDeed.DownWithYou, GloriousDeed.KingOfTheHill], Deeds.For(play.Setup).AsEnumerable());
        var card = ScenarioRules.Of(play.Setup)!;
        Assert.Equal(HighGround.ScenarioId, card.Id);
        Assert.Equal(5, card.ObjectiveIds.Count);
        Assert.Equal(5, HighGround.TurnLimit);
        Assert.Contains(GloriousDeed.DeathFromAbove, Deeds.For(new BoardPlay(1, null, FieldsOfGlory.TurnLimit, null, FieldsOfGlory.ScenarioId).Setup));
    }

    [Fact]
    public void TheMapHasFiveTallObjectiveTowersWithTheCentreTallest()
    {
        var scenario = Map();
        var towers = scenario.ObjectiveIds.Select(id => scenario.Battlefield.Terrain.Single(t => t.Id == id)).ToList();
        Assert.All(towers, t => Assert.True(t.Climb!.Height >= L("6")));
        Assert.Equal(L("8"), towers.Single(t => t.Id == "obj-5").Climb!.Height);
        Assert.All(towers.Where(t => t.Id != "obj-5"), t => Assert.True(t.Climb!.Height < L("8")));
    }

    [Fact]
    [Trait("Rule", "The High Ground p. 193: after deployment each player secretly picks a Top Priority Objective")]
    public void EachPlayerPicksATopPriorityBeforeTheFirstTurn()
    {
        var play = Started(Map());
        Assert.Equal("obj-5", play.State.One.Priority);
        Assert.Equal("obj-1", play.State.Two.Priority);
        Assert.True(play.State.One.PriorityChosen && play.State.Two.PriorityChosen);
        Assert.Equal(1, play.State.Turn);
        // The other seat's copy of the pick names no Objective, and hashes the same.
        var secret = new PriorityChosen(Seat.Two, "obj-1").Secret();
        Assert.Null(secret.Objective);
    }

    [Fact]
    public void APickThatIsNotAnObjectiveIsRefused()
    {
        var play = new BoardPlay(1, null, HighGround.TurnLimit, Map(), HighGround.ScenarioId);
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West), 5, 2);
        play.Do(new PlaceModel(Seat.One, A(1), P("2", "3")));
        play.Do(new PlaceModel(Seat.Two, B(1), P("34", "3")));
        play.Refused(new ChoosePriority(Seat.One, "wall-1"), ReasonCode.InvalidChoice);
        play.Refused(new ChoosePriority(Seat.Two, "obj-1"), ReasonCode.NotYourTurn);
    }

    [Fact]
    [Trait("Rule", "The High Ground p. 193: models on the tower beat more models within 1\" of it")]
    public void AModelOnTheTowerBeatsMoreModelsBesideIt()
    {
        var play = Started(Map(), perSide: 3);
        // obj-1 is the tower at x 11-15, y 5-9, 6" tall.
        play.Put(A(1), "13", "7").Put(B(1), "16.2", "7").Put(B(2), "13", "10.2");
        Assert.Equal(Seat.One, Objectives.ControllerNow(play.State, "obj-1"));
        // With nobody on top, more models within 1" control it.
        play.Put(A(1), "2", "20");
        Assert.Equal(Seat.Two, Objectives.ControllerNow(play.State, "obj-1"));
        play.Put(A(1), "10.2", "7").Put(A(2), "13", "3.8");
        Assert.Null(Objectives.ControllerNow(play.State, "obj-1"));
        // Both on top: the counts decide again.
        play.Put(B(1), "14", "8");
        play.Put(A(1), "12", "6");
        Assert.Null(Objectives.ControllerNow(play.State, "obj-1"));
        play.Put(A(3), "10.2", "7");
        Assert.Equal(Seat.One, Objectives.ControllerNow(play.State, "obj-1"));
    }

    [Fact]
    public void TheTopPriorityPointsGoToWhoeverControlsEachPick()
    {
        var play = Started(Map());
        play.Put(A(1), "18", "18").Put(B(1), "13", "7");
        Assert.Equal((3, 3), HighGround.PriorityPoints(play.State, "obj-5", "obj-1"));
        Assert.Equal((6, 0), HighGround.PriorityPoints(play.State, "obj-5", "obj-5"));
        Assert.Equal((0, 0), HighGround.PriorityPoints(play.State, "obj-2", "obj-3"));
    }

    [Fact]
    [Trait("Rule", "The High Ground p. 193: an INFILTRATOR set up by its own rule may not be within 3\" of an Objective")]
    public void AnInfiltratorKeepsThreeInchesFromTheObjectives()
    {
        var scenario = Map();
        var profile = Rifleman with { Traits = Rifleman.Traits | ModelTraits.Infiltrator };
        var near = new ModelBody("a", P("8.5", "7"), profile.BaseRadius);
        var far = new ModelBody("a", P("7", "22"), profile.BaseRadius);
        Assert.False(Placement.CheckDeployment(scenario.Battlefield, near, [], ClaimNoMansLand.West, profile, scenario.ObjectiveIds).IsLegal);
        Assert.True(Placement.CheckDeployment(scenario.Battlefield, near, [], ClaimNoMansLand.West, profile).IsLegal);
        Assert.True(Placement.CheckDeployment(scenario.Battlefield, far, [], ClaimNoMansLand.West, profile, scenario.ObjectiveIds).IsLegal);
    }
}

// U174: Death From Above and the Diving Charge's Victory Point, on the tall test tower (FallScenario) in The High Ground.
public class HighGroundDiveTests
{
    [Fact]
    [Trait("Rule", "The High Ground p. 194: a Diving Charge's Melee Attack that takes an enemy Out of Action scores 1 VP and Death From Above")]
    public void ADivingChargeKillScoresAndCompletesDeathFromAbove()
    {
        var play = HighGroundTests.Started(FallScenario.WithTower("6"), profile: MeleePlay.Brawler);
        play.Put(A(1), "18", "7.4").Put(B(1), "18", "10.5");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1);
        play.Do(new DiveCharge(Seat.One), 4, 3);
        var fight = play.Do(new FightModel(Seat.One, A(1), B(1)), 5, 5, 4, 6, 6).Events;
        Assert.Equal(InjuryOutcome.OutOfAction, fight.OfType<InjuryRolled>().Single().Result);
        Assert.Equal(1 + Deeds.VictoryPoints, play.State.One.VictoryPoints);
        Assert.Contains(fight, e => e is GloriousDeedCompleted { Deed: GloriousDeed.DeathFromAbove });
    }
}

// U174: the deeds that need the towers, set up directly (the bots seldom climb).
public class HighGroundDeedTests
{
    internal static Scenario Map() => Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.HighGroundMap + ".json")).ToScenario();

    [Fact]
    [Trait("Rule", "The High Ground p. 194: King of the Hill: a model has been on all five Objectives")]
    public void AModelThatHasStoodOnAllFiveObjectivesIsKingOfTheHill()
    {
        var play = HighGroundTests.Started(Map());
        var summits = new[] { "obj-1", "obj-2", "obj-3", "obj-4" }.Select(o => $"A1>{o}").ToImmutableArray();
        play.State = play.State with { Deeds = play.State.Deeds with { Summits = summits } };
        play.Put(A(1), "17", "18");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Contains(play.Log, e => e is GloriousDeedCompleted { Deed: GloriousDeed.KingOfTheHill, Seat: Seat.One });
    }

    [Fact]
    public void FourObjectivesAreNotEnough()
    {
        var play = HighGroundTests.Started(Map());
        play.Put(A(1), "17", "18");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new MoveModel(Seat.One, A(1), Path(("18", "18"))));
        Assert.DoesNotContain(play.Log, e => e is GloriousDeedCompleted);
        Assert.Contains("A1>obj-5", play.State.Deeds.Summits);
    }

    [Fact]
    [Trait("Rule", "The High Ground p. 194: Down with You: from an Objective, shoot Out of Action an enemy on a different, higher one")]
    public void ShootingAnEnemyOffAHigherObjectiveIsDownWithYou()
    {
        var play = HighGroundTests.Started(Map());
        // A1 on obj-1 (6"), B1 on the central obj-5 (8").
        play.Put(A(1), "14.4", "8.4").Put(B(1), "16.6", "16.6");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 6, 6, 6, 6, 6).Events;
        Assert.Equal(InjuryOutcome.OutOfAction, events.OfType<InjuryRolled>().Single().Result);
        Assert.Contains(events, e => e is GloriousDeedCompleted { Deed: GloriousDeed.DownWithYou, Seat: Seat.One });
    }
}

public class HighGroundSoakTests
{
    // The bot (U174): on The High Ground it heads for the ladders three times in four, climbs a ladder as tall as its whole
    // move (stopping on the top), stays up while an enemy is within charge range and charges first from there, so the
    // towers, the Diving Charge and its Fall come up in bot matches (before: 40 activations of 4,552 ended on a tower in
    // 120 matches, and 1 dive).
    [Fact]
    public void BotsClimbTheTowersAndDiveFromThem()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.HighGroundMap + ".json"));
        int ends = 0, onTower = 0, towerCharges = 0, dives = 0;
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 30; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models => HighGround.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
                Assert.True(result.Terminal, result.Describe());
                var state = MatchState.None;
                foreach (var e in result.Log)
                {
                    var before = state;
                    state = Reducer.Apply(state, e);
                    if (e is ActivationEnded a && state.FindModel(a.Model)?.Position is { } p)
                    {
                        ends++;
                        onTower += Towers.TowerAt(state.Setup!.Scenario!.Battlefield, p) is null ? 0 : 1;
                    }
                    if (e is ChargeDeclared c && before.FindModel(c.Model)?.Position is { } q && Towers.TowerAt(before.Setup!.Scenario!.Battlefield, q) is not null)
                    {
                        towerCharges++;
                    }
                    dives += e is DiveDeclared ? 1 : 0;
                }
            }
        }
        Assert.True(onTower * 40 > ends, $"{onTower} of {ends} activations ended on a tower");
        Assert.True(towerCharges > 0, "No charge from a tower.");
        Assert.True(dives > 0, "No Diving Charge.");
    }

    // Bot matches on The High Ground map: each match ends; the picks are made and revealed once at the end of Turn 5;
    // every Victory Point comes from Objectives, deeds, the picks or Diving Charge kills.
    [Fact]
    public void BotMatchesOnTheHighGroundMapEndAndScoreAsTheRulesSay()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.HighGroundMap + ".json"));
        var failures = new List<string>();
        var revealed = 0;
        var objectivePoints = 0;
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models => HighGround.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
                if (!result.Terminal)
                {
                    failures.Add(result.Describe());
                    continue;
                }
                Assert.Equal(2, result.Log.OfType<PriorityChosen>().Count());
                var reveals = result.Log.OfType<PrioritiesScored>().ToList();
                Assert.True(reveals.Count <= 1);
                var state = MatchState.None;
                var points = new int[2];
                foreach (var e in result.Log)
                {
                    var before = state;
                    state = Reducer.Apply(state, e);
                    switch (e)
                    {
                        case ObjectivesScored o:
                            points[0] += o.Results.Where(r => r.Controller == Seat.One).Sum(r => r.Points);
                            points[1] += o.Results.Where(r => r.Controller == Seat.Two).Sum(r => r.Points);
                            objectivePoints += o.Results.Sum(r => r.Points);
                            break;
                        case GloriousDeedCompleted d:
                            points[(int)d.Seat] += Deeds.PointsFor(d.Deed);
                            break;
                        case PrioritiesScored p:
                            points[0] += p.OnePoints;
                            points[1] += p.TwoPoints;
                            Assert.Equal(5, before.Turn);
                            break;
                        case InjuryRolled x when before.InProgress is { DiveAttack: true } && state.FindModel(x.Target)!.Status == ModelStatus.OutOfAction
                            && before.FindModel(x.Target)!.Status != ModelStatus.OutOfAction:
                            points[(int)before.FindModel(x.Attacker)!.Seat]++;
                            break;
                    }
                }
                Assert.Equal(points[0], state.One.VictoryPoints);
                Assert.Equal(points[1], state.Two.VictoryPoints);
                if (result.Outcome!.Reason == OutcomeReason.VictoryPoints)
                {
                    Assert.Single(reveals);
                    revealed++;
                }
            }
        }
        Assert.Empty(failures);
        Assert.True(revealed > 0);
        Assert.True(objectivePoints > 0);
    }
}
