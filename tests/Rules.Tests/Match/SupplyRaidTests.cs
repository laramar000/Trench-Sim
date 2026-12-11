using System.Collections.Immutable;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;

namespace Rules.Tests.Match;

// U176: Scenario VII, Supply Raid (1.0.2 pp. 179-180).
public class SupplyRaidTests
{
    // A HEAVY gun and a Melee Weapon, so a test can attack caches both ways.
    private static readonly ModelProfile Raider = new ModelProfile(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) with { RangedWeaponKeywords = WeaponKeywords.Heavy };

    // Seat One has `one` models (A1..), seat Two `two` (B1..), on an open 36" table with the usual zones and, if given,
    // an Impassable block.
    private static BoardPlay Play(int one, int two, params TerrainBlock[] terrain) => Play(one, two, Raider, terrain);

    private static BoardPlay Play(int one, int two, ModelProfile profile, params TerrainBlock[] terrain)
    {
        var zones = new[] { new DeploymentZone("west", F("0", "0", "6", "36")), new DeploymentZone("east", F("30", "0", "36", "36")) };
        var scenario = new Scenario(Field("36", terrain, zones), []);
        var models = Enumerable.Range(1, one).Select(i => new SetupModel(new ModelId($"A{i}"), Seat.One, profile))
            .Concat(Enumerable.Range(1, two).Select(i => new SetupModel(new ModelId($"B{i}"), Seat.Two, profile)));
        var setup = SupplyRaid.Definition.Setup(scenario, null, models);
        return new BoardPlay(setup);
    }

    private static readonly Point2[] Caches = [P("20", "8"), P("20", "15"), P("20", "22"), P("27", "8"), P("27", "15"), P("27", "22")];

