using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U169: Scenario IX, Fields of Glory (1.0.2 pp. 185-186): no Objectives, four Turns, Victory Points from its Glorious
// Deeds only (Elite Hunter, No Escape, Personal Revenge, Reaper, The Real Killer, Trench Raider).
public class FieldsOfGloryTests
{
    // A 36" table, zones 6" deep west and east; a 6" trench section just in front of the east zone, rough ground at
    // (14, 28) and a wall between (8, 8) and (8, 12).
    private static Scenario Fields() => new(Field("36", [
        new TerrainBlock("trench-e", F("23", "2", "25", "8"), TerrainProfile.Low) { Depth = L("1") },
        new TerrainBlock("rough", F("13", "27", "16", "30"), TerrainProfile.Low, TerrainKind.Difficult),
        new TerrainBlock("wall", F("8", "0", "9", "14"), TerrainProfile.Wall),
    ], [new DeploymentZone("west", F("0", "0", "6", "36")), new DeploymentZone("east", F("30", "0", "36", "36"))]), []);

    private static BoardPlay Play(Func<ModelId, ModelProfile>? profiles = null)
    {
        var play = new BoardPlay(3, profiles, FieldsOfGlory.TurnLimit, Fields(), FieldsOfGlory.ScenarioId).ToActivation();
        play.Put(A(1), "4", "18").Put(A(2), "2", "30").Put(A(3), "2", "34").Put(B(1), "14.001", "18").Put(B(2), "34", "30").Put(B(3), "34", "34");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    public void TheScenarioHasItsDeedsAndPoints()
    {
        var setup = new BoardPlay(1, null, FieldsOfGlory.TurnLimit, Fields(), FieldsOfGlory.ScenarioId).Setup;
        Assert.Equal([GloriousDeed.DeathFromAbove, GloriousDeed.EliteHunter, GloriousDeed.NoEscape, GloriousDeed.PersonalRevenge, GloriousDeed.Reaper, GloriousDeed.RiskItAll, GloriousDeed.TheRealKiller, GloriousDeed.TrenchRaider],
            Deeds.For(setup).ToArray());
        Assert.Equal(2, Deeds.PointsFor(GloriousDeed.EliteHunter));
        Assert.Equal(2, Deeds.PointsFor(GloriousDeed.PersonalRevenge));
        Assert.Equal(3, Deeds.PointsFor(GloriousDeed.TrenchRaider));
        Assert.Equal(1, Deeds.PointsFor(GloriousDeed.Reaper));
        Assert.Equal(1, Deeds.PointsFor(GloriousDeed.Bloodletting));
        Assert.Equal(4, FieldsOfGlory.TurnLimit);
        Assert.Contains(FieldsOfGlory.ScenarioId, CampaignTables.Built);
        Assert.NotNull(ScenarioRules.Of(setup));
    }

    [Fact]
    public void AThirdTakedownIsReaper()
    {
        var play = Play();
        play.State = play.State with { Deeds = play.State.Deeds with { Takedowns = [new Takedown(A(1), B(2)), new Takedown(A(1), B(3))] } };
        var result = play.Do(new Shoot(Seat.One, A(1), B(1)), 6, 5, 4, 5, 4);
        Assert.Contains(new GloriousDeedCompleted(Seat.One, GloriousDeed.Reaper, A(1)), result.Events);
        Assert.Equal(1, play.State.One.VictoryPoints);
    }

    [Fact]
    public void ASecondEliteTakedownIsEliteHunterWorthTwo()
    {
        var play = Play(id => id.Value[0] == 'B' ? Rifleman with { Traits = Rifleman.Traits | ModelTraits.Elite } : Rifleman);
        play.State = play.State with { Deeds = play.State.Deeds with { Takedowns = [new Takedown(A(1), B(2))] } };
        var result = play.Do(new Shoot(Seat.One, A(1), B(1)), 6, 5, 4, 5, 4);
        Assert.Contains(new GloriousDeedCompleted(Seat.One, GloriousDeed.EliteHunter, A(1)), result.Events);
        Assert.DoesNotContain(result.Events, e => e is GloriousDeedCompleted { Deed: GloriousDeed.Reaper });
        Assert.Equal(2, play.State.One.VictoryPoints);
    }

    [Fact]
    public void PlainTakedownsAreNoEliteHunter()
    {
        var play = Play();
        play.State = play.State with { Deeds = play.State.Deeds with { Takedowns = [new Takedown(A(1), B(2))] } };
        var result = play.Do(new Shoot(Seat.One, A(1), B(1)), 6, 5, 4, 5, 4);
        Assert.DoesNotContain(result.Events, e => e is GloriousDeedCompleted);
        Assert.Equal([new Takedown(A(1), B(2)), new Takedown(A(1), B(1))], play.State.Deeds.Takedowns.ToArray());
    }

    [Fact]
    public void ATakedownOnRoughGroundIsTheRealKiller()
    {
        var play = Play();
        play.Put(B(1), "14", "28.5");
        play.Put(A(1), "3.999", "28.5"); // just over 10": Long Range, as in the other tests
        var result = play.Do(new Shoot(Seat.One, A(1), B(1)), 6, 5, 4, 5, 4);
        Assert.Contains(new GloriousDeedCompleted(Seat.One, GloriousDeed.TheRealKiller, A(1)), result.Events);
    }

    [Fact]
    public void AnActivationEndingWithTheTrenchHeldIsTrenchRaiderWorthThree()
    {
        var play = Play();
        play.Put(A(1), "24", "5");
        var result = play.Do(new EndActivation(Seat.One));
        Assert.Contains(new GloriousDeedCompleted(Seat.One, GloriousDeed.TrenchRaider, null), result.Events);
        Assert.Equal(3, play.State.One.VictoryPoints);
    }

    [Fact]
    public void TheRaidIsNearTheEnemysOwnZone()
    {
        // Had the roll-off given Seat One the east zone, the trench by it is its own side's: no raid there.
        var play = Play();
        play.State = play.State with { One = play.State.One with { ZoneId = "east" }, Two = play.State.Two with { ZoneId = "west" } };
        play.Put(A(1), "24", "5");
        var result = play.Do(new EndActivation(Seat.One));
        Assert.DoesNotContain(result.Events, e => e is GloriousDeedCompleted { Deed: GloriousDeed.TrenchRaider });
    }

    [Fact]
    public void AnEnemyWithinAnInchOfTheTrenchStopsTheRaid()
    {
        var play = Play();
        play.Put(A(1), "24", "5").Put(B(2), "26.5", "5");
        var result = play.Do(new EndActivation(Seat.One));
        Assert.DoesNotContain(result.Events, e => e is GloriousDeedCompleted);
    }

    [Fact]
    public void TwoPassedRiskyRollsInAnActivationAreRiskItAllWorthTwo()
    {
        var play = Play();
        var passed = new Rules.Core.Dice.SuccessRollResult(new Rules.Core.Dice.RollRecord([4, 3], [4, 3]), 0, risky: true);
        var failed = new Rules.Core.Dice.SuccessRollResult(new Rules.Core.Dice.RollRecord([1, 2], [1, 2]), 0, risky: true);
        var plain = new Rules.Core.Dice.SuccessRollResult(new Rules.Core.Dice.RollRecord([4, 3], [4, 3]), 0, risky: false);
        var state = play.State;
        state = Deeds.Track(state, new DashRolled(A(1), passed), state);
        Assert.Equal(1, state.Deeds.RiskyPassed);
        state = Deeds.Track(state, new RangedSuccessRolled(A(1), B(1), plain), state);
        state = Deeds.Track(state, new SideClimbRolled(A(1), failed), state);
        // Another model's roll (a free strike) is not the active model's.
        state = Deeds.Track(state, new MeleeSuccessRolled(B(1), A(1), passed), state);
        Assert.Equal(1, state.Deeds.RiskyPassed);
        Assert.Empty(state.Deeds.Owed);
        state = Deeds.Track(state, new SelfActionRolled(A(1), SelfActionKind.Aim, passed), state);
        Assert.Equal([new CompletedDeed(GloriousDeed.RiskItAll, Seat.One, A(1))], state.Deeds.Owed.ToArray());
        Assert.Equal(2, Deeds.PointsFor(GloriousDeed.RiskItAll));
    }

    [Fact]
    public void EnemiesBehindTheWallAreUnseenAtTheStart()
    {
        var play = Play();
        play.Put(B(1), "12", "6");
        var unseen = Deeds.UnseenAtStart(play.State, A(1));
        Assert.DoesNotContain(B(2), unseen);
        play.Put(A(1), "4", "6");
        Assert.Contains(B(1), Deeds.UnseenAtStart(play.State, A(1)));
    }
}

// U169: whole bot matches of Fields of Glory on its own map, checked by the Runner's rules, invariants and replay.
public class FieldsOfGlorySoakTests
{
    [Fact]
    public void BotMatchesOnTheFieldsOfGloryMapEnd()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.FieldsOfGloryMap + ".json"));
        var failures = new List<string>();
        var deeds = new HashSet<GloriousDeed>();
        foreach (var path in new[] { Sim.Content.MeleePath(), Sim.Content.DefaultPath() })
        {
            var warbands = Sim.Content.Load(path);
            for (var seed = 1; seed <= 20; seed++)
            {
                var result = Sim.Runner.Run(seed, warbands, setupOf: models => FieldsOfGlory.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
                if (!result.Terminal)
                {
                    failures.Add(result.Describe());
                }
                Assert.DoesNotContain(result.Log, e => e is ObjectivesScored or TrenchesScored);
                deeds.UnionWith(result.Log.OfType<GloriousDeedCompleted>().Select(d => d.Deed));
            }
        }
        Assert.Empty(failures);
        Assert.Subset(Deeds.For(new BoardPlay(1, null, FieldsOfGlory.TurnLimit, null, FieldsOfGlory.ScenarioId).Setup).ToHashSet(), deeds);
        Assert.NotEmpty(deeds);
    }
}
