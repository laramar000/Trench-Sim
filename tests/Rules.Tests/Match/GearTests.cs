using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U208 on): the battlekit and abilities GearRules plays.
public class GearTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("24"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Length.Zero, hasMeleeWeapon: true);

    // A1 active at (4,2), B1 where the test wants it, the others far apart.
    private static BoardPlay Table(ModelProfile one, ModelProfile two, string bx = "12", string by = "2", Action<BoardPlay>? before = null)
    {
        var play = new BoardPlay(3, id => id == A(1) ? one : id == B(1) ? two : Blade).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), bx, by).Put(A(2), "4", "46").Put(A(3), "24", "46").Put(B(2), "40", "46").Put(B(3), "44", "46");
        before?.Invoke(play);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U208: Homunculus Bird: an enemy within 1\" must pass a Risky roll to Retreat")]
    public void TheBirdHoldsARetreater()
    {
        var play = Table(Blade, Blade with { Gear = Gear.BirdHeld }, bx: "5.4");
        var held = play.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))), 1, 2);
        Assert.Equal(SuccessOutcome.Failure, held.Events.OfType<GearTested>().Single().Check.Outcome);
        Assert.Empty(held.Events.OfType<RetreatResolved>());
        Assert.Null(play.State.ActiveModel);
        Assert.Equal(P("4", "2"), play.M(A(1)).Position);

        play = Table(Blade, Blade with { Gear = Gear.BirdHeld }, bx: "5.4");
        play.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))), 4, 4);
        Assert.Equal(DecisionKind.FreeFight, play.State.Pending!.Kind);
        play.Do(new DeclineFreeFights(Seat.Two));
        Assert.Equal(P("1.5", "2"), play.M(A(1)).Position);
    }

    [Fact]
    [Trait("Rule", "U208: Homunculus Bird: its roll takes the opponent's markers like any Success Roll")]
    public void MarkersCountOnTheBirdsRoll()
    {
        var play = Table(Blade, Blade with { Gear = Gear.BirdHeld }, bx: "5.4", before: p => p.Mark(A(1), 1));
        play.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))));
        Assert.Equal(DecisionKind.SpendMarkersOnSuccessRoll, play.State.Pending!.Kind);
        var rolled = play.Do(new SpendMarkers(Seat.Two, 1), 6, 4, 1);
        Assert.Equal(SuccessOutcome.Failure, rolled.Events.OfType<GearTested>().Single().Check.Outcome);
    }

    [Fact]
    [Trait("Rule", "U208: Standard of Greed: an enemy ending a charge within 1\" is taken Down unless it passes a Success Roll")]
    public void TheStandardFellsAChargerThatFails()
    {
        var play = Table(Blade, Blade with { Gear = Gear.GreedFells }, bx: "9");
        var fell = play.Do(new ChargeModel(Seat.One, A(1), B(1)), 4, 1, 2);
        Assert.Equal(ModelStatus.Down, play.M(A(1)).Status);
        Assert.Equal(Gear.GreedFells, fell.Events.OfType<GearTested>().Single().What);
        Assert.Null(play.State.ActiveModel);

        play = Table(Blade, Blade with { Gear = Gear.GreedFells }, bx: "9");
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 4, 4, 4);
        Assert.Equal(ModelStatus.Standing, play.M(A(1)).Status);
        Assert.Equal(A(1), play.State.ActiveModel);
        Assert.Null(TurnSequence.Check(play.State, new FightModel(Seat.One, A(1), B(1))));
    }

    [Fact]
    [Trait("Rule", "U208: Standard of Greed: no roll for a charge that ends elsewhere")]
    public void TheStandardIsQuietFarAway()
    {
        var play = Table(Blade, Blade, bx: "9");
        Assert.Empty(play.Do(new ChargeModel(Seat.One, A(1), B(1)), 4).Events.OfType<GearTested>());
    }

    [Fact]
    [Trait("Rule", "U209: Iron Maiden Flail: a Wretched leaves the warband before deployment: IGNORE ARMOUR and 1 SIN MARKER a Success")]
    public void TheIronMaidenIsFed()
    {
        var maiden = Blade with { Gear = Gear.IronMaiden, MeleeWeaponKeywords = WeaponKeywords.Geared };
        var play = new BoardPlay(3, id => id == A(1) ? maiden : id == A(2) || id == B(1) ? Blade with { Gear = Gear.Fodder } : Blade);
        var asked = 0;
        play.ToActivationAsking(c =>
        {
            asked++;
            Assert.Equal(Gear.IronMaiden, c.What);
            Assert.Equal([new UseGear(Seat.One, true) { Target = A(2) }, new UseGear(Seat.One, false)], TurnSequence.LegalCommands(play.State));
            Assert.NotNull(TurnSequence.Check(play.State, new UseGear(Seat.One, true) { Target = B(1) }));
            return new UseGear(Seat.One, true) { Target = A(2) };
        });
        Assert.Equal(1, asked);
        Assert.Null(play.State.FindModel(A(2)));
        Assert.Equal(5, play.State.Models.Length);
        play.Put(A(1), "4", "2").Put(B(1), "5.4", "2").Put(A(3), "24", "46").Put(B(2), "40", "46").Put(B(3), "44", "46");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 1, 1);
        Assert.Equal(1, play.M(A(1)).SinMarkers);

        // Kept: nothing changes.
        play = new BoardPlay(3, id => id == A(1) ? maiden : id == A(2) ? Blade with { Gear = Gear.Fodder } : Blade).ToActivationAsking(_ => null);
        Assert.Equal(6, play.State.Models.Length);
        Assert.Equal(Gear.None, play.M(A(1)).GearOn);
    }

    private static readonly ModelProfile Torturer = Blade with { MeleeWeaponKeywords = WeaponKeywords.Tortures | WeaponKeywords.Doubles, Rites = Rites.Torture };

    [Fact]
    [Trait("Rule", "U210: Torture Instrument: 1D6 Injury Rolls, twice the markers")]
    public void TheTortureInstrumentRollsOneDie()
    {
        var play = Table(Torturer, Blade, bx: "5.4");
        var hit = play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 5).Events.OfType<InjuryRolled>().Single();
        Assert.Equal([5], hit.Injury.Dice.Kept);
        Assert.Equal(InjuryOutcome.MinorHit, hit.Injury.Outcome);
        Assert.Equal(2, play.M(B(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U210: Torture ACTION: a friend within 1\" is taken Down, the torturer gains 1 SIN MARKER; it is its Fight")]
    public void AFriendIsTortured()
    {
        var play = Table(Torturer, Blade, before: p => p.Put(A(2), "5.4", "2"));
        play.Refused(new TakeSelfAction(Seat.One, A(1), SelfActionKind.Torture) { Target = B(1) }, ReasonCode.NotACandidate);
        play.Do(new TakeSelfAction(Seat.One, A(1), SelfActionKind.Torture) { Target = A(2) }, 4, 4);
        Assert.Equal(ModelStatus.Down, play.M(A(2)).Status);
        Assert.Equal(1, play.M(A(1)).SinMarkers);
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.Fight));
    }

    private static readonly ModelProfile Mine = Blade with { Gear = Gear.Sarcophagus, Rites = Rites.TriggerMine };

    [Fact]
    [Trait("Rule", "U211: Sarcophagus Mine: Trigger ACTION, Risky at +1 DICE: every model within 3\" in sight is hit, the bearer goes Out of Action")]
    public void TheMineIsTriggered()
    {
        var play = Table(Mine, Blade, bx: "5.4");
        Assert.NotNull(TurnSequence.Check(play.State, new TriggerMartyrdom(Seat.One, A(1))));
        // The Success Roll (3 dice), then the Injury Roll with +1 INJURY DICE within 1".
        play.Do(new TakeSelfAction(Seat.One, A(1), SelfActionKind.TriggerMine), 4, 4, 1, 1, 1, 4);
        Assert.Equal(ModelStatus.OutOfAction, play.M(A(1)).Status);
        Assert.Equal(2, play.M(B(1)).BloodMarkers);
        Assert.Null(play.State.ActiveModel);

        play = Table(Mine, Blade, bx: "5.4");
        play.Do(new TakeSelfAction(Seat.One, A(1), SelfActionKind.TriggerMine), 1, 1, 2);
        Assert.Equal(ModelStatus.Standing, play.M(A(1)).Status);
        Assert.False(play.M(A(1)).MartyrdomSpent);
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U211: Sarcophagus Mine: its player may detonate it when an enemy ends a move within 3\"")]
    public void AnEnemysMoveSetsTheMineOff()
    {
        var play = Table(Blade, Mine, bx: "11");
        play.Do(new MoveModel(Seat.One, A(1), Path(("8", "2"))));
        Assert.Equal(DecisionKind.Burst, play.State.Pending!.Kind);
        play.Do(new BurstGut(Seat.Two), 6, 6);
        Assert.Equal(ModelStatus.OutOfAction, play.M(A(1)).Status);
        Assert.Equal(ModelStatus.OutOfAction, play.M(B(1)).Status);
    }

    [Fact]
    [Trait("Rule", "U212: Tarnished Armour: an enemy that can reach it with its Movement alone must charge it")]
    public void TarnishedArmourDrawsTheCharge()
    {
        var play = new BoardPlay(3, id => id == B(1) ? Blade with { Gear = Gear.Tarnished } : Blade).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "4", "6").Put(A(2), "4", "46").Put(A(3), "24", "46").Put(B(3), "44", "46");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new ChargeModel(Seat.One, A(1), B(2)), ReasonCode.MustCharge);
        Assert.Null(TurnSequence.Check(play.State, new ChargeModel(Seat.One, A(1), B(1))));
        // Out of its Movement: no pull.
        play.Put(B(1), "12", "2");
        Assert.Null(TurnSequence.Check(play.State, new ChargeModel(Seat.One, A(1), B(2))));
    }

    [Fact]
    [Trait("Rule", "U213: Gas Censer: its Cloud of Gas hits every other model within its Range with no Success Roll")]
    public void TheGasCenserClouds()
    {
        var censer = new ModelProfile(L("6"), L("0.5"), L("6")) { RangedWeaponKeywords = WeaponKeywords.Gas | WeaponKeywords.IgnoreArmour | WeaponKeywords.Reload | WeaponKeywords.Geared, Gear = Gear.GasCloud };
        var play = Table(censer, Blade, bx: "8", before: p => p.Put(A(2), "4", "6"));
        var cloud = Assert.Single(RiteRules.Open(play.State, Seat.One, A(1)).OfType<ShootPoint>());
        var hits = play.Do(cloud, 1, 1, 1, 1).Events.OfType<InjuryRolled>().ToList();
        Assert.Equal([A(2), B(1)], hits.Select(h => h.Target));
        Assert.Equal(2, play.M(B(1)).BloodMarkers);
        // RELOAD.
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U213: Parasite Grenades: the model hit may then be moved up to 3\" in a straight line")]
    public void ParasitesMoveTheirVictim()
    {
        var thrower = Rifle with { Grenade = new Weapon(L("8"), keywords: WeaponKeywords.Geared), Gear = Gear.Parasites };
        var play = Table(thrower, Blade, bx: "8");
        play.Do(new Shoot(Seat.One, A(1), B(1)) { Weapon = ModelProfile.GrenadeWeapon }, 4, 4, 1, 1);
        Assert.Equal(DecisionKind.Gear, play.State.Pending!.Kind);
        Assert.NotNull(TurnSequence.Check(play.State, new UseGear(Seat.One, true) { At = P("11.5", "2") }));
        play.Do(new UseGear(Seat.One, true) { At = P("7", "2") });
        Assert.Equal(P("7", "2"), play.M(B(1)).Position);
        Assert.Null(play.State.Pending);
        Assert.Equal(A(1), play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U213: Bow of the Mountain: a hit that places a BLOOD MARKER may redeploy the archer within 1\" of the target")]
    public void TheBowCarriesItsArcher()
    {
        var archer = Rifle with { RangedWeaponKeywords = WeaponKeywords.Geared, Gear = Gear.MountainBow };
        var play = Table(archer, Blade, bx: "12");
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1);
        Assert.Equal(DecisionKind.Gear, play.State.Pending!.Kind);
        Assert.NotNull(TurnSequence.Check(play.State, new UseGear(Seat.One, true) { At = P("9", "2") }));
        play.Do(new UseGear(Seat.One, true) { At = P("10.5", "2") });
        Assert.Equal(P("10.5", "2"), play.M(A(1)).Position);
    }

    [Fact]
    [Trait("Rule", "U214: Vivisector: a Critical Success needs 1 less per BLOOD MARKER on the target, and drives it D3\" back")]
    public void TheVivisectorDrivesItsTargetBack()
    {
        var cutter = Blade with { MeleeWeaponKeywords = WeaponKeywords.Geared, Gear = Gear.Vivisects };
        var play = Table(cutter, Blade, bx: "5.4", before: p => p.Mark(B(1), 2));
        // 10 with 2 markers on the target: a Critical Success, its +1 INJURY DICE, then the D3 of the drive.
        play.Do(new FightModel(Seat.One, A(1), B(1)), 5, 5);
        var hit = play.Do(new SpendMarkers(Seat.One, 0), 1, 1, 1, 4);
        Assert.Equal(P("7.4", "2"), play.M(B(1)).Position);
        Assert.Equal(2, hit.Events.OfType<CannonPushed>().Single().Die);
    }

    [Fact]
    [Trait("Rule", "U215: Plague Shield: a Success gives the shot -2 DICE, a Critical Success stops it")]
    public void ThePlagueShieldStopsShots()
    {
        BoardPlay Shot() => Table(Rifle, Blade with { Gear = Gear.PlagueShield });
        var play = Shot();
        var shielded = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 6, 6, 1, 1);
        Assert.Equal(-2, shielded.Events.OfType<RangedSuccessRolled>().Single().Check.NetDice);
        Assert.Equal(SuccessOutcome.Failure, shielded.Events.OfType<RangedSuccessRolled>().Single().Check.Outcome);

        play = Shot();
        var stopped = play.Do(new Shoot(Seat.One, A(1), B(1)), 6, 6);
        Assert.Empty(stopped.Events.OfType<RangedSuccessRolled>());
        Assert.Null(play.State.InProgress);
        Assert.Equal(A(1), play.State.ActiveModel);

        play = Shot();
        var hit = play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 2, 4, 4, 1, 1);
        Assert.Equal(0, hit.Events.OfType<RangedSuccessRolled>().Single().Check.NetDice);
    }
}
