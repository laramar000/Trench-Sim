using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U200): what abilities, upgrades and battlekit do beyond a profile's numbers (Perks), and the weapons' own rules.
public class PerkTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("24"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Length.Zero, hasMeleeWeapon: true);

    private static BoardPlay Duel(ModelProfile attacker, ModelProfile target, string bx = "12", Action<BoardPlay>? before = null)
    {
        var play = new BoardPlay(3, id => id.Value.StartsWith('A') ? attacker : target).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), bx, "2").Put(A(2), "20", "46").Put(A(3), "24", "46").Put(B(2), "40", "46").Put(B(3), "44", "46");
        before?.Invoke(play);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    // A command with dice to spare: only what it does first is looked at.
    private static IReadOnlyList<GameEvent> Try(BoardPlay play, Command command) =>
        TurnSequence.Decide(play.State, command, new FixedDice([4, 4, 4, 4, 1, 1, 1, 1, .. Enumerable.Repeat(1, 20)])).Events;

    private static ModelProfile Gun(WeaponKeywords k) => Rifle with { RangedWeaponKeywords = k };
    private static ModelProfile Sword(WeaponKeywords k) => Blade with { MeleeWeaponKeywords = k };

    private static int ShotDice(ModelProfile shooter, ModelProfile target) =>
        Try(Duel(shooter, target), new Shoot(Seat.One, A(1), B(1))).OfType<RangedSuccessRolled>().Single().Check.NetDice;

    private static int FightDice(ModelProfile fighter, ModelProfile target) =>
        Try(Duel(fighter, target, "5.1"), new FightModel(Seat.One, A(1), B(1))).OfType<MeleeSuccessRolled>().Single().Check.NetDice;

    private static InjuryRolled Hurt(ModelProfile shooter, ModelProfile target, params int[] dice) =>
        Duel(shooter, target).Do(new Shoot(Seat.One, A(1), B(1)), dice).Events.OfType<InjuryRolled>().Single();

    [Theory]
    [InlineData(Perks.Whirling, -1)]
    [InlineData(Perks.Blurred, -1)]
    [InlineData(Perks.Hypnotic, 0)]
    [Trait("Rule", "U200: dice off Ranged Attacks at the model, or near it")]
    public void ShotsAtSomeModelsHaveFewerDice(Perks perk, int less) =>
        Assert.Equal(ShotDice(Rifle, Rifle) + less, Try(Duel(Rifle, Rifle with { Perks = perk }), new Shoot(Seat.One, A(1), B(1))).OfType<RangedSuccessRolled>().Single().Check.NetDice);

    [Fact]
    [Trait("Rule", "U200: Hypnotic Eyes, Temporal Fugue in melee; a Sightless or CULT model does not look")]
    public void SomeModelsAreHarderToFight()
    {
        var plain = FightDice(Blade, Blade);
        Assert.Equal(plain - 1, FightDice(Blade, Blade with { Perks = Perks.Hypnotic }));
        Assert.Equal(plain, FightDice(Blade with { Perks = Perks.Sightless }, Blade with { Perks = Perks.Hypnotic }));
        Assert.Equal(plain, FightDice(Blade with { Traits = ModelTraits.Cult }, Blade with { Perks = Perks.Hypnotic }));
        Assert.Equal(plain - 1, FightDice(Blade, Blade with { Perks = Perks.Blurred }));
        Assert.Equal(plain, FightDice(Blade, Blade with { Perks = Perks.Whirling }));
    }

    [Fact]
    [Trait("Rule", "U200: Homunculus Bird: a Melee Attack at the bearer is Risky; Maddening Buzzing: every roll near the bearer is")]
    public void SomeRollsAreRisky()
    {
        bool Risky(Perks p) => Duel(Blade, Blade with { Perks = p }, "5.1").Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 1, 1).Events.OfType<MeleeSuccessRolled>().Single().Check.Risky;
        Assert.False(Risky(Perks.None));
        Assert.True(Risky(Perks.BirdWarded));
        Assert.True(Risky(Perks.Buzzing));
        // Unholy Hymns: -1 DICE within 8".
        Assert.Equal(FightDice(Blade, Blade) - 1, FightDice(Blade, Blade with { Perks = Perks.UnholyHymns }));
    }

    [Fact]
    [Trait("Rule", "U200: fire, gas and shrapnel protection, Semi-corporeal, Wailing Wire on the Injury Roll")]
    public void InjuryDiceFromTheTarget()
    {
        int Net(ModelProfile gun, Perks p) => Try(Duel(gun, Rifle with { Perks = p }), new Shoot(Seat.One, A(1), B(1))).OfType<InjuryRolled>().Single().Injury.NetDice;
        Assert.Equal(-1, Net(Gun(WeaponKeywords.Fire), Perks.FireProofed));
        Assert.Equal(0, Net(Gun(WeaponKeywords.Fire), Perks.GasProofed));
        Assert.Equal(-1, Net(Gun(WeaponKeywords.Fire | WeaponKeywords.Gas), Perks.FireProofed | Perks.GasProofed));
        Assert.Equal(-1, Net(Gun(WeaponKeywords.Shrapnel), Perks.ShrapnelProofed));
        Assert.Equal(-1, Net(Rifle, Perks.SemiCorporeal));
    }

    [Fact]
    [Trait("Rule", "U200: Machine Armour: a Down result is a Minor Hit")]
    public void ASteadfastModelIsNotTakenDown()
    {
        var hit = Hurt(Rifle, Rifle with { Perks = Perks.Steadfast }, 4, 4, 4, 4);
        Assert.Equal(InjuryOutcome.Down, hit.Injury.Outcome);
        Assert.Equal(InjuryOutcome.MinorHit, hit.Result);
    }

    [Fact]
    [Trait("Rule", "U200: Berserker and Wrath of God never have BLOOD MARKERS")]
    public void AModelThatNeverBleedsKeepsNoMarkers()
    {
        var play = Duel(Rifle, Rifle with { Perks = Perks.NeverBleeds });
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 2);
        Assert.Equal(0, play.M(B(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U200: FLAMETHROWER: the attack is a Success with no roll")]
    public void AFlamethrowerDoesNotRollToHit()
    {
        var play = Duel(Gun(WeaponKeywords.Flamethrower), Rifle);
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 2).Events;
        Assert.True(events.OfType<RangedSuccessRolled>().Single().Check.Automatic);
        Assert.Equal(InjuryOutcome.MinorHit, events.OfType<InjuryRolled>().Single().Injury.Outcome);
    }

    [Fact]
    [Trait("Rule", "U200: Gavel of Justice: 1 more marker, 2 on a CULT, DEMONIC or HERETIC model; Coin Hammer; Anti-Tank Hammer")]
    public void WeaponsThatPlaceMarkers()
    {
        BoardPlay Hit(WeaponKeywords k, ModelTraits t = ModelTraits.None)
        {
            var play = Duel(Sword(k), Blade with { Traits = t }, "5.1");
            play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 1, 2);
            return play;
        }
        Assert.Equal(1, Hit(WeaponKeywords.None).M(B(1)).BloodMarkers);
        Assert.Equal(2, Hit(WeaponKeywords.Condemns).M(B(1)).BloodMarkers);
        Assert.Equal(3, Hit(WeaponKeywords.Condemns, ModelTraits.Heretic).M(B(1)).BloodMarkers);
        Assert.Equal(1, Hit(WeaponKeywords.Pays).M(A(1)).BlessingMarkers);
        Assert.Equal(1, Hit(WeaponKeywords.Recoils).M(A(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U200: Trench Mortar: nothing within 6\"; a weapon used once per game")]
    public void SomeWeaponsCannotAlwaysShoot()
    {
        var near = Duel(Gun(WeaponKeywords.Minimum), Rifle, "9");
        Assert.Equal(ReasonCode.TargetOutOfRange, TurnSequence.Decide(near.State, new Shoot(Seat.One, A(1), B(1)), new FixedDice()).Rejection!.Code);
        var once = Duel(Gun(WeaponKeywords.Once), Rifle);
        once.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        Assert.Equal(1, once.M(A(1)).WeaponsSpent);
        Assert.Equal(ActionLimits.SpentText, ActionLimits.ShootExcluded(once.State, A(1)));
    }

    [Fact]
    [Trait("Rule", "U200: REGENERATE and Blessed Stigmata as the model activates; Disease Carrier on an enemy beside the bearer")]
    public void MarkersAsAModelActivates()
    {
        var play = Duel(Blade with { Perks = Perks.Regenerates | Perks.Stigmata }, Blade, "5.1", p => p.Mark(A(1), 2));
        Assert.Equal((1, 1), (play.M(A(1)).BloodMarkers, play.M(A(1)).BlessingMarkers));
        Assert.True(Duel(Blade, Blade with { Perks = Perks.DiseaseCarrier }, "5.1").M(A(1)).InfectionMarkers > 0);
        Assert.Equal(0, Duel(Blade, Blade with { Perks = Perks.DiseaseCarrier }, "8").M(A(1)).InfectionMarkers);
    }

    [Fact]
    [Trait("Rule", "U200: Barbed Embrace stops a Retreat; no Dash; a slow Dash of at most 3\"")]
    public void SomeMovesAreRefused()
    {
        var held = Duel(Blade, Blade with { Perks = Perks.Embrace }, "5.1");
        Assert.Equal(PerkRules.EmbraceText, TurnSequence.Decide(held.State, new RetreatModel(Seat.One, A(1), [P("1", "2")]), new FixedDice()).Rejection!.Text);
        Rejection? Dash(Perks p, string x) => TurnSequence.Decide(Duel(Blade with { Perks = p }, Blade, "30").State, new DashModel(Seat.One, A(1), [P(x, "2")]), new FixedDice(4, 4, 4)).Rejection;
        Assert.Null(Dash(Perks.None, "8"));
        Assert.NotNull(Dash(Perks.NoDash, "5"));
        Assert.NotNull(Dash(Perks.SlowDash, "8"));
        Assert.Null(Dash(Perks.SlowDash, "7"));
    }

    [Fact]
    [Trait("Rule", "U202: FLYING: over a model in the way, but not onto one")]
    public void AFlyingModelGoesOverOthers()
    {
        var over = new MoveModel(Seat.One, A(1), [P("8", "2")]);
        Assert.Null(TurnSequence.Decide(Duel(Blade with { Perks = Perks.Flying }, Blade, "6.5").State, new MoveModel(Seat.One, A(1), [P("9", "2")]), new FixedDice()).Rejection);
        Assert.NotNull(TurnSequence.Decide(Duel(Blade, Blade, "6.5").State, new MoveModel(Seat.One, A(1), [P("9", "2")]), new FixedDice()).Rejection);
        Assert.NotNull(TurnSequence.Decide(Duel(Blade with { Perks = Perks.Flying }, Blade, "20", p => p.Put(A(2), "8", "2")).State, over, new FixedDice()).Rejection);
    }

    [Fact]
    [Trait("Rule", "U200: perks and own weapon rules are hashed only when set")]
    public void PerksAreHashedOnlyWhenSet()
    {
        Assert.DoesNotContain("perks=", StateHash.Canonical(Duel(Rifle, Rifle).State), StringComparison.Ordinal);
        Assert.Contains("perks=Whirling", StateHash.Canonical(Duel(Rifle, Rifle with { Perks = Perks.Whirling }).State), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "U203: AUTOMATIC: up to X Ranged Attacks, one after another, at targets within 6\" of each other")]
    public void AnAutomaticWeaponShootsOn()
    {
        var play = Duel(Gun(WeaponKeywords.Automatic3), Rifle, "12", p => p.Put(B(2), "15", "2").Put(B(3), "22", "2"));
        play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        Assert.Equal(2, play.State.Volley!.Left);
        Assert.Equal(ActionLimits.VolleyTargetText, TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(3)), new FixedDice()).Rejection!.Text);
        play.Do(new Shoot(Seat.One, A(1), B(2)), 1, 1);
        play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        Assert.Null(play.State.Volley);
        Assert.Equal(ReasonCode.ActionAlreadyTaken, TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(1)), new FixedDice()).Rejection!.Code);
    }

    [Fact]
    [Trait("Rule", "U203: with RELOAD only the next attack is left; any other ACTION ends an AUTOMATIC weapon's attacks, not a Submachine Gun's")]
    public void WhatEndsTheAttacks()
    {
        var move = new MoveModel(Seat.One, A(1), [P("5", "2")]);
        var heavy = Duel(Gun(WeaponKeywords.Automatic2 | WeaponKeywords.Reload), Rifle);
        heavy.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        Assert.Equal(A(1), heavy.State.ActiveModel);
        Assert.Equal(ActionLimits.VolleyReloadText, TurnSequence.Decide(heavy.State, move, new FixedDice()).Rejection!.Text);
        heavy.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        Assert.NotEqual(A(1), heavy.State.ActiveModel);

        var rifle = Duel(Gun(WeaponKeywords.Automatic2), Rifle);
        rifle.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        rifle.Do(move);
        Assert.Null(rifle.State.Volley);

        var smg = Duel(Gun(WeaponKeywords.Twice), Rifle);
        smg.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        smg.Do(move);
        smg.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        Assert.Null(smg.State.Volley);
    }

    [Fact]
    [Trait("Rule", "U203: an Automatic Rifle's two attacks are at the same model")]
    public void AnAutomaticRifleKeepsToOneTarget()
    {
        var play = Duel(Gun(WeaponKeywords.Automatic2 | WeaponKeywords.SameTarget), Rifle, "12", p => p.Put(B(2), "14", "2"));
        play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        Assert.Equal(ActionLimits.SameTargetText, TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(2)), new FixedDice()).Rejection!.Text);
        Assert.Null(TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(1)), new FixedDice(1, 1)).Rejection);
    }
}
