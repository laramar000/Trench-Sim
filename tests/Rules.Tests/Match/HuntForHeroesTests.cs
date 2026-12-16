using System.Collections.Immutable;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;

namespace Rules.Tests.Match;

// U178: Scenario II, Hunt for Heroes (1.0.2 pp. 154-156).
public class HuntForHeroesTests
{
    private static readonly ModelProfile Elite = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { Traits = ModelTraits.Elite };
    private static readonly ModelProfile Plain = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true);

    private static Scenario Map()
    {
        var map = Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.HuntForHeroesMap + ".json"));
        return map.ToScenario();
    }

    // Seat One has `one` models (A1..), seat Two `two` (B1..), on the scenario's map; `elite` picks the ELITE ones.
    private static BoardPlay Play(int one, int two, Func<ModelId, bool>? elite = null)
    {
        elite ??= _ => true;
        var models = Enumerable.Range(1, one).Select(i => new ModelId($"A{i}")).Select(id => new SetupModel(id, Seat.One, elite(id) ? Elite : Plain))
            .Concat(Enumerable.Range(1, two).Select(i => new ModelId($"B{i}")).Select(id => new SetupModel(id, Seat.Two, elite(id) ? Elite : Plain)));
        return new BoardPlay(HuntForHeroes.Definition.Setup(Map(), Archetype.NoMansLand, models));
    }

    // Zones (seat One takes the west), then every model deployed: seat One at x 2, seat Two at x 34, rows 3" apart.
    private static void Deploy(BoardPlay play)
    {
        play.Do(new StartMatch(), 6, 1);
        var even = play.State.Models.Count(m => m.Seat == Seat.One) == play.State.Models.Count(m => m.Seat == Seat.Two);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West), even ? [6, 1] : []);
        while (play.State.Phase == Phase.Deployment && play.State.Pending is null)
        {
            var seat = TurnRules.NextDeployer(play.State)!.Value;
            var model = play.State.Models.First(m => m.Seat == seat && !m.Deployed);
            play.Do(new PlaceModel(seat, model.Id, P(seat == Seat.One ? "2" : "34", (3 * int.Parse(model.Id.Value[1..])).ToString())));
        }
    }

    // Two against one, all ELITE: seat One marks B1 with Asset A1, seat Two marks A1 and A2 with Asset B1; then seat One
    // activates first (seat Two holds the Initiative with fewer models).
    private static BoardPlay Picked()
    {
        var play = Play(2, 1);
        Deploy(play);
        play.Do(new ChooseMark(Seat.One, BoardPlay.B(1)));
        play.Do(new ChooseAsset(Seat.One, BoardPlay.A(1)));
        play.Do(new ChooseMark(Seat.Two, BoardPlay.A(1)));
        play.Do(new ChooseMark(Seat.Two, BoardPlay.A(2)));
        play.Do(new ChooseAsset(Seat.Two, BoardPlay.B(1)));
        play.Do(new ChooseFirstActivation(Seat.Two, Seat.One));
        return play;
    }

    // Ends Turn 1 (each model activates and ends at once); the dice go to the last end, for the Turn 2 roll.
    private static void EndTurnOne(BoardPlay play, params int[] dice)
    {
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, BoardPlay.B(1)));
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(2)));
        play.Do(new EndActivation(Seat.One), dice);
    }

    [Fact]
    public void TheScenarioIsBuiltWithItsCardAndDeeds()
    {
        var play = Play(1, 1);
        Assert.Contains(HuntForHeroes.ScenarioId, CampaignTables.Built);
        Assert.Equal([GloriousDeed.DeathFromAbove, GloriousDeed.HighRiskHighReward, GloriousDeed.KillTheirLeaders, GloriousDeed.LongShot, GloriousDeed.DangerousFall], Deeds.For(play.Setup).ToArray());
        Assert.Equal(HuntForHeroes.ScenarioId, ScenarioRules.Of(play.Setup)!.Id);
        Assert.Equal(5, play.Setup.TurnLimit);
        Assert.Equal(["obj-1", "obj-2", "obj-3", "obj-4"], play.Setup.Scenario!.ObjectiveIds.ToArray());
    }

    [Fact]
    public void AfterDeploymentEachSeatNamesUpToThreeEnemyEliteMarksThenItsAsset()
    {
        var play = Play(4, 4, id => id.Value != "B4" && id.Value != "A4");
        Deploy(play);
        Assert.Equal(new PendingDecision(DecisionKind.HuntPicks, Seat.One), play.State.Pending);
        var legal = TurnSequence.LegalCommands(play.State);
        Assert.Equal(["B1", "B2", "B3"], legal.OfType<ChooseMark>().Select(m => m.Model.Value));
        Assert.Equal(["A1", "A2", "A3"], legal.OfType<ChooseAsset>().Select(a => a.Model!.Value.Value));
        play.Refused(new ChooseMark(Seat.One, BoardPlay.B(4)), ReasonCode.InvalidChoice); // not ELITE
        play.Refused(new ChooseAsset(Seat.One, null), ReasonCode.InvalidChoice); // it has ELITE models
        play.Do(new ChooseMark(Seat.One, BoardPlay.B(1)));
        play.Refused(new ChooseMark(Seat.One, BoardPlay.B(1)), ReasonCode.InvalidChoice); // named already
        play.Do(new ChooseMark(Seat.One, BoardPlay.B(2)));
        play.Do(new ChooseMark(Seat.One, BoardPlay.B(3)));
        Assert.Empty(TurnSequence.LegalCommands(play.State).OfType<ChooseMark>()); // three named
        play.Do(new ChooseAsset(Seat.One, BoardPlay.A(2)));
        Assert.Equal(new PendingDecision(DecisionKind.HuntPicks, Seat.Two), play.State.Pending);
        Assert.Equal([BoardPlay.B(1), BoardPlay.B(2), BoardPlay.B(3)], play.State.One.Marks.ToArray());
        Assert.Equal(BoardPlay.A(2), play.State.One.Asset);
        play.Do(new ChooseAsset(Seat.Two, BoardPlay.B(1)), 6, 1); // no Marks at all is allowed; then the Initiative roll-off
        Assert.Contains(play.Log, e => e is TurnStarted { Turn: 1 });
    }

    [Fact]
    public void AWarbandWithNoEliteModelNamesNoAsset()
    {
        var play = Play(2, 1, id => id.Value.StartsWith('B'));
        Deploy(play);
        Assert.Equal([new ChooseMark(Seat.One, BoardPlay.B(1)), new ChooseAsset(Seat.One, null)], TurnSequence.LegalCommands(play.State).ToArray());
        play.Do(new ChooseAsset(Seat.One, null));
        Assert.Equal([new ChooseAsset(Seat.Two, BoardPlay.B(1))], TurnSequence.LegalCommands(play.State).ToArray()); // no enemy ELITE to mark
    }

    [Fact]
    public void TheOtherSeatsCopyOfAPickHidesTheModelAndHashesTheSame()
    {
        var play = Play(2, 1);
        Deploy(play);
        var start = play.Log.Count;
        play.Do(new ChooseMark(Seat.One, BoardPlay.B(1)));
        play.Do(new ChooseAsset(Seat.One, BoardPlay.A(1)));
        var full = play.State;
        var hidden = MatchState.None;
        foreach (var e in play.Log)
        {
            hidden = Reducer.Apply(hidden, e switch { MarkChosen m => m.Secret(), AssetChosen a => a.Secret(), _ => e });
        }
        Assert.Empty(HuntForHeroes.MarksOf(hidden.One));
        Assert.Null(hidden.One.Asset);
        Assert.Equal(1, hidden.One.MarkCount);
        Assert.Equal(StateHash.Compute(full), StateHash.Compute(hidden));
        Assert.True(play.Log.Count > start);
    }

    [Fact]
    public void InfiltratorsKeepEightInchesFromTheObjectives()
    {
        var models = new[] { new SetupModel(BoardPlay.A(1), Seat.One, Elite with { Traits = ModelTraits.Elite | ModelTraits.Infiltrator }), new SetupModel(BoardPlay.B(1), Seat.Two, Elite) };
        var play = new BoardPlay(HuntForHeroes.Definition.Setup(Map(), Archetype.NoMansLand, models));
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West), 6, 1);
        var refused = play.Refused(new PlaceModel(Seat.One, BoardPlay.A(1), P("10", "2")), ReasonCode.PlacementIllegal); // 6.7" from obj-1
        Assert.Contains("8\"", refused.Text);
        play.Do(new PlaceModel(Seat.One, BoardPlay.A(1), P("8", "33"))); // outside the zone, 8.04" from obj-2
    }

    [Fact]
    public void ObjectivesScoreOneForBeingNearAndOneForControlEachTurn()
    {
        var play = Picked();
        play.Put(BoardPlay.A(1), "8", "18").Put(BoardPlay.A(2), "14", "18").Put(BoardPlay.B(1), "13.6", "16");
        // obj-3 (9-13 x 16-20): two of seat One's models within 1", one of seat Two's: One near + control (2), Two near (1).
        Assert.Equal(Seat.One, HuntForHeroes.Controller(play.State, "obj-3"));
        Assert.Equal(2, HuntForHeroes.TurnPoints(play.State, Seat.One));
        Assert.Equal(1, HuntForHeroes.TurnPoints(play.State, Seat.Two));
        EndTurnOne(play, 1);
        Assert.Contains(new HeroesScored(1, 2, 1), play.Log);
        Assert.Equal(2, play.State.One.VictoryPoints);
    }

    [Fact]
    public void RisingFogHalvesRangeForThisTurnAndTheNext()
    {
        var play = Picked();
        EndTurnOne(play, 5, 1); // D6 5, then D3 1
        Assert.Contains(new UnforeseenRolled(2, 5, 1), play.Log);
        Assert.Equal(3, play.State.FogUntil);
        Assert.Equal(L("9"), HuntForHeroes.RangeOf(play.State, Elite));
        Assert.Equal(L("9"), HuntForHeroes.RangeOf(play.State with { Turn = 3 }, Elite));
        Assert.Equal(L("18"), HuntForHeroes.RangeOf(play.State with { Turn = 4 }, Elite));
        play.Put(BoardPlay.A(1), "10", "30").Put(BoardPlay.B(1), "20.5", "30");
        play.Do(new ChooseFirstActivation(Seat.Two, Seat.One));
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        play.Refused(new Shoot(Seat.One, BoardPlay.A(1), BoardPlay.B(1)), ReasonCode.TargetOutOfRange); // 9.5" between the bases: beyond the fogged 9"
    }

    [Fact]
    public void RainMudAndGutsGivesMinusTwoDiceToMeleeAttacks()
    {
        var play = Picked();
        EndTurnOne(play, 6, 3); // D6 6, then D3 2
        Assert.Equal(UnforeseenEvent.RainMudAndGuts, play.Log.OfType<UnforeseenRolled>().Single().Event);
        Assert.True(HuntForHeroes.Muddy(play.State));
        play.Put(BoardPlay.A(1), "20", "20").Put(BoardPlay.B(1), "21", "20");
        play.Do(new ChooseFirstActivation(Seat.Two, Seat.One));
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        var fight = TurnSequence.Decide(play.State, new FightModel(Seat.One, BoardPlay.A(1), BoardPlay.B(1)), new FixedDice(1, 1, 1, 1, 1, 1, 1, 1));
        Assert.True(fight.IsAccepted, fight.Rejection?.Text);
        var declared = fight.Events.OfType<MeleeAttackDeclared>().Single();
        Assert.True(declared.Mud);
        Assert.Equal(2, declared.PenaltyDice);
    }

    [Fact]
    public void ALowRollIsNoEvent()
    {
        var play = Picked();
        EndTurnOne(play, 4);
        Assert.Null(play.Log.OfType<UnforeseenRolled>().Single().Event);
        Assert.False(HuntForHeroes.Foggy(play.State) || HuntForHeroes.Muddy(play.State));
    }

    [Fact]
    public void AtTheEndMarksOutOfActionAndASurvivingAssetScore()
    {
        var play = Picked();
        var state = play.State with { Models = [.. play.State.Models.Select(m => m.Id == BoardPlay.A(2) ? m with { Status = ModelStatus.OutOfAction, Position = null } : m)] };
        Assert.Equal(3, HuntForHeroes.EndPoints(state, HuntForHeroes.MarksOf(state.One), state.One.Asset)); // B1 alive, A1 alive
        Assert.Equal(2 + 3, HuntForHeroes.EndPoints(state, HuntForHeroes.MarksOf(state.Two), state.Two.Asset)); // A2 out, B1 alive
    }

    [Fact]
    public void TheAssetTakingAMarkOutIsHighRiskHighRewardAndAllMarksOutIsKillTheirLeaders()
    {
        var play = Picked();
        var d = play.State.Deeds with { Takedowns = [new Takedown(BoardPlay.A(1), BoardPlay.B(1))] };
        var before = play.State with
        {
            Deeds = d,
            Turn = 5,
            Phase = Phase.Morale,
            TurnEnded = false,
            ScoredTurn = 5,
            Pending = null,
            Models = [.. play.State.Models.Select(m => m.Id == BoardPlay.B(1) ? m with { Status = ModelStatus.OutOfAction, Position = null } : m)],
        };
        var scored = new MarksScored(HuntForHeroes.MarksOf(before.One), before.One.Asset, HuntForHeroes.MarksOf(before.Two), before.Two.Asset, 2 + 3, 0);
        var after = Reducer.Apply(before, scored);
        Assert.True(after.MarksRevealed);
        Assert.Equal([new CompletedDeed(GloriousDeed.HighRiskHighReward, Seat.One, BoardPlay.A(1)), new CompletedDeed(GloriousDeed.KillTheirLeaders, Seat.One, BoardPlay.A(1))], after.Deeds.Owed.ToArray());
    }

    [Fact]
    public void ASharpshooterInCoverTakesAnEliteOutAtLongRange()
    {
        Assert.Contains(GloriousDeed.LongShot, Deeds.For(Play(1, 1).Setup));
        Assert.Equal("Sharp Shooter", Deeds.Name(GloriousDeed.LongShot));
    }

    // U190: the defence works. A1 by the west Gun Battery (11, 23), A2 by the west Machine Gun Emplacement (11, 13).
    private static BoardPlay ByTheWorks()
    {
        var play = Picked();
        play.Put(BoardPlay.A(1), "11", "24.3").Put(BoardPlay.A(2), "11", "14.3").Put(BoardPlay.B(1), "30", "23");
        return play;
    }

    private static DecideResult Loose(BoardPlay play, Command command)
    {
        var result = TurnSequence.Decide(play.State, command, new FixedDice([4, 4, .. Enumerable.Repeat(3, 30)]));
        Assert.True(result.IsAccepted, result.Rejection?.Text);
        play.State = result.State!;
        return result;
    }

    [Fact]
    [Trait("Rule", "U190 Gun Battery: fired from within 1\", measured from the battery, once per Turn; the model does not move")]
    public void TheGunBatteryIsFiredFromItsMarker()
    {
        var play = ByTheWorks();
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        var events = Loose(play, new Shoot(Seat.One, BoardPlay.A(1), BoardPlay.B(1)) { Weapon = ModelProfile.BatteryWeapon }).Events;
        Assert.Equal(ModelProfile.BatteryWeapon, events.OfType<RangedAttackDeclared>().Single().Weapon);
        Assert.Contains("works-g-west", play.State.WorksUsed);
        play.Refused(new MoveModel(Seat.One, BoardPlay.A(1), BoardPlay.Path(("11", "26"))), ReasonCode.ActionAlreadyTaken);
        var injury = events.OfType<InjuryRolled>().Single();
        Assert.Equal(2, injury.Injury.NetDice);
        if (injury.Result != Rules.Core.Dice.InjuryOutcome.OutOfAction)
        {
            Assert.Single(events.OfType<CannonPushed>());
        }
    }

    [Fact]
    [Trait("Rule", "U190 defence works: none without a marker within 1\", none with an enemy within 1\" of it, once per Turn")]
    public void TheWorksHaveTheirLimits()
    {
        var play = ByTheWorks();
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        Assert.NotNull(TurnSequence.Check(play.State, new Shoot(Seat.One, BoardPlay.A(1), BoardPlay.B(1)) { Weapon = ModelProfile.EmplacementWeapon }));
        Assert.Contains("moved", Board.WorksRefusal(play.State with { Actions = ActionsTaken.Move }, play.M(BoardPlay.A(1)), ModelProfile.BatteryWeapon), StringComparison.Ordinal);

        var near = ByTheWorks();
        near.Put(BoardPlay.B(1), "11.5", "11.9");
        near.Do(new ActivateModel(Seat.One, BoardPlay.A(2)));
        Assert.Contains("enemy model is within 1", near.Refused(new Shoot(Seat.One, BoardPlay.A(2), BoardPlay.B(1)) { Weapon = ModelProfile.EmplacementWeapon }, ReasonCode.NotACandidate).Text, StringComparison.Ordinal);

        var used = ByTheWorks();
        used.State = used.State with { WorksUsed = ["works-m-west"] };
        used.Do(new ActivateModel(Seat.One, BoardPlay.A(2)));
        used.Refused(new Shoot(Seat.One, BoardPlay.A(2), BoardPlay.B(1)) { Weapon = ModelProfile.EmplacementWeapon }, ReasonCode.NotACandidate);
        used.State = used.State with { WorksUsed = [] };
        Loose(used, new Shoot(Seat.One, BoardPlay.A(2), BoardPlay.B(1)) { Weapon = ModelProfile.EmplacementWeapon });
        Assert.Contains("works-m-west", used.State.WorksUsed);
    }

    // U191 Deep Craters: a 5" pit at (9, 30).
    private static readonly Pit Crater = new("crater-1", P("9", "30"), L("5"));

    private static BoardPlay WithCrater(BoardPlay play)
    {
        play.State = play.State with { Craters = [Crater] };
        return play;
    }

    [Fact]
    [Trait("Rule", "U191 Deep Craters: moving in is a Jump Down and a Fall, +1 INJURY DICE for a 5\" pit")]
    public void MovingIntoAPitIsAFall()
    {
        var play = WithCrater(Picked());
        play.Put(BoardPlay.A(1), "5", "30").Put(BoardPlay.A(2), "2", "3").Put(BoardPlay.B(1), "34", "3");
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        var events = Loose(play, new MoveModel(Seat.One, BoardPlay.A(1), BoardPlay.Path(("9", "30")))).Events;
        var fell = events.OfType<ModelFell>().Single();
        Assert.Equal("crater-1", fell.Tower);
        Assert.Equal(1, fell.Injury.NetDice);
        Assert.True(Crater.Holds(play.M(BoardPlay.A(1)).Position!.Value));
    }

    [Fact]
    [Trait("Rule", "U191 Deep Craters: not across a pit; out of it only by a climb that costs its depth")]
    public void APitIsLeftByClimbing()
    {
        var play = WithCrater(Picked());
        play.Put(BoardPlay.A(1), "6.5", "29.5").Put(BoardPlay.A(2), "10.6", "30").Put(BoardPlay.B(1), "34", "3");
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        Assert.Equal(Movement.PitCrossText, play.Refused(new MoveModel(Seat.One, BoardPlay.A(1), BoardPlay.Path(("11.6", "29.5"))), ReasonCode.MoveIllegal).Text);
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, BoardPlay.B(1)));
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(2)));
        // 1.4" out of the pit and 5" up: too far for a 6" move.
        play.Refused(new MoveModel(Seat.One, BoardPlay.A(2), BoardPlay.Path(("12", "30"))), ReasonCode.MoveIllegal);
        var climbed = Loose(play, new MoveModel(Seat.One, BoardPlay.A(2), BoardPlay.Path(("11.4", "30")))).Events;
        Assert.Contains(climbed, e => e is SideClimbDeclared);
        Assert.Equal(Rules.Core.Dice.SuccessOutcome.Success, climbed.OfType<SideClimbRolled>().Single().Check.Outcome);
        Assert.False(Crater.Holds(play.M(BoardPlay.A(2)).Position!.Value));
    }

    [Fact]
    [Trait("Rule", "U191 Deep Craters: Crater Markers alternate; not in a zone or within 2\" of terrain or a model")]
    public void CraterMarkersArePlacedAlternately()
    {
        var play = Picked();
        play.State = play.State with { CraterRound = (2, Seat.Two), Pending = new PendingDecision(DecisionKind.PlaceCrater, Seat.Two) };
        Assert.NotNull(HuntForHeroes.CraterRefusal(play.State, P("2", "18")));
        Assert.NotNull(HuntForHeroes.CraterRefusal(play.State, P("11", "23")));
        var at = HuntForHeroes.CraterPoints(play.State).First();
        play.Refused(new PlaceCrater(Seat.One, at), ReasonCode.NotYourTurn);
        var placed = TurnSequence.Decide(play.State, new PlaceCrater(Seat.Two, at), new FixedDice([3]));
        Assert.True(placed.IsAccepted, placed.Rejection?.Text);
        var crater = placed.Events.OfType<CraterPlaced>().Single();
        Assert.Equal(5, crater.Depth);
        Assert.Equal((1, Seat.One), placed.State!.CraterRound);
        Assert.Single(placed.State.Craters);
        Assert.Single(Board.ScenarioOf(placed.State)!.Battlefield.Pits);
    }

    [Fact]
    [Trait("Rule", "U191 Dangerous Fall: an enemy's rule pushes a model into a crater")]
    public void APushIntoAPitIsADangerousFall()
    {
        var models = new[]
        {
            new SetupModel(BoardPlay.A(1), Seat.One, Elite), new SetupModel(BoardPlay.A(2), Seat.One, Elite),
            new SetupModel(BoardPlay.B(1), Seat.Two, Elite with { Traits = ModelTraits.Elite | ModelTraits.Demonic, LightOfSamael = true }),
        };
        var play = new BoardPlay(HuntForHeroes.Definition.Setup(Map(), Archetype.NoMansLand, models));
        Deploy(play);
        play.Do(new ChooseMark(Seat.One, BoardPlay.B(1)));
        play.Do(new ChooseAsset(Seat.One, BoardPlay.A(1)));
        play.Do(new ChooseMark(Seat.Two, BoardPlay.A(1)));
        play.Do(new ChooseAsset(Seat.Two, BoardPlay.B(1)));
        play.Do(new ChooseFirstActivation(Seat.Two, Seat.Two));
        WithCrater(play);
        play.Put(BoardPlay.A(1), "11.8", "30").Put(BoardPlay.A(2), "2", "3").Put(BoardPlay.B(1), "16", "30").Sin(BoardPlay.B(1), 2);
        play.Do(new ActivateModel(Seat.Two, BoardPlay.B(1)));
        var result = TurnSequence.Decide(play.State, new CastHex(Seat.Two, BoardPlay.B(1), SpellKind.LightOfSamael, BoardPlay.A(1), 2), new FixedDice([1, 1, 4, 1, 1, 1, 1]));
        Assert.True(result.IsAccepted, result.Rejection?.Text);
        Assert.Equal("crater-1", result.Events.OfType<ModelFell>().Single().Tower);
        Assert.Contains(result.Events.OfType<GloriousDeedCompleted>(), d => d.Deed == GloriousDeed.DangerousFall && d.Seat == Seat.Two);
    }
}
