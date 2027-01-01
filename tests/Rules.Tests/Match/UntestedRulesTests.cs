using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// Rules in Rules.Core that had no test of their own: weapon rules from U200 and U201, Trench Companion morale (U206),
// Binoculars and Guard Dog, and the perks those rules sit beside. Tests only; the engine is unchanged.
public class UntestedRulesTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("18"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Length.Zero, hasMeleeWeapon: true);

    private static ModelProfile Gun(WeaponKeywords k, int armour = 0) => Rifle with { RangedWeaponKeywords = k, Armour = armour };
    private static ModelProfile Sword(WeaponKeywords k, int armour = 0) => Blade with { MeleeWeaponKeywords = k, Armour = armour };

    private static BoardPlay Shot(ModelProfile shooter, ModelProfile target, string tx = "10", string ty = "2")
    {
        var play = new BoardPlay(2, id => id.Value[0] == 'A' ? shooter : target).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), tx, ty);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    private static BoardPlay Fight(ModelProfile attacker, ModelProfile target)
    {
        var play = new BoardPlay(2, id => id.Value[0] == 'A' ? attacker : target).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5.1", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U42: a weapon's Range is an even number of thousandths, so half the range is exact")]
    public void AnOddThousandthOfRangeIsRefused()
    {
        Assert.Throws<ArgumentException>(() => new ModelProfile(L("6"), L("0.5"), Length.FromThousandths(18001)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Weapon(Length.FromThousandths(18001)));
        _ = new ModelProfile(L("6"), L("0.5"), Length.FromThousandths(18000));
    }

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(-2, 2, -2)]
    [InlineData(-3, 0, 0)]
    [Trait("Rule", "U201: Bow of Lethe ignores Armour of -3, and otherwise adds +2 INJURY DICE")]
    public void FellArrowsIgnoreTheBestArmourAndOtherwiseAddTwoInjuryDice(int armour, int injuryDice, int modifier)
    {
        var play = Shot(Gun(WeaponKeywords.FellArrows), Rifle with { Armour = armour });
        int[] dice = injuryDice == 2 ? [4, 3, 1, 1, 1, 1] : [4, 3, 1, 1];
        var injury = play.Do(new Shoot(Seat.One, A(1), B(1)), dice).Events.OfType<InjuryRolled>().Single().Injury;
        Assert.Equal(injuryDice, injury.NetDice);
        Assert.Equal(modifier, injury.Modifier);
    }

    [Fact]
    [Trait("Rule", "U200: Heavy Shotgun +1 INJURY DICE at Short Range")]
    public void ShortRangeAddsAnInjuryDie()
    {
        var close = Shot(Gun(WeaponKeywords.ShortRange), Rifle, "10");
        Assert.Equal(1, close.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.NetDice);

        var far = Shot(Gun(WeaponKeywords.ShortRange), Rifle, "14.001");
        Assert.Equal(0, far.Do(new Shoot(Seat.One, A(1), B(1)), 5, 5, 5, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.NetDice);
    }

    [Fact]
    [Trait("Rule", "U200: Ophidian Rifle, Cover and Long Range give +1 DICE instead of -1")]
    public void InvertedCoverAndLongRangeAddDice()
    {
        Assert.Equal((1, -1, -1, 0), AttackDice.ShotModifiers(WeaponKeywords.Inverts, true, true, true));

        var far = Shot(Gun(WeaponKeywords.Inverts), Rifle, "14.001");
        Assert.Equal(1, far.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 1, 1).Events.OfType<RangedSuccessRolled>().Single().Check.NetDice);

        var covered = Shot(Gun(WeaponKeywords.Inverts), Rifle, "12", "3.6");
        covered.Put(A(1), "4", "6");
        var result = covered.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 1, 1);
        Assert.True(result.Events.OfType<RangedAttackDeclared>().Single().InCover);
        Assert.Equal(1, result.Events.OfType<RangedSuccessRolled>().Single().Check.NetDice);
    }

    [Fact]
    [Trait("Rule", "U200: Tank-Splitter Sword, one Injury die counts as a 6 against Armour")]
    public void SplitsTurnsTheFirstInjuryDieIntoASix()
    {
        var play = Shot(Gun(WeaponKeywords.Splits), Rifle with { Armour = -1 });
        var injury = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 2).Events.OfType<InjuryRolled>().Single().Injury;
        Assert.Equal(6, injury.Dice.Rolled[0]);
        Assert.Equal(2, injury.Dice.Rolled[1]);

        var plain = Shot(Rifle, Rifle with { Armour = -1 });
        Assert.Equal(1, plain.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 2).Events.OfType<InjuryRolled>().Single().Injury.Dice.Rolled[0]);

        var unarmoured = Shot(Gun(WeaponKeywords.Splits), Rifle);
        Assert.Equal(1, unarmoured.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 2).Events.OfType<InjuryRolled>().Single().Injury.Dice.Rolled[0]);
    }

    [Fact]
    [Trait("Rule", "U200: Misericordia ignores Armour on a Down target; a Critical Success can ignore Armour or infect")]
    public void SituationalKeywordsChangeTheInjuryRoll()
    {
        var down = Fight(Sword(WeaponKeywords.PiercesDown), Blade with { Armour = -2 });
        down.SetStatus(B(1), ModelStatus.Down);
        Assert.Equal(0, down.Do(new FightModel(Seat.One, A(1), B(1)), 4, 3, 1, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.Modifier);

        var standing = Fight(Sword(WeaponKeywords.PiercesDown), Blade with { Armour = -2 });
        Assert.Equal(-2, standing.Do(new FightModel(Seat.One, A(1), B(1)), 4, 3, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.Modifier);

        var pierce = Shot(Gun(WeaponKeywords.CriticalPierces), Rifle with { Armour = -2 });
        Assert.Equal(0, pierce.Do(new Shoot(Seat.One, A(1), B(1)), 6, 6, 1, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.Modifier);
        var noCrit = Shot(Gun(WeaponKeywords.CriticalPierces), Rifle with { Armour = -2 });
        Assert.Equal(-2, noCrit.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.Modifier);

        var infect = Shot(Gun(WeaponKeywords.CriticalInfects), Rifle);
        infect.Do(new Shoot(Seat.One, A(1), B(1)), 6, 6, 1, 1, 1);
        Assert.True(infect.M(B(1)).InfectionMarkers > 0);
        Assert.Equal(0, infect.M(B(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U200: Headtaker +2 INJURY MODIFIER on a target that has not activated; Shotel ignores a Shield")]
    public void AmbushAndRoundShieldChangeTheInjuryModifier()
    {
        var ambush = Fight(Sword(WeaponKeywords.Ambush), Blade);
        Assert.Equal(2, ambush.Do(new FightModel(Seat.One, A(1), B(1)), 4, 3, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.Modifier);

        var shotel = Fight(Sword(WeaponKeywords.RoundShield), Blade with { Armour = -1, Perks = Perks.Shielded });
        Assert.Equal(0, shotel.Do(new FightModel(Seat.One, A(1), B(1)), 4, 3, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.Modifier);

        var plain = Fight(Blade, Blade with { Armour = -1, Perks = Perks.Shielded });
        Assert.Equal(-1, plain.Do(new FightModel(Seat.One, A(1), B(1)), 4, 3, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.Modifier);
    }

    [Fact]
    [Trait("Rule", "U200: Silenced Pistol +1 DICE shooting past terrain the shooter touches; Tapeworm Throng -1 DICE at Short Range")]
    public void QuietAndThrongChangeTheSuccessRoll()
    {
        int Dice(ModelProfile shooter, ModelProfile target)
        {
            var play = new BoardPlay(2, id => id.Value[0] == 'A' ? shooter : target).ToActivation();
            play.Put(A(1), "9.5", "6").Put(B(1), "16", "6");
            play.Do(new ActivateModel(Seat.One, A(1)));
            var result = TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(1)), new FixedDice(4, 4, 4, 4, 1, 1));
            Assert.True(result.IsAccepted, result.Rejection?.Text);
            return result.Events.OfType<RangedSuccessRolled>().Single().Check.NetDice;
        }
        Assert.Equal(Dice(Rifle, Rifle) + 1, Dice(Gun(WeaponKeywords.Quiet), Rifle));

        var near = Shot(Rifle, Rifle with { Perks = Perks.Throng }, "10");
        Assert.Equal(-1, near.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1, 1).Events.OfType<RangedSuccessRolled>().Single().Check.NetDice);
        var fearless = Shot(Rifle with { Traits = ModelTraits.NegateFear }, Rifle with { Perks = Perks.Throng }, "10");
        Assert.Equal(0, fearless.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1).Events.OfType<RangedSuccessRolled>().Single().Check.NetDice);
    }

    [Fact]
    [Trait("Rule", "U200: a Flail or Scourge keeps its +1 DICE for the main hand")]
    public void AMainHandWeaponLosesADieOffHand()
    {
        var two = Blade with
        {
            MeleeWeaponKeywords = WeaponKeywords.MainHand,
            SecondMeleeWeapon = new Weapon(Length.Zero, keywords: WeaponKeywords.MainHand),
        };
        var play = Fight(two, Blade);
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 2);
        var second = play.Do(new FightModel(Seat.One, A(1), B(1)) { Weapon = 1 }, 5, 5, 5, 5, 1, 1).Events;
        var declared = second.OfType<MeleeAttackDeclared>().Single();
        Assert.True(declared.OffHand);
        Assert.True(second.OfType<MeleeSuccessRolled>().Single().Check.NetDice < 0);
    }

    [Fact]
    [Trait("Rule", "U200: Grand Cannon and bombs push a model they do not take Out of Action")]
    public void APushingWeaponMovesTheTarget()
    {
        var play = Shot(Gun(WeaponKeywords.Pushes), Rifle, "12");
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 2, 2).Events;
        var pushed = events.OfType<CannonPushed>().Single();
        Assert.Equal(B(1), pushed.Model);
        Assert.Equal(1, pushed.Die);
        Assert.NotEqual(P("12", "2"), play.M(B(1)).Position);
    }

    [Fact]
    [Trait("Rule", "U200: Thunder Bombard, a direct hit is DEADLY and the others are taken Down")]
    public void AFlatteningBlastTakesTheOthersDown()
    {
        var bomber = Rifle with { RangedWeaponBlast = 3, RangedWeaponKeywords = WeaponKeywords.DirectHit | WeaponKeywords.Flattens };
        var play = new BoardPlay(2, id => id.Value[0] == 'A' ? bomber : Rifle).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "12", "2").Put(B(2), "14", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 2, 3, 1, 2).Events;
        Assert.Equal([B(1), B(2)], events.OfType<BlastHit>().Single().Hit.ToArray());
        var direct = events.OfType<InjuryRolled>().Single(e => e.Target == B(1));
        Assert.True(direct.Injury.Deadly);
        var other = events.OfType<InjuryRolled>().Single(e => e.Target == B(2));
        Assert.True(other.Flattened);
        Assert.Equal(ModelStatus.Down, play.M(B(2)).Status);
    }

    [Fact]
    [Trait("Rule", "U206: a Trench Companion is never counted Down or Out of Action for Morale")]
    public void ACompanionDoesNotCountForMorale()
    {
        var play = new BoardPlay(2, id => id.Value == "A1" ? Rifle with { Perks = Perks.Companion } : Rifle).ToActivation();
        Assert.True(play.Setup.ProfileOf(A(1))!.Perks.HasFlag(Perks.Companion));
        Assert.Equal(1, TurnRules.DownOrOut(play.SetStatus(A(2), ModelStatus.Down).State, Seat.One));
        var gone = new BoardPlay(2, id => id.Value == "A1" ? Rifle with { Perks = Perks.Companion } : Rifle).ToActivation().SetStatus(A(1), ModelStatus.OutOfAction);
        Assert.Equal(0, TurnRules.DownOrOut(gone.State, Seat.One));
        Assert.False(TurnRules.NeedsMoraleCheck(gone.State, Seat.One));

        var plain = new BoardPlay(2).ToActivation().SetStatus(A(1), ModelStatus.Down);
        Assert.Equal(1, TurnRules.DownOrOut(plain.State, Seat.One));
        Assert.True(TurnRules.NeedsMoraleCheck(plain.State, Seat.One));
    }

    [Theory]
    [InlineData(Perks.Watchdog, "24.5", false)]
    [InlineData(Perks.Watchdog, "24.501", true)]
    [InlineData(Perks.Watchful, "28.5", false)]
    [InlineData(Perks.Watchful, "28.501", true)]
    [Trait("Rule", "U206: Guard Dog keeps an INFILTRATOR more than 12\" away; Binoculars more than 16\"")]
    public void AWatcherKeepsAnInfiltratorOutsideItsReach(Perks watch, string watcherX, bool legal)
    {
        var infiltrator = Rifle with { Traits = ModelTraits.Infiltrator };
        var play = new BoardPlay(1, id => id.Value[0] == 'A' ? infiltrator : Rifle with { Perks = watch });
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, "west"), 5, 2);
        play.Put(B(1), watcherX, "18");
        var place = new PlaceModel(Seat.One, A(1), P("11.5", "18"));
        if (legal)
        {
            play.Do(place);
        }
        else
        {
            Assert.Contains("keeps watch", play.Refused(place, ReasonCode.PlacementIllegal).Text);
        }
    }

    [Fact]
    [Trait("Rule", "U200: Wailing Wire +1 INJURY DICE within 8\"; Blasphemous Staff +1 DICE on a plain Success Roll")]
    public void NearbyAurasAndTheStaffChangeDice()
    {
        var play = new BoardPlay(2, id => id.Value == "A2" ? Rifle with { Perks = Perks.WailingWire } : Rifle).ToActivation();
        play.Put(A(1), "4", "2").Put(A(2), "8", "6").Put(B(1), "10", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(1, play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3, 1, 1, 1).Events.OfType<InjuryRolled>().Single().Injury.NetDice);

        var staff = new BoardPlay(1, id => id == A(1) ? Rifle with { Perks = Perks.StaffOfRites } : Rifle).ToActivation();
        Assert.Contains(PerkRules.RollParts(staff.State, A(1), plain: true), p => p.Reason == "Blasphemous Staff" && p.Value == 1);
        Assert.DoesNotContain(PerkRules.RollParts(staff.State, A(1), plain: false), p => p.Reason == "Blasphemous Staff");
    }

    [Fact]
    [Trait("Rule", "U200: Machine Armour Charge Bonus is a D3; Pin holds a Down model; Philosophy adds a Morale die")]
    public void HeavyTreadPinsAndSteadies()
    {
        var tread = new BoardPlay(1, id => id.Value[0] == 'A' ? Blade with { Perks = Perks.HeavyTread } : Blade).ToActivation();
        tread.Put(A(1), "4", "2").Put(B(1), "12", "2");
        tread.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(3, tread.Do(new ChargeModel(Seat.One, A(1), B(1)), 6).Events.OfType<ChargeRolled>().Single().Die);

        var pinned = new BoardPlay(1, id => id.Value[0] == 'B' ? Blade with { Perks = Perks.Pins } : Blade).ToActivation();
        pinned.Put(A(1), "4", "2").Put(B(1), "5.1", "2").SetStatus(A(1), ModelStatus.Down);
        pinned.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(ModelStatus.Down, pinned.M(A(1)).Status);

        var steady = new BoardPlay(1, id => id == A(1) ? Rifle with { Perks = Perks.Steadies } : Rifle).ToActivation();
        Assert.Equal(1, PerkRules.SteadyDice(steady.State, Seat.One));
        Assert.Equal(0, PerkRules.SteadyDice(steady.SetStatus(A(1), ModelStatus.Down).State, Seat.One));
    }

    [Fact]
    [Trait("Rule", "U200: Chewa, Startling Speed, IGNORE OFF-HAND, Unstoppable and Plague Almoner")]
    public void MorePerksChangeDiceHoldingAndBloodbathCost()
    {
        var chewa = new BoardPlay(2, id => id.Value[0] == 'A' ? Blade with { Perks = Perks.Chewa } : Blade).ToActivation();
        chewa.Put(A(1), "4", "2").Put(A(2), "5.1", "3.1").Put(B(1), "5.1", "2");
        chewa.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(1, chewa.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 4, 1, 1).Events.OfType<MeleeSuccessRolled>().Single().Check.NetDice);

        var quick = new BoardPlay(1, id => id == A(1) ? Rifle with { Perks = Perks.Quickened } : Rifle).ToActivation();
        Assert.Contains(PerkRules.DashParts(quick.State, A(1)), p => p.Value == 1);

        var hands = Blade with { Perks = Perks.BothHands, SecondMeleeWeapon = new Weapon(Length.Zero) };
        var off = Fight(hands, Blade);
        off.Do(new FightModel(Seat.One, A(1), B(1)), 1, 2);
        Assert.Equal(0, off.Do(new FightModel(Seat.One, A(1), B(1)) { Weapon = 1 }, 1, 2).Events.OfType<MeleeSuccessRolled>().Single().Check.NetDice);

        var held = Fight(Blade, Blade);
        Assert.False(PerkRules.Unheld(held.State, held.M(A(1))));
        var free = new BoardPlay(1, id => id.Value[0] == 'A' ? Blade with { Perks = Perks.Unstoppable } : Blade).ToActivation();
        free.Put(A(1), "4", "2").Put(B(1), "5.1", "2");
        free.Do(new ActivateModel(Seat.One, A(1)));
        Assert.True(PerkRules.Unheld(free.State, free.M(A(1))));

        var almoner = new BoardPlay(2, id => id == A(1) ? Rifle with { Perks = Perks.Almoner } : Rifle).ToActivation();
        almoner.Put(A(1), "4", "2").Put(B(1), "10", "2").Mark(B(1), 5);
        almoner.Do(new ActivateModel(Seat.One, A(1)));
        almoner.Do(new Shoot(Seat.One, A(1), B(1)), 4, 3);
        Assert.Contains(TurnSequence.LegalCommands(almoner.State), c => c is SpendMarkers { Bloodbath: true, Count: 5 });
    }
}
