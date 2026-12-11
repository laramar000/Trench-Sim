using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// U172 (core rules p. 41): a jump down of 3" or more is a Fall, an Injury Roll with +1 INJURY DICE for every full 3",
// rolled where the model lands; a Minor Hit lets it carry on. The tower stands at x 16.5-19.5", y 5-8", its ladders at
// y 6.5 on the west and east sides, as in the tower map, but taller.
public static class FallScenario
{
    public static Scenario WithTower(string height)
    {
        var plain = ClaimNoMansLand.Create();
        var rect = R("16.5", "5", "19.5", "8");
        var tower = new TerrainBlock("tall", Footprint.Of(rect), TerrainProfile.Wall, surface: SurfaceLevel.High, walkable: true)
        {
            Climb = new Climb(Length.Parse(height), [new Ladder("tall-west", P("16.5", "6.5")), new Ladder("tall-east", P("19.5", "6.5"))]),
        };
        var field = plain.Battlefield;
        return new Scenario(new Battlefield(field.Width, field.Height, field.Terrain.Append(tower), field.Zones), plain.ObjectiveIds);
    }
}

public class FallTests
{
    private static Scenario WithTower(string height) => FallScenario.WithTower(height);

    private static BoardPlay On(string height, string ax, string ay) => SkirmishWith(WithTower(height), ax, ay, "30", "30");

    [Fact]
    [Trait("Rule", "U172 Falling p. 41: a 6\" jump down rolls with +2 INJURY DICE where it lands, then the move carries on")]
    public void ASixInchJumpDownIsAFallWithTwoExtraDice()
    {
        var play = On("6", "18", "7.4");
        // Four dice, the best two kept: 1 and 1 = 2, a Minor Hit.
        var result = play.Do(new MoveModel(Seat.One, A(1), Path(("17", "7.4"), ("16", "7.4"), ("15", "7.4"))), 1, 1, 1, 1);
        var fell = result.Events.OfType<ModelFell>().Single();
        Assert.Equal(L("6"), fell.Drop);
        Assert.Equal("tall", fell.Tower);
        Assert.Equal(2, fell.Injury.NetDice);
        Assert.Equal(InjuryOutcome.MinorHit, fell.Result);
        Assert.Contains(result.Events, e => e is MoveResumed);
        Assert.Equal(P("15", "7.4"), play.M(A(1)).Position);
        Assert.Equal(ModelStatus.Standing, play.M(A(1)).Status);
        Assert.Equal(1, play.M(A(1)).BloodMarkers);
        Assert.Null(play.State.MineStop);
    }

    [Fact]
    [Trait("Rule", "U172 Falling p. 41: a fall that takes the model Down ends its activation where it landed")]
    public void AFallThatTakesTheModelDownEndsTheActivationWhereItLanded()
    {
        var play = On("6", "18", "7.4");
        var result = play.Do(new MoveModel(Seat.One, A(1), Path(("17", "7.4"), ("16", "7.4"), ("15", "7.4"))), 4, 3, 1, 1);
        var fell = result.Events.OfType<ModelFell>().Single();
        Assert.Equal(InjuryOutcome.Down, fell.Result);
        Assert.Equal(ActivationEndReason.TakenDown, result.Events.OfType<ActivationEnded>().Single().Reason);
        Assert.Equal(P("16", "7.4"), play.M(A(1)).Position);
        Assert.Equal(ModelStatus.Down, play.M(A(1)).Status);
        Assert.Null(play.State.MineStop);
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U172 Falling p. 41: +1 INJURY DICE for every full 3\": a 5\" drop has one")]
    public void AFiveInchDropHasOneExtraDie()
    {
        var play = On("5", "18", "7.4");
        var result = play.Do(new MoveModel(Seat.One, A(1), Path(("17", "7.4"), ("16", "7.4"))), 1, 1, 1);
        Assert.Equal(1, result.Events.OfType<ModelFell>().Single().Injury.NetDice);
    }

    [Fact]
    [Trait("Rule", "U167 p. 40: a jump down under 3\" is no Fall")]
    public void ATwoInchJumpDownIsNoFall()
    {
        var play = On("2", "18", "7.4");
        var result = play.Do(new MoveModel(Seat.One, A(1), Path(("17", "7.4"), ("16", "7.4"), ("15", "7.4"))));
        Assert.Empty(result.Events.OfType<ModelFell>());
        Assert.Null(play.State.MineStop);
        Assert.Equal(P("15", "7.4"), play.M(A(1)).Position);
    }

    [Fact]
    [Trait("Rule", "U172: a jump down of 3\" or more costs the step, not the drop")]
    public void ATallJumpDownCostsTheStepOnly()
    {
        var play = On("9", "18", "7.4");
        var result = play.Do(new MoveModel(Seat.One, A(1), Path(("17", "7.4"), ("16", "7.4"), ("15", "7.4"))), 1, 1, 1, 1, 1);
        Assert.Equal(L("3"), result.Events.OfType<ModelMoved>().Single().Cost);
        Assert.Equal(3, result.Events.OfType<ModelFell>().Single().Injury.NetDice);
    }

    [Fact]
    [Trait("Rule", "Ladders p. 39: climbing down a ladder costs its height and is never a Fall")]
    public void ALadderDescentCostsTheHeightAndIsNoFall()
    {
        var play = On("4", "18", "6.5");
        var result = play.Do(new MoveModel(Seat.One, A(1), Path(("17", "6.5"), ("16", "6.5"))));
        Assert.Empty(result.Events.OfType<ModelFell>());
        Assert.Equal(L("5"), result.Events.OfType<ModelMoved>().Single().Cost);
        Assert.Equal(P("16", "6.5"), play.M(A(1)).Position);
    }
}

