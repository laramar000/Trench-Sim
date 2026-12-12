using System.Collections.Immutable;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;

namespace Rules.Tests.Match;

// U179: Scenario X, Don't Breathe (1.0.2 pp. 187-189), stage A: roles, Gas Mines, Gas Clouds, deployment caps, Bunkers.
public class DontBreatheTests
{
    private static readonly ModelProfile Plain = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true);

    private static Scenario Map() =>
        Sim.MapFiles.Load(System.IO.Path.Combine(Sim.MapFiles.FolderNextTo(Sim.Content.MeleePath()), Sim.ScenarioSetups.DontBreatheMap + ".json")).ToScenario();

    // Seat One has `one` models (A1..), seat Two `two` (B1..); profileOf picks a model's profile (Plain otherwise).
    private static BoardPlay Play(int one, int two, Func<ModelId, ModelProfile?>? profileOf = null)
    {
        ModelProfile Of(ModelId id) => profileOf?.Invoke(id) ?? Plain;
        var models = Enumerable.Range(1, one).Select(i => new SetupModel(new ModelId($"A{i}"), Seat.One, Of(new ModelId($"A{i}"))))
            .Concat(Enumerable.Range(1, two).Select(i => new SetupModel(new ModelId($"B{i}"), Seat.Two, Of(new ModelId($"B{i}")))));
        return new BoardPlay(DontBreathe.Definition.Setup(Map(), Archetype.NoMansLand, models));
    }

    // Twelve markers in the placement area (x 10-30), `inZone` of them moved to the defender's zone (x 30-48) instead.
    private static ImmutableArray<Point2> Markers(int inZone = 0)
    {
        var area = new[] { "11", "15", "24", "28.5" }.SelectMany(x => new[] { "2", "18.5", "47" }.Select(y => P(x, y))).ToList();
        var zone = new[] { P("38", "2"), P("38", "11"), P("38", "24"), P("38", "37"), P("38", "47") };
        return [.. zone.Take(inZone).Concat(area.Take(Mines.Count - inZone))];
    }

    // Seat One (bigger) attacks from the west; the defender lays the markers; the D3 rolls 1; every model is set up
    // (A at x 2, B at x 38, clear of the trenches and Bunkers); then seat One activates first.
    private static BoardPlay ToActivation(BoardPlay play)
    {
        play.Do(new StartMatch());
        play.Do(new LayMines(Seat.Two, Markers(), FourDuds), 1);
        var total = play.State.Models.Length;
        var placed = 0;
        while (play.State.Phase == Phase.Deployment && play.State.Pending is null)
        {
            var seat = TurnRules.NextDeployer(play.State)!.Value;
            var next = play.State.Models.First(m => m.Seat == seat && !m.Deployed);
            placed++;
            play.Do(new PlaceModel(seat, next.Id, P(seat == Seat.One ? "2" : "38", (3 + 8 * (int.Parse(next.Id.Value[1..]) - 1)).ToString())));
        }
        // Seat Two, with fewer models, holds the Initiative.
        play.Do(new ChooseFirstActivation(Seat.Two, Seat.One));
        Assert.Equal(Phase.Activation, play.State.Phase);
        return play;
    }

    private static readonly ImmutableArray<string> FourDuds = ["mine-1", "mine-2", "mine-3", "mine-4"];

    [Fact]
    public void TheScenarioIsBuiltWithItsCard()
    {
        var play = Play(2, 1);
        Assert.Contains(DontBreathe.ScenarioId, CampaignTables.Built);
        Assert.Equal(DontBreathe.ScenarioId, ScenarioRules.Of(play.Setup)!.Id);
        Assert.Equal(6, play.Setup.TurnLimit);
        Assert.Equal(4, DontBreathe.Bunkers(play.State).Length);
    }

    [Fact]
    public void TheBiggerWarbandAttacksWithoutARollOff()
    {
        var play = Play(3, 2);
        play.Do(new StartMatch());
        Assert.Equal(Seat.One, play.State.Attacker);
        Assert.Equal(new PendingDecision(DecisionKind.LayMines, Seat.Two), play.State.Pending);
        Assert.Equal("east", play.State.Two.ZoneId);
        Assert.DoesNotContain(play.Log, e => e is RollOffResolved);
    }

    [Fact]
    public void EqualWarbandsRollOffForTheRoles()
    {
        var play = Play(2, 2);
        play.Do(new StartMatch(), 6, 1);
        Assert.Equal(new PendingDecision(DecisionKind.ChooseAttacker, Seat.One), play.State.Pending);
        play.Do(new ChooseAttacker(Seat.One, Seat.Two));
        Assert.Equal(Seat.Two, play.State.Attacker);
    }

    [Fact]
    public void AtMostFourGasMinesGoInTheDefendersZoneAndFourAreDuds()
    {
        var play = Play(3, 2);
        play.Do(new StartMatch());
        play.Refused(new LayMines(Seat.Two, Markers(5), FourDuds), ReasonCode.MinesIllegal);
        play.Refused(new LayMines(Seat.Two, Markers(), [.. FourDuds, "mine-5", "mine-6"]), ReasonCode.MinesIllegal);
        // Then the attacker's D3 for its extra models.
        play.Do(new LayMines(Seat.Two, Markers(4), FourDuds), 4);
        Assert.Equal(12, play.State.Mines.Length);
        Assert.Equal(2, play.State.GasExtra);
        Assert.Equal(8, DontBreathe.DeployCap(play.State, Seat.One));
        Assert.Equal(6, DontBreathe.DeployCap(play.State, Seat.Two));
    }

    [Fact]
    public void AGasCloudPlacesABloodMarkerOnAModelThatActivatesInIt()
    {
        var play = ToActivation(Play(2, 1));
        play.Put(BoardPlay.A(1), "12", "12").Put(BoardPlay.B(1), "40", "40");
        play.State = play.State with { GasClouds = [new GasCloud("gas-mine-9", P("15", "12"))] };
        Assert.Equal([BoardPlay.A(1)], DontBreathe.InGas(play.State, P("15", "12")).ToArray());
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        Assert.Contains(play.Log, e => e is GasBreathed g && g.Model == BoardPlay.A(1));
        Assert.Equal(1, play.M(BoardPlay.A(1)).BloodMarkers);
        // A model more than 6" from every cloud breathes clean air.
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, BoardPlay.B(1)));
        Assert.Equal(0, play.M(BoardPlay.B(1)).BloodMarkers);
    }

    [Fact]
    public void ABunkerIsControlledByMoreModelsWithin1Inch()
    {
        var play = ToActivation(Play(2, 1));
        // bunker-1 is x 31.75-35.75, y 13-17.
        play.Put(BoardPlay.A(1), "33", "12.5").Put(BoardPlay.A(2), "40", "40").Put(BoardPlay.B(1), "33", "17.5");
        var bunker = DontBreathe.Bunkers(play.State)[0];
        Assert.Null(DontBreathe.Controller(play.State, bunker));
        play.Put(BoardPlay.A(2), "31", "15");
        Assert.Equal(Seat.One, DontBreathe.Controller(play.State, bunker));
        Assert.Equal((DontBreathe.BunkerPoints, 0), DontBreathe.BunkerPointsNow(play.State));
    }

    // Stage B. A command with more dice than it needs (the rest are not rolled).
    private static DecideResult Loose(BoardPlay play, Command command, params int[] dice)
    {
        var result = TurnSequence.Decide(play.State, command, new FixedDice(dice));
        if (!result.IsAccepted)
        {
            Assert.Fail($"{command}: {result.Rejection?.Code} {result.Rejection?.Text}");
        }
        play.State = result.State!;
        play.Log.AddRange(result.Events);
        return result;
    }

    private static readonly ModelProfile Mortar = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { RangedWeaponBlast = 3 };
    private static readonly ModelProfile Sapper = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { Traits = ModelTraits.Elite };

    [Fact]
    public void AGasCloudCaughtInABlastExplodesOnceTheAttackIsOver()
    {
        var play = ToActivation(Play(2, 1, id => id == BoardPlay.A(1) ? Mortar : null));
        // A1 fires at (20, 27) with a 3" blast; the cloud at (21, 27) is inside it; B1 is caught by both the blast and the
        // explosion; A2 is far away.
        play.Put(BoardPlay.A(1), "12", "27").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.B(1), "21", "29");
        play.State = play.State with { GasClouds = [new GasCloud("gas-mine-9", P("21", "27"))] };
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        // Success 4, 4; the blast's Injury Roll 1, 1 (No Effect); the explosion's 1, 1, 1, 1 (+2 DICE); the D3 6 = 3".
        var result = Loose(play, new ShootPoint(Seat.One, BoardPlay.A(1), P("20", "27")), 4, 4, 1, 1, 1, 1, 1, 1, 6, 1, 1, 1, 1);
        var order = result.Events.Select(e => e.GetType().Name).ToList();
        Assert.True(order.IndexOf(nameof(InjuryRolled)) < order.IndexOf(nameof(GasExploded)));
        var exploded = result.Events.OfType<GasExploded>().Single();
        Assert.Equal(("gas-mine-9", (ModelId?)BoardPlay.A(1)), (exploded.Cloud, exploded.Causer));
        Assert.Equal([BoardPlay.B(1)], exploded.Hit.ToArray());
        var hit = result.Events.OfType<ExplosionInjury>().Single();
        Assert.True(hit.Gas);
        Assert.Equal(DontBreathe.ExplosionDice, hit.Injury.NetDice);
        Assert.Equal(1, hit.ExtraMarkers());
        Assert.Equal(3, hit.Blown);
        // Blown 3" straight away from the cloud's centre (it was 2" south of it).
        Assert.Equal(P("21", "32"), hit.BlownTo);
        Assert.Equal(P("21", "32"), play.M(BoardPlay.B(1)).Position);
        Assert.Empty(play.State.GasClouds);
        Assert.Empty(play.State.Explosions);
        Assert.Equal(BoardPlay.A(1), play.State.ActiveModel);
    }

    private static readonly ModelProfile Flamer = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { RangedWeaponKeywords = WeaponKeywords.Fire };

    // A FIRE weapon (not BLAST) may choose a Gas Cloud as its target (1.0.2 p. 188): a Success sets it off; the explosion
    // follows at once; the shot is the model's Shoot ACTION.
    [Fact]
    public void AFireShotAtAGasCloudSetsItOffOnASuccess()
    {
        var play = ToActivation(Play(2, 1, id => id == BoardPlay.A(1) ? Flamer : null));
        play.Put(BoardPlay.A(1), "12", "27").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.B(1), "21", "29");
        play.State = play.State with { GasClouds = [new GasCloud("gas-mine-9", P("21", "27"))] };
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        // Success 4, 4; the explosion's Injury Roll 1, 1, 1, 1 (+2 DICE); the D3 6 = 3".
        var result = Loose(play, new ShootCloud(Seat.One, BoardPlay.A(1), "gas-mine-9"), 4, 4, 1, 1, 1, 1, 6);
        var shot = result.Events.OfType<CloudShot>().Single();
        Assert.True(shot.Ignited);
        Assert.Equal(0, shot.Check.NetDice);
        var order = result.Events.Select(e => e.GetType().Name).ToList();
        Assert.True(order.IndexOf(nameof(CloudShot)) < order.IndexOf(nameof(GasExploded)));
        Assert.Equal(("gas-mine-9", (ModelId?)BoardPlay.A(1)), (result.Events.OfType<GasExploded>().Single().Cloud, result.Events.OfType<GasExploded>().Single().Causer));
        Assert.Equal(P("21", "32"), play.M(BoardPlay.B(1)).Position);
        Assert.Empty(play.State.GasClouds);
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.Shoot));
        Assert.Equal(BoardPlay.A(1), play.State.ActiveModel);
        play.Refused(new ShootCloud(Seat.One, BoardPlay.A(1), "gas-mine-9"), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    public void AMissedShotLeavesTheCloudAndUsesTheShootAction()
    {
        var play = ToActivation(Play(2, 1, id => id == BoardPlay.A(1) ? Flamer : null));
        play.Put(BoardPlay.A(1), "12", "27").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.B(1), "21", "29");
        play.State = play.State with { GasClouds = [new GasCloud("gas-mine-9", P("21", "27"))] };
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        var result = Loose(play, new ShootCloud(Seat.One, BoardPlay.A(1), "gas-mine-9"), 1, 2);
        Assert.False(result.Events.OfType<CloudShot>().Single().Ignited);
        Assert.Empty(result.Events.OfType<GasExploded>());
        Assert.Single(play.State.GasClouds);
        Assert.Empty(play.State.Explosions);
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.Shoot));
    }

    [Fact]
    public void OnlyAFireWeaponWithoutBlastInRangeAndSightMayShootACloud()
    {
        foreach (var (profile, why) in new[] { (Plain, "FIRE"), (Mortar, "BLAST") })
        {
            var play = ToActivation(Play(2, 1, id => id == BoardPlay.A(1) ? profile : null));
            play.Put(BoardPlay.A(1), "12", "27").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.B(1), "21", "29");
            play.State = play.State with { GasClouds = [new GasCloud("gas-mine-9", P("21", "27"))] };
            play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
            Assert.Contains(why, play.Refused(new ShootCloud(Seat.One, BoardPlay.A(1), "gas-mine-9"), ReasonCode.NotACandidate).Text, StringComparison.Ordinal);
        }
        var far = ToActivation(Play(2, 1, id => id == BoardPlay.A(1) ? Flamer : null));
        far.Put(BoardPlay.A(1), "2", "27").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.B(1), "40", "29");
        far.State = far.State with { GasClouds = [new GasCloud("gas-mine-9", P("30", "27"))] };
        far.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        Assert.Contains("range", far.Refused(new ShootCloud(Seat.One, BoardPlay.A(1), "gas-mine-9"), ReasonCode.NotACandidate).Text, StringComparison.Ordinal);
        far.Refused(new ShootCloud(Seat.One, BoardPlay.A(1), "gas-mine-1"), ReasonCode.NotACandidate);
        // Outside Don't Breathe there are no clouds to shoot.
        var plain = new BoardPlay(2, id => id == BoardPlay.A(1) ? Flamer : BoardPlay.Rifleman).ToActivation();
        plain.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        plain.Refused(new ShootCloud(Seat.One, BoardPlay.A(1), "gas-mine-9"), ReasonCode.NotACandidate);
    }

    [Fact]
    public void AnAttackingEliteModelPlacesAndDetonatesADemoCharge()
    {
        var play = ToActivation(Play(2, 1, id => id == BoardPlay.A(1) ? Sapper : null));
        // bunker-1 is x 31.75-35.75, y 13-17: A1 touches its west side, B1 stands 1" south of it.
        play.Put(BoardPlay.A(1), "31.25", "15").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.B(1), "33", "18.5");
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(2)));
        play.Refused(new PlaceDemo(Seat.One, BoardPlay.A(2)), ReasonCode.NotACandidate);
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, BoardPlay.B(1)));
        play.Refused(new PlaceDemo(Seat.Two, BoardPlay.B(1)), ReasonCode.NotACandidate);
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        play.Refused(new DetonateDemo(Seat.One, BoardPlay.A(1)), ReasonCode.NotACandidate);
        play.Do(new PlaceDemo(Seat.One, BoardPlay.A(1)));
        Assert.Equal([new DemoCharge(BoardPlay.A(1), "bunker-1")], play.State.Demos.ToArray());
        play.Refused(new DetonateDemo(Seat.One, BoardPlay.A(1)), ReasonCode.ActionAlreadyTaken);
        play.Refused(new PlaceDemo(Seat.One, BoardPlay.A(1)), ReasonCode.ActionAlreadyTaken);
        // A1 steps back 4" and the charge goes off next activation.
        play.Put(BoardPlay.A(1), "27", "15");
        play.Do(new EndActivation(Seat.One));
        play.State = play.State with { Turn = play.State.Turn };
        // Seat Two has no model left to activate; the Turn ends and starts again: A1 detonates in Turn 2.
        while (play.State.ActiveModel is null && play.State.Pending?.Seat is not Seat.One || play.State.Phase != Phase.Activation)
        {
            var legal = TurnSequence.LegalCommands(play.State);
            var next = legal.OfType<ActivateModel>().FirstOrDefault(a => a.Model == BoardPlay.A(1)) as Command
                ?? legal.OfType<EndActivation>().FirstOrDefault() as Command ?? legal.OfType<ActivateModel>().FirstOrDefault() as Command ?? legal[0];
            Loose(play, next, Enumerable.Repeat(3, 40).ToArray());
            if (play.State.ActiveModel == BoardPlay.A(1))
            {
                break;
            }
        }
        Assert.Equal(BoardPlay.A(1), play.State.ActiveModel);
        play.Put(BoardPlay.A(1), "27", "15");
        var blown = Loose(play, new DetonateDemo(Seat.One, BoardPlay.A(1)), 1, 1, 1, 1);
        var detonated = blown.Events.OfType<DemoDetonated>().Single();
        Assert.Equal("bunker-1", detonated.Bunker);
        Assert.Equal([BoardPlay.B(1)], detonated.Hit.ToArray());
        var hit = blown.Events.OfType<ExplosionInjury>().Single();
        Assert.False(hit.Gas);
        Assert.Equal(0, hit.Injury.Modifier);
        Assert.Equal(0, hit.Blown);
        Assert.Contains("bunker-1", play.State.BunkersDown);
        Assert.DoesNotContain(DontBreathe.Bunkers(play.State), b => b.Id == "bunker-1");
        Assert.Empty(play.State.Demos);
        play.Refused(new DetonateDemo(Seat.One, BoardPlay.A(1)), ReasonCode.ActionAlreadyTaken);
        // At the end of the Turn the attacker scores 2 VP for it.
        var vp = play.State.One.VictoryPoints;
        while (play.State.Phase != Phase.Ended && !play.Log.OfType<DemolitionsScored>().Any())
        {
            var legal = TurnSequence.LegalCommands(play.State);
            Loose(play, legal.OfType<EndActivation>().FirstOrDefault() as Command ?? legal.OfType<ActivateModel>().FirstOrDefault() as Command ?? legal[0], Enumerable.Repeat(3, 40).ToArray());
        }
        var scored = play.Log.OfType<DemolitionsScored>().Single();
        Assert.Equal((Seat.One, DontBreathe.DemolitionPoints), (scored.Seat, scored.Points));
        Assert.True(play.State.One.VictoryPoints >= vp + DontBreathe.DemolitionPoints);
    }

    [Fact]
    public void AnUnspentDefenderOrANonEliteModelHasNoDemoCharge()
    {
        var play = ToActivation(Play(2, 1, id => id == BoardPlay.B(1) ? Sapper : null));
        play.Put(BoardPlay.A(1), "31.25", "15");
        Assert.False(DontBreathe.HasCharge(play.State, play.M(BoardPlay.A(1))));
        Assert.False(DontBreathe.HasCharge(play.State, play.M(BoardPlay.B(1))));
        Assert.NotNull(DontBreathe.PlaceRefusal(play.State, play.M(BoardPlay.A(1))));
    }

    [Fact]
    public void TheGasDeedsAreTheScenariosAndDeepBreathsIsLeftOut()
    {
        var play = Play(2, 1);
        Assert.Equal([GloriousDeed.BurningSight, GloriousDeed.Combustive, GloriousDeed.IronLungs, GloriousDeed.PoisonousRage], Deeds.For(play.Setup).ToArray());
        Assert.All(Deeds.For(play.Setup), d => Assert.False(string.IsNullOrEmpty(Deeds.Name(d))));
    }

    [Fact]
    public void AnExplosionThatTakesTwoEnemiesOutIsCombustiveAndFarIsBurningSight()
    {
        var play = ToActivation(Play(4, 3, id => id == BoardPlay.A(1) ? Mortar : null));
        // A1 at (11, 27) aims at (24, 27) (Long Range): both B models' bases are just over 3" from that point, so the blast
        // misses them, but the cloud at (26.5, 27) is within 3" of it and 15.5" from A1. B3 stays far away.
        play.Put(BoardPlay.A(1), "11", "27").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.A(3), "2", "44").Put(BoardPlay.A(4), "2", "47").Put(BoardPlay.B(1), "26.5", "24.5").Put(BoardPlay.B(2), "26.5", "29.5")
            .Put(BoardPlay.B(3), "45", "45");
        play.State = play.State with { GasClouds = [new GasCloud("gas-mine-9", P("26.5", "27"))] };
        Assert.Empty(DontBreathe.CloudsCaught(play.State, P("20", "27"), 3));
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        var result = Loose(play, new ShootPoint(Seat.One, BoardPlay.A(1), P("24", "27")), [4, 4, 4, .. Enumerable.Repeat(6, 12)]);
        Assert.Empty(result.Events.OfType<PointBlastHit>().Single().Hit);
        Assert.Equal([BoardPlay.B(1), BoardPlay.B(2)], result.Events.OfType<GasExploded>().Single().Hit.ToArray());
        Assert.All(result.Events.OfType<ExplosionInjury>(), x => Assert.Equal(InjuryOutcome.OutOfAction, x.Result));
        var deeds = play.Log.OfType<GloriousDeedCompleted>().Select(d => (d.Deed, d.Seat)).ToList();
        Assert.Contains((GloriousDeed.BurningSight, Seat.One), deeds);
        Assert.Contains((GloriousDeed.Combustive, Seat.One), deeds);
    }

    [Fact]
    public void AModelInAGasCloudThatKillsInMeleeIsPoisonousRage()
    {
        var play = ToActivation(Play(3, 2));
        play.Put(BoardPlay.A(3), "2", "44").Put(BoardPlay.A(1), "20", "28").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.B(1), "21", "28").Put(BoardPlay.B(2), "45", "45");
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        // The cloud rises after A1 activates (so it has no BLOOD MARKER to be spent on its roll).
        play.State = play.State with { GasClouds = [new GasCloud("gas-mine-9", P("20", "24"))] };
        Loose(play, new FightModel(Seat.One, BoardPlay.A(1), BoardPlay.B(1)), [6, 6, .. Enumerable.Repeat(6, 10)]);
        Assert.True(play.M(BoardPlay.B(1)).Status == ModelStatus.OutOfAction, string.Join("\n", play.Log.TakeLast(8)));
        Assert.Contains(play.Log, e => e is GloriousDeedCompleted { Deed: GloriousDeed.PoisonousRage, Seat: Seat.One });
    }

    [Fact]
    public void NothingMoreExplodesOnceAnExplosionHasEndedTheMatch()
    {
        // Two clouds caught in one blast: the first takes seat Two's only two models Out of Action, so the match ends and
        // the second cloud is left as it is.
        var play = ToActivation(Play(4, 2, id => id == BoardPlay.A(1) ? Mortar : null));
        play.Put(BoardPlay.A(1), "11", "27").Put(BoardPlay.A(2), "2", "40").Put(BoardPlay.A(3), "2", "44").Put(BoardPlay.A(4), "2", "47")
            .Put(BoardPlay.B(1), "26.5", "24.5").Put(BoardPlay.B(2), "26.5", "29.5");
        play.State = play.State with { GasClouds = [new GasCloud("gas-mine-8", P("26.5", "27")), new GasCloud("gas-mine-9", P("25", "27"))] };
        play.Do(new ActivateModel(Seat.One, BoardPlay.A(1)));
        var result = Loose(play, new ShootPoint(Seat.One, BoardPlay.A(1), P("24", "27")), [4, 4, 4, .. Enumerable.Repeat(6, 20)]);
        Assert.Equal(Phase.Ended, play.State.Phase);
        Assert.IsType<MatchEnded>(result.Events[^1]);
        Assert.Single(result.Events.OfType<GasExploded>());
    }
}
