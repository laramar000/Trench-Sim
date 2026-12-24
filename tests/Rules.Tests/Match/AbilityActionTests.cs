using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U221 on): the abilities that change how an activation goes.
public class AbilityActionTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("24"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Length.Zero, hasMeleeWeapon: true);

    // A1 active at (4,2), B1 where the test wants it, the others far apart.
    private static BoardPlay Table(ModelProfile one, ModelProfile two, string bx = "12", string by = "2", Action<BoardPlay>? before = null, ModelProfile? rest = null)
    {
        var play = new BoardPlay(3, id => id == A(1) ? one : id == B(1) ? two : rest ?? Blade).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), bx, by).Put(A(2), "4", "46").Put(A(3), "24", "46").Put(B(2), "40", "46").Put(B(3), "44", "46");
        before?.Invoke(play);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U221: Levitate: no Injury Roll for a Fall")]
    public void ALevitatingModelIsNotHurtByAFall()
    {
        var play = MeleePlay.SkirmishWith(FallScenario.WithTower("6"), "18", "7.4", "30", "30", MeleePlay.Brawler with { Perks = Perks.Levitates });
        var events = play.Do(new MoveModel(Seat.One, A(1), Path(("17", "7.4"), ("16", "7.4"), ("15", "7.4")))).Events;
        Assert.Empty(events.OfType<ModelFell>());
        Assert.Equal(P("15", "7.4"), play.M(A(1)).Position);
        Assert.Equal(0, play.M(A(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U222: Annihilator: one Fight ACTION with each Melee Weapon in an activation")]
    public void AnAnnihilatorFightsOnceWithEachWeapon()
    {
        var two = Blade with { SecondMeleeWeapon = new Weapon(Length.Zero) };
        var play = Table(two with { Perks = Perks.Annihilates }, Blade, bx: "5.4");
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 2);
        play.Refused(new FightModel(Seat.One, A(1), B(1)), ReasonCode.ActionAlreadyTaken);
        Assert.False(play.Do(new FightModel(Seat.One, A(1), B(1)) { Weapon = 1 }, 1, 2).Events.OfType<MeleeAttackDeclared>().Single().OffHand);
        Assert.Null(play.State.AttacksLeft);
        play.Refused(new FightModel(Seat.One, A(1), B(1)) { Weapon = 1 }, ReasonCode.ActionAlreadyTaken);

        // Without it the second weapon's attack is the same Fight's.
        play = Table(two, Blade, bx: "5.4");
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 2);
        Assert.NotNull(play.State.AttacksLeft);
    }

    private static TakeSelfAction Act(SelfActionKind action, ModelId? target = null) => new(Seat.One, A(1), action) { Target = target };

    [Fact]
    [Trait("Rule", "U223: Ammunition Sacrament: a friend's gun is blessed until its next activation ends")]
    public void ASacramentBlessesAFriendsGun()
    {
        var play = Table(Blade with { Rites = Rites.Sacrament }, Blade, bx: "14", rest: Rifle, before: p => p.Put(A(2), "4", "3.5").Put(B(2), "14.9", "3.9"));
        play.Do(Act(SelfActionKind.SacramentBurst, A(2)), 4, 4);
        play.Refused(Act(SelfActionKind.SacramentHit, A(2)), ReasonCode.ActionAlreadyTaken);
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, B(3)));
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, A(2)));
        var hit = play.Do(new Shoot(Seat.One, A(2), B(1)), 4, 4, 1, 1, 1, 1);
        Assert.Contains(B(2), hit.Events.OfType<BlastHit>().Single().Hit);
        Assert.All(hit.Events.OfType<InjuryRolled>(), i => Assert.True(i.ExtraMarkers > 0));
        play.Do(new EndActivation(Seat.One));
        Assert.Equal(Gear.None, play.M(A(2)).GearOn);
    }

    [Theory]
    [Trait("Rule", "U223: Ammunition Sacrament: +1 DICE, or +1 INJURY DICE")]
    [InlineData(SelfActionKind.SacramentHit, 1, 0)]
    [InlineData(SelfActionKind.SacramentWound, 0, 1)]
    public void ASacramentGivesDice(SelfActionKind gift, int hit, int injury)
    {
        var play = Table(Blade with { Rites = Rites.Sacrament }, Blade, bx: "14", rest: Rifle, before: p => p.Put(A(2), "4", "3.5"));
        play.Do(Act(gift, A(2)), 4, 4);
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, B(3)));
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, A(2)));
        var shot = play.Do(new Shoot(Seat.One, A(2), B(1)), 4, 4, 1, 1, 1).Events;
        Assert.Equal(hit, shot.OfType<RangedSuccessRolled>().Single().Check.NetDice);
        Assert.Equal(injury, shot.OfType<InjuryRolled>().Single().Injury.NetDice);
    }

    [Fact]
    [Trait("Rule", "U224: Medicine: 2 BLOOD MARKERS or 1 INFECTION MARKER off itself or a friend within 1\", or the friend stands up")]
    public void MedicineHelps()
    {
        BoardPlay Clinic() => Table(Blade with { Rites = Rites.Medicine }, Blade, before: p => p.Put(A(2), "4", "3.5").Mark(A(2), 3).Infect(A(2), 2).SetStatus(A(2), ModelStatus.Down));
        var play = Clinic();
        var roll = play.Do(Act(SelfActionKind.Medicine, A(2)), 4, 4, 1).Events.OfType<SelfActionRolled>().Single();
        Assert.Equal(1, roll.Check.NetDice);
        Assert.False(roll.Check.Risky);
        Assert.Equal(1, play.M(A(2)).BloodMarkers);
        play = Clinic();
        play.Do(Act(SelfActionKind.Cure, A(2)), 4, 4, 1);
        Assert.Equal(1, play.M(A(2)).InfectionMarkers);
        play = Clinic();
        play.Do(Act(SelfActionKind.Revive, A(2)), 4, 4, 1);
        Assert.Equal(ModelStatus.Standing, play.M(A(2)).Status);
        play.Refused(Act(SelfActionKind.Cure, A(2)), ReasonCode.ActionAlreadyTaken);
        Clinic().Refused(Act(SelfActionKind.Medicine, A(1)), ReasonCode.NotACandidate);
    }

    [Theory]
    [Trait("Rule", "U225: Voice of God: its activation ends and a model not yet activated, friend or foe, activates at once")]
    [InlineData(true)]
    [InlineData(false)]
    public void TheVoiceOfGodNamesWhoIsNext(bool friend)
    {
        var play = Table(Blade with { Rites = Rites.VoiceOfGod }, Blade);
        var named = friend ? A(2) : B(2);
        var seat = friend ? Seat.One : Seat.Two;
        play.Do(Act(SelfActionKind.VoiceOfGod, named), 4, 4);
        Assert.Null(play.State.ActiveModel);
        Assert.Equal(seat, TurnSequence.NextActivator(play.State));
        play.Refused(new ActivateModel(seat, friend ? A(3) : B(3)), ReasonCode.NotACandidate);
        play.Do(new ActivateModel(seat, named));
        play.Do(new EndActivation(seat));
        Assert.Equal(seat.Opponent(), TurnSequence.NextActivator(play.State));
    }

    [Fact]
    [Trait("Rule", "U226: Goetic Portal: it reappears within 6\", with one enemy that was within 1\" of it on a 32 mm base or smaller")]
    public void APortalTakesAnEnemyAlong()
    {
        var play = Table(Blade with { Rites = Rites.GoeticPortal }, Blade, bx: "5.4", before: p => p.Put(B(2), "4", "3.4"));
        Assert.Equal(1, play.Do(Act(SelfActionKind.GoeticPortal), 4, 4, 1).Events.OfType<SelfActionRolled>().Single().Check.NetDice);
        play.Refused(new UseGear(Seat.One, true) { At = P("10.1", "2") }, ReasonCode.InvalidChoice);
        play.Do(new UseGear(Seat.One, true) { At = P("4", "8") });
        Assert.Equal(P("4", "8"), play.M(A(1)).Position);
        play.Do(new UseGear(Seat.One, false)); // leaves B1
        Assert.Equal(B(2), play.State.GearChoices[0].Subject);
        play.Do(new UseGear(Seat.One, true) { At = P("5.5", "8") });
        Assert.Equal(P("5.5", "8"), play.M(B(2)).Position);
        Assert.Null(play.State.Pending);
        Assert.Equal(A(1), play.State.ActiveModel);
    }

    [Theory]
    [Trait("Rule", "U227: Faithful Followers: it and a friend within 1\" activate one straight after the other, in any order")]
    [InlineData(1)]
    [InlineData(2)]
    public void FollowersGoTogether(int follower)
    {
        var play = new BoardPlay(3, id => id == A(follower) ? Blade with { Rites = Rites.Together } : Blade).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "12", "2").Put(A(2), "4", "3.5").Put(A(3), "24", "46").Put(B(2), "40", "46").Put(B(3), "44", "46");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new UseRite(Seat.One, A(1), Rites.Together) { Target = A(3) }, ReasonCode.NotACandidate);
        Assert.Contains(new UseRite(Seat.One, A(1), Rites.Together) { Target = A(2) }, RiteRules.Open(play.State, Seat.One, A(1)));
        play.Do(new UseRite(Seat.One, A(1), Rites.Together) { Target = A(2) });
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.One, A(2)));
        play.Do(new EndActivation(Seat.One));
        Assert.Equal(Seat.Two, TurnSequence.NextActivator(play.State));
    }

    [Fact]
    [Trait("Rule", "U228: Eye of God: a failed roll may be made again; a 1 on any die then fails and takes it Down")]
    public void TheEyeOfGodRollsAgain()
    {
        BoardPlay Miss()
        {
            var play = Table(Blade with { Gear = Gear.EyeOfGod }, Blade, bx: "5.4");
            Assert.Empty(play.Do(new FightModel(Seat.One, A(1), B(1)), 2, 3).Events.OfType<MeleeSuccessRolled>());
            Assert.Equal(DecisionKind.Gear, play.State.Pending!.Kind);
            return play;
        }
        var play = Miss();
        Assert.Equal(SuccessOutcome.Success, play.Do(new UseGear(Seat.One, true), 3, 4, 1, 1).Events.OfType<MeleeSuccessRolled>().Single().Check.Outcome);
        play = Miss();
        Assert.Equal(5, play.Do(new UseGear(Seat.One, false)).Events.OfType<MeleeSuccessRolled>().Single().Check.Dice.Total);
        Assert.Equal(ModelStatus.Standing, play.M(A(1)).Status);
        play = Miss();
        var cursed = play.Do(new UseGear(Seat.One, true), 1, 6).Events.OfType<MeleeSuccessRolled>().Single().Check;
        Assert.Equal(SuccessOutcome.Failure, cursed.Outcome);
        Assert.Equal(ModelStatus.Down, play.M(A(1)).Status);
        Assert.Null(play.State.ActiveModel);
        Assert.Null(play.State.EyeRoll);
    }

    [Fact]
    [Trait("Rule", "U228: Eye of God on a Risky roll: a failure kept ends the activation, a second one that passes does not")]
    public void TheEyeOfGodSavesARiskyRoll()
    {
        var play = Table(Blade with { Gear = Gear.EyeOfGod }, Blade);
        play.Do(new DashModel(Seat.One, A(1), Path(("6", "2"))), 2, 3);
        play.Do(new UseGear(Seat.One, true), 4, 4);
        Assert.Equal(P("6", "2"), play.M(A(1)).Position);
        Assert.Equal(A(1), play.State.ActiveModel);
        play = Table(Blade with { Gear = Gear.EyeOfGod }, Blade);
        play.Do(new DashModel(Seat.One, A(1), Path(("6", "2"))), 2, 3);
        play.Do(new UseGear(Seat.One, false));
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U229: Secret Paths: not deployed; from Turn 2 it enters at a battlefield edge more than 8\" from enemies")]
    public void SecretPathsBringItInFromTurnTwo()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Blade with { Gear = Gear.SecretPaths } : Blade).ToActivationAsking(_ => null);
        Assert.False(play.M(A(1)).Deployed);
        // The others activate, then Turn 2 starts.
        play.Put(B(1), "1", "1").Put(B(2), "40", "46");
        for (var i = 0; i < 12 && play.State.Turn == 1; i++)
        {
            var next = TurnSequence.LegalCommands(play.State).First(c => c is ActivateModel or EndActivation);
            play.Do(next);
        }
        Assert.Equal(2, play.State.Turn);
        Assert.Equal(DecisionKind.Gear, play.State.Pending!.Kind);
        Assert.NotNull(TurnSequence.Check(play.State, new UseGear(Seat.One, true) { At = P("18", "6") }));
        Assert.NotNull(TurnSequence.Check(play.State, new UseGear(Seat.One, true) { At = P("9", "0.5") }));
        play.Do(new UseGear(Seat.One, true) { At = P("18", "0.5") }, 1, 2);
        Assert.True(play.M(A(1)).Deployed);
        Assert.Equal(P("18", "0.5"), play.M(A(1)).Position);
    }

    [Fact]
    [Trait("Rule", "U230: Flanking: deployed at a battlefield edge at least 8\" from enemies")]
    public void FlankingDeploysAtAnEdge()
    {
        var play = new BoardPlay(1, id => id == A(1) ? Blade with { Gear = Gear.Flanks } : Blade);
        var tried = false;
        for (var i = 0; i < 12 && play.State.Phase != Phase.Activation && !tried; i++)
        {
            if (play.State.Phase == Phase.Deployment && TurnSequence.NextDeployer(play.State) == Seat.One && play.State.Pending is null)
            {
                Assert.Null(TurnSequence.Check(play.State, new PlaceModel(Seat.One, A(1), P("18", "0.5"))));
                Assert.NotNull(TurnSequence.Check(play.State, new PlaceModel(Seat.One, A(1), P("18", "3"))));
                tried = true;
                break;
            }
            play.Do(TurnSequence.LegalCommands(play.State)[0], 6, 1);
        }
        Assert.True(tried);
    }

    [Fact]
    [Trait("Rule", "U230: Cartography & Geometry: up to two models gain INFILTRATOR before deployment")]
    public void CartographyMakesTwoInfiltrators()
    {
        var picks = new Queue<ModelId>([A(2), A(3)]);
        var play = new BoardPlay(3, id => id == A(1) ? Blade with { Gear = Gear.Maps } : Blade).ToActivationAsking(c => new UseGear(Seat.One, true) { Target = picks.Dequeue() });
        Assert.Empty(picks);
        Assert.Equal([A(2), A(3)], play.State.Models.Where(m => play.State.Setup!.ProfileOf(m.Id)!.Traits.HasFlag(ModelTraits.Infiltrator)).Select(m => m.Id));
    }

    [Fact]
    [Trait("Rule", "U231: Broken on the Wheel: Armour 0 and no TOUGH until the first Out of Action, which is No Effect")]
    public void AWalkerBrokenOnTheWheel()
    {
        var walker = new ModelProfile(L("6"), L("0.5"), Length.Zero, armour: -2, hasMeleeWeapon: true) { Gear = Gear.Wheel, Traits = ModelTraits.Tough };
        var play = new BoardPlay(3, id => id == B(1) ? walker : id == B(2) || id == A(2) ? Blade with { Gear = Gear.Breakable } : Blade).ToActivationAsking(c =>
        {
            return new UseGear(Seat.Two, true) { Target = B(2) };
        });
        Assert.Null(play.State.FindModel(B(2)));
        Assert.Equal(0, play.State.Setup!.ProfileOf(B(1))!.Armour);
        play.Put(A(1), "4", "2").Put(B(1), "5.4", "2").Put(A(2), "4", "46").Put(A(3), "24", "46").Put(B(3), "44", "46");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.True(play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 5, 5).Events.OfType<InjuryRolled>().Single().Spared);
        Assert.Equal(ModelStatus.Standing, play.M(B(1)).Status);
        Assert.Equal(walker, play.State.Setup!.ProfileOf(B(1)));
        Assert.False(play.M(B(1)).ToughSpent);
        Assert.Empty(play.State.Wheeled);
    }

    [Fact]
    [Trait("Rule", "U232: Secrets of the Homunculus: a Homunculus within 1\" may take its hit")]
    public void TheHomunculusTakesTheHit()
    {
        var play = Table(Blade, Blade with { Gear = Gear.Homunculist }, bx: "5.4", before: p => p.Put(B(2), "6.6", "2"), rest: Blade with { Gear = Gear.Homunculus });
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(DecisionKind.Bodyguard, play.State.Pending!.Kind);
        Assert.Equal(B(2), play.Do(new GuardHit(Seat.Two, B(2)), 4, 4).Events.OfType<InjuryRolled>().Single().Target);
    }

    [Fact]
    [Trait("Rule", "U233: Whip of God: a friend may be struck; one taken Out of Action gives +1 DICE to the next Morale Check")]
    public void TheWhipOfGod()
    {
        var play = Table(Blade with { Gear = Gear.Whip }, Blade, before: p => p.Put(A(2), "5.4", "2"));
        play.Do(new FightModel(Seat.One, A(1), A(2)), 4, 4, 6, 6);
        Assert.Equal(ModelStatus.OutOfAction, play.M(A(2)).Status);
        Assert.Equal(1, play.State.One.MoraleDice);
        Assert.Equal(1, TurnRules.LeaderDice(play.State, Seat.One));

        play = Table(Blade, Blade, before: p => p.Put(A(2), "5.4", "2"));
        play.Refused(new FightModel(Seat.One, A(1), A(2)), ReasonCode.TargetNotEnemy);
    }

    [Fact]
    [Trait("Rule", "U233: Aura of Sin: within 6\" of it a model is no friend to its side's abilities")]
    public void AnAuraOfSinPartsFriends()
    {
        var healer = Blade with { Rites = Rites.Medicine };
        Action<BoardPlay> near = p => p.Put(A(2), "4", "3.5").Mark(A(2), 3);
        var play = Table(healer, Blade, bx: "9", before: near);
        Assert.Null(TurnSequence.Check(play.State, Act(SelfActionKind.Medicine, A(2))));
        play = Table(healer, Blade with { Perks = Perks.SinAura }, bx: "9", before: near);
        Assert.NotNull(TurnSequence.Check(play.State, Act(SelfActionKind.Medicine, A(2))));
        play = Table(healer, Blade with { Perks = Perks.SinAura }, bx: "14", before: near);
        Assert.Null(TurnSequence.Check(play.State, Act(SelfActionKind.Medicine, A(2))));
    }

    [Fact]
    [Trait("Rule", "U234: Mercy Dog: a Down friend comes along with its Move, at half Movement")]
    public void AMercyDogDragsAFriend()
    {
        var play = Table(Blade with { Rites = Rites.Drag }, Blade, bx: "20", before: p => p.Put(A(2), "4", "3.5").SetStatus(A(2), ModelStatus.Down));
        play.Do(new UseRite(Seat.One, A(1), Rites.Drag) { Target = A(2) });
        Assert.NotNull(TurnSequence.Check(play.State, new MoveModel(Seat.One, A(1), Path(("8", "2")))));
        play.Do(new MoveModel(Seat.One, A(1), Path(("7", "2"))));
        play.Do(new UseGear(Seat.One, true) { At = P("7", "3.5") });
        Assert.Equal(P("7", "3.5"), play.M(A(2)).Position);
        Assert.Equal(ModelStatus.Down, play.M(A(2)).Status);
        Assert.Null(play.State.Dragging);
    }
}