// U173 (core rules p. 41): a charge from a tower 3" or more above its target jumps straight down into contact; its player
// may make it a Diving Charge (a Risky Success Roll instead of the Fall). The charger stands on the 6" tower's south edge,
// the target on the ground 3.1" further south; the landing is in base contact at y 9.498.
public class DivingChargeTests
{
    private static BoardPlay Charging(string height = "6")
    {
        var play = MeleePlay.SkirmishWith(FallScenario.WithTower(height), "18", "7.4", "18", "10.5");
        return play;
    }

    [Fact]
    [Trait("Rule", "U173: a charge at a model 3\" or more below asks whether it is a Diving Charge")]
    public void AChargeDownATowerAsksForTheDive()
    {
        var play = Charging();
        var result = play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1);
        Assert.Contains(result.Events, e => e is DecisionRequested { Kind: DecisionKind.DivingCharge });
        Assert.Equal(new PendingDecision(DecisionKind.DivingCharge, Seat.One), play.State.Pending);
    }

    [Fact]
    [Trait("Rule", "Diving Charge p. 41: a Success: no Falling Injury Roll and +1 DICE to the next Melee Attack")]
    public void ASuccessfulDiveLandsWithoutAFallAndAddsADieToTheNextAttack()
    {
        var play = Charging();
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1);
        var result = play.Do(new DiveCharge(Seat.One), 4, 3);
        Assert.Equal(SuccessOutcome.Success, result.Events.OfType<DiveRolled>().Single().Check.Outcome);
        Assert.True(result.Events.OfType<DiveRolled>().Single().Check.Risky);
        Assert.Empty(result.Events.OfType<ModelFell>());
        Assert.True(result.Events.OfType<ChargeMoved>().Single().Reached);
        Assert.Equal(ModelStatus.Standing, play.M(A(1)).Status);
        Assert.Contains(A(1), play.State.DiveBonus);
        Assert.True(MeleePlay.Within(play, A(1), B(1), "1"));
        var fight = play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1, 1).Events;
        Assert.Equal(1, fight.OfType<MeleeSuccessRolled>().First().Check.NetDice);
        Assert.Empty(play.State.DiveBonus);
    }

    [Fact]
    [Trait("Rule", "Diving Charge p. 41 with BLOOD MARKERS p. 49: the opponent may spend the diver's markers on its Risky roll")]
    public void TheOpponentMaySpendTheDiversMarkersOnItsRoll()
    {
        var play = Charging().Mark(A(1), 1);
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1);
        var declared = play.Do(new DiveCharge(Seat.One));
        Assert.Empty(declared.Events.OfType<DiveRolled>());
        Assert.Equal(Seat.Two, play.State.Pending!.Seat);
        var result = play.Do(new SpendMarkers(Seat.Two, 1), 4, 4, 4);
        Assert.Equal(-1, result.Events.OfType<DiveRolled>().Single().Check.NetDice);
    }

    [Fact]
    [Trait("Rule", "Diving Charge p. 41: a Failure: the model is taken Down, then makes the Falling Injury Roll")]
    public void AFailedDiveLandsDownAndFalls()
    {
        var play = Charging();
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1);
        var result = play.Do(new DiveCharge(Seat.One), 1, 1, 1, 1, 1, 1);
        Assert.Equal(SuccessOutcome.Failure, result.Events.OfType<DiveRolled>().Single().Check.Outcome);
        var fell = result.Events.OfType<ModelFell>().Single();
        Assert.True(fell.Injury.TargetAlreadyDown);
        Assert.Equal(2, fell.Injury.NetDice);
        Assert.NotEqual(ModelStatus.Standing, play.M(A(1)).Status);
        Assert.Empty(play.State.DiveBonus);
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "Falling p. 41: a charge that is not made a Diving Charge Falls where it lands")]
    public void APlainJumpChargeFalls()
    {
        var play = Charging();
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1);
        var result = play.Do(new JumpCharge(Seat.One), 1, 1, 1, 1);
        Assert.Empty(result.Events.OfType<DiveRolled>());
        Assert.Equal(InjuryOutcome.MinorHit, result.Events.OfType<ModelFell>().Single().Result);
        Assert.Equal(ModelStatus.Standing, play.M(A(1)).Status);
        Assert.True(MeleePlay.Within(play, A(1), B(1), "1"));
        Assert.Empty(play.State.DiveBonus);
    }

    [Fact]
    [Trait("Rule", "U72/U173: a charge down from a tower under 3\" is still refused")]
    public void AChargeDownALowTowerIsRefused()
    {
        var play = MeleePlay.SkirmishWith(FallScenario.WithTower("2"), "18", "7.4", "18", "10.5");
        play.Refused(new ChargeModel(Seat.One, A(1), B(1)), ReasonCode.ChargeRouteBlocked);
    }

    [Fact]
    [Trait("Rule", "U173: a dive that falls short does not jump")]
    public void ADiveThatFallsShortStaysOnTheTower()
    {
        // A Movement of 3": with a Charge Bonus of 1 it reaches 4", short of the 5.8" across the platform, off the north
        // side and on to the target near the table's edge.
        var slow = new ModelProfile(L("3"), L("0.5"), Length.Zero, hasMeleeWeapon: true);
        var play = MeleePlay.SkirmishWith(FallScenario.WithTower("6"), "18", "7.4", "18", "0.6", slow);
        var result = play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1);
        var moved = result.Events.OfType<ChargeMoved>().Single();
        Assert.False(moved.Reached);
        Assert.Empty(moved.Path);
        Assert.Equal(P("18", "7.4"), play.M(A(1)).Position);
    }
}