    // Zones (One takes the west), roles, the six caches, the attacker's D3 = die.
    private static void ToDeployment(BoardPlay play, int die)
    {
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West));
        for (var i = 0; i < Caches.Length; i++)
        {
            var seat = play.State.Pending!.Seat;
            play.Do(new PlaceCache(seat, Caches[i]), i == Caches.Length - 1 ? [die] : []);
        }
    }

    // Deploys every model that may be set up: seat One at x 2, seat Two at x 34, rows 3" apart. The last placement
    // passes `last` as its dice (the Turn 1 reinforcement roll-off and D3).
    private static void Deploy(BoardPlay play, params int[] last)
    {
        while (play.State.Phase == Phase.Deployment)
        {
            var seat = TurnRules.NextDeployer(play.State)!.Value;
            var model = play.State.Models.First(m => m.Seat == seat && !m.Deployed);
            var index = int.Parse(model.Id.Value[1..]);
            var done = TurnRules.DeploymentDone(play.State with { Models = play.State.Models.Select(m => m.Id == model.Id ? m with { Deployed = true } : m).ToImmutableArray() });
            play.Do(new PlaceModel(seat, model.Id, P(seat == Seat.One ? "2" : "34", (3 * index).ToString())), done ? last : []);
        }
    }

    [Fact]
    public void TheScenarioIsBuiltWithItsCardAndDeeds()
    {
        var play = Play(1, 1);
        Assert.Contains(SupplyRaid.ScenarioId, CampaignTables.Built);
        Assert.Equal([GloriousDeed.DaringRaid, GloriousDeed.HoldYourGround, GloriousDeed.Rampage, GloriousDeed.SaveTheSupplies, GloriousDeed.StopThem], Deeds.For(play.Setup).ToArray());
        Assert.Equal(SupplyRaid.ScenarioId, ScenarioRules.Of(play.Setup)!.Id);
        Assert.Equal(4, SupplyRaid.TurnLimit);
    }

    [Fact]
    public void TheWarbandWithMoreModelsAttacksAndTheDefenderPlacesTheFirstCache()
    {
        var play = Play(3, 2);
        play.Do(new StartMatch(), 1, 6);
        play.Do(new ChooseDeploymentZone(Seat.Two, ClaimNoMansLand.West));
        Assert.Equal(Seat.One, play.State.Raid!.Attacker);
        Assert.Equal(new PendingDecision(DecisionKind.PlaceCache, Seat.Two), play.State.Pending);
    }

    [Fact]
    public void EqualWarbandsRollOffAndTheWinnerChoosesTheAttacker()
    {
        var play = Play(2, 2);
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West), 2, 5);
        Assert.Equal(new PendingDecision(DecisionKind.ChooseAttacker, Seat.Two), play.State.Pending);
        play.Do(new ChooseAttacker(Seat.Two, Seat.Two));
        Assert.Equal(Seat.Two, play.State.Raid!.Attacker);
        Assert.Equal(new PendingDecision(DecisionKind.PlaceCache, Seat.One), play.State.Pending);
    }

    [Fact]
    public void CachesKeepClearOfTheEdgeEachOtherImpassableTerrainAndTheAttackersZone()
    {
        var block = new TerrainBlock("block", F("24", "26", "26", "28"), TerrainProfile.Wall);
        var play = Play(2, 1, block);
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West));
        play.Refused(new PlaceCache(Seat.Two, P("20", "6")), ReasonCode.PlacementIllegal);   // 6" from the edge
        play.Refused(new PlaceCache(Seat.Two, P("18", "15")), ReasonCode.PlacementIllegal);  // 12" from the attacker's zone
        play.Refused(new PlaceCache(Seat.Two, P("25", "25")), ReasonCode.PlacementIllegal);  // 1" from the wall
        play.Do(new PlaceCache(Seat.Two, P("20", "15")));
        play.Refused(new PlaceCache(Seat.One, P("26", "15")), ReasonCode.PlacementIllegal);  // 6" from the first
        play.Do(new PlaceCache(Seat.One, P("26.001", "15")));
        Assert.Equal(["cache-1", "cache-2"], play.State.Raid!.Caches.Select(c => c.Id));
    }

    [Fact]
    public void DeploymentStopsAtTheCapsAndTheRestComeInAsReinforcements()
    {
        var play = Play(9, 8);
        ToDeployment(play, 1); // D3 = 1: the attacker sets up 7 of 9, the defender 6 of 8
        Assert.Equal(1, play.State.Raid!.AttackerExtra);
        Deploy(play, 6, 1, 6); // Turn 1: seat One wins the reinforcements roll-off, D3 = 3
        Assert.Equal(7, play.State.Models.Count(m => m.Seat == Seat.One && m.Deployed));
        Assert.Equal(6, play.State.Models.Count(m => m.Seat == Seat.Two && m.Deployed));
        Assert.Equal(new ReinforcementWave(3, Seat.One), play.State.Reinforcing.Wave);
        Assert.Equal(new PendingDecision(DecisionKind.Reinforce, Seat.One), play.State.Pending);

        // Touching the edge, wholly in the zone, more than 8" from every enemy.
        play.Refused(new Reinforce(Seat.One, new ModelId("A8"), P("2", "34")), ReasonCode.PlacementIllegal);
        play.Do(new Reinforce(Seat.One, new ModelId("A8"), P("0.5", "34")));
        play.Do(new Reinforce(Seat.Two, new ModelId("B7"), P("35.5", "34")));
        play.Do(new Reinforce(Seat.One, new ModelId("A9"), P("0.5", "35.5")));
        // Seat One has run out; seat Two goes on to the limit.
        play.Do(new Reinforce(Seat.Two, new ModelId("B8"), P("35.5", "35.5")));
        Assert.Contains(play.Log, e => e is ReinforcementsDone { Turn: 1 });
        Assert.Null(play.State.Reinforcing.Wave);
        Assert.Equal(Phase.Initiative, play.State.Phase);
        Assert.True(play.State.Models.All(m => m.Deployed));
    }

    [Fact]
    public void AReinforcementCannotComeWithin8InchesOfAnEnemy()
    {
        var play = Play(8, 7);
        ToDeployment(play, 1);
        Deploy(play, 6, 1, 1);
        play.State = play.State with { Models = play.State.Models.Select(m => m.Id.Value == "B1" ? m with { Position = P("8", "20") } : m).ToImmutableArray() };
        play.Refused(new Reinforce(Seat.One, new ModelId("A8"), P("0.5", "20")), ReasonCode.PlacementIllegal);
        play.Do(new Reinforce(Seat.One, new ModelId("A8"), P("0.5", "30")));
    }

    private static BoardPlay Activating(ModelProfile? profile = null)
    {
        var play = Play(2, 1, profile ?? Raider);
        ToDeployment(play, 1);
        Deploy(play); // nobody has reinforcements: no roll-off; Initiative goes to seat Two (fewer models)
        play.Do(new ChooseFirstActivation(Seat.Two, Seat.One));
        play.Do(new ActivateModel(Seat.One, new ModelId("A1")));
        return play;
    }

    [Fact]
    public void AMeleeAttackDestroysACacheWithin1InchOnASuccess()
    {
        var play = Activating(MeleePlay.Brawler).Put(new ModelId("A1"), "19.4", "8");
        play.Refused(new AttackCache(Seat.One, new ModelId("A1"), "cache-2", AttackKind.Melee), ReasonCode.NotACandidate);
        play.Do(new AttackCache(Seat.One, new ModelId("A1"), "cache-1", AttackKind.Melee), 4, 3);
        Assert.True(play.State.Raid!.Caches[0].Destroyed);
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.Fight));
        Assert.Contains(play.Log, e => e is GloriousDeedCompleted { Deed: GloriousDeed.DaringRaid, Seat: Seat.One });
        play.Refused(new AttackCache(Seat.One, new ModelId("A1"), "cache-1", AttackKind.Melee), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    public void OnlyAHeavyGunCanShootACacheAndAFailureLeavesIt()
    {
        var play = Activating().Put(new ModelId("A1"), "14", "8");
        play.Do(new AttackCache(Seat.One, new ModelId("A1"), "cache-1", AttackKind.Ranged), 1, 2);
        Assert.False(play.State.Raid!.Caches[0].Destroyed);
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.Shoot));
        play.Refused(new AttackCache(Seat.One, new ModelId("A1"), "cache-1", AttackKind.Ranged), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    public void AGunWithoutHeavyCannotShootACache()
    {
        var play = Activating(Raider with { RangedWeaponKeywords = WeaponKeywords.None }).Put(new ModelId("A1"), "10", "8");
        play.Refused(new AttackCache(Seat.One, new ModelId("A1"), "cache-1", AttackKind.Ranged), ReasonCode.NotACandidate);
    }

    [Fact]
    public void ASecondDestroyedCacheIsRampageAndTheCachesScoreAtTheEnd()
    {
        var play = Activating(MeleePlay.Brawler).Put(new ModelId("A1"), "20", "9.4");
        play.Do(new AttackCache(Seat.One, new ModelId("A1"), "cache-1", AttackKind.Melee), 4, 3);
        play.State = play.State with { Actions = ActionsTaken.None };
        play.Put(new ModelId("A1"), "20", "16.4");
        play.Do(new AttackCache(Seat.One, new ModelId("A1"), "cache-2", AttackKind.Melee), 4, 3);
        Assert.Contains(play.Log, e => e is GloriousDeedCompleted { Deed: GloriousDeed.Rampage, Seat: Seat.One });
        var raid = play.State.Raid!;
        Assert.Equal((2, 8), SupplyRaid.EndPoints(raid));
    }
}
