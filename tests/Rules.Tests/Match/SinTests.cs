using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 SIN MARKERS and Goetic spells (U150, U151): Mortal Suffering turns the BLOOD MARKERS a Court DEMONIC model
// would place on an enemy into SIN MARKERS on itself; Perversion of God's Law lets the opponent take SIN MARKERS off a
// Court DEMONIC model instead of placing BLOOD MARKERS by it; Beacon of Corruption, Totemic and Glory Lost; the spells
// Black Heart, Blood Magic, Raining Blood and Burning Inferno, paid with SIN MARKERS from friendly DEMONIC models.
public class SinTests
{
    private static readonly ModelProfile Demon = Rifleman with { Traits = ModelTraits.Demonic, MortalSuffering = true };
    private static readonly ModelProfile Armoured = new(L("6"), L("0.5"), L("18"), armour: -2);

    private static BoardPlay Ready(Func<ModelId, ModelProfile> profileFor)
    {
        var play = new BoardPlay(2, profileFor).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Mortal Suffering: a Court DEMONIC model's hit places SIN MARKERS on itself instead of BLOOD MARKERS on the enemy")]
    public void ADemonsHitFeedsItsSin()
    {
        var play = Ready(id => id == A(1) ? Demon : Rifleman);
        play.Do(new ActivateModel(Seat.One, A(1)));
        var injury = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 2, 2).Events.OfType<InjuryRolled>().Single();
        Assert.Equal(InjuryOutcome.MinorHit, injury.Result);
        Assert.True(injury.Suffering);
        Assert.Equal(0, play.M(B(1)).BloodMarkers);
        Assert.Equal(1, play.M(A(1)).SinMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Perversion of God's Law: the opponent may take a SIN MARKER off a Court DEMONIC model instead of placing a BLOOD MARKER")]
    public void TheOpponentMayTakeSinInstead()
    {
        var play = Ready(id => id == B(1) ? Demon : Rifleman).Sin(B(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 2, 2);
        Assert.Equal(new PendingDecision(DecisionKind.Perversion, Seat.One), play.State.Pending);
        Assert.Equal(1, play.M(B(1)).BloodMarkers);
        play.Refused(new PervertLaw(Seat.One, 2), ReasonCode.InvalidMarkerCount);
        play.Refused(new PervertLaw(Seat.Two, 1), ReasonCode.NotYourTurn);
        var events = play.Do(new PervertLaw(Seat.One, 1)).Events;
        Assert.Equal(new LawPerverted(B(1), 1), events.OfType<LawPerverted>().Single());
        Assert.Equal(0, play.M(B(1)).BloodMarkers);
        Assert.Equal(1, play.M(B(1)).SinMarkers);
        Assert.Null(play.State.Pending);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Perversion of God's Law: not asked when the model has no SIN MARKERS, and placing the BLOOD MARKERS keeps the SIN")]
    public void PerversionNeedsSin()
    {
        var bare = Ready(id => id == B(1) ? Demon : Rifleman);
        bare.Do(new ActivateModel(Seat.One, A(1)));
        bare.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 2, 2);
        Assert.Null(bare.State.Pending);
        Assert.Equal(1, bare.M(B(1)).BloodMarkers);

        var kept = Ready(id => id == B(1) ? Demon : Rifleman).Sin(B(1), 1);
        kept.Do(new ActivateModel(Seat.One, A(1)));
        kept.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 2, 2);
        kept.Do(new PervertLaw(Seat.One, 0));
        Assert.Equal(1, kept.M(B(1)).BloodMarkers);
        Assert.Equal(1, kept.M(B(1)).SinMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Beacon of Corruption and Totemic: SIN MARKERS gained as the model activates")]
    public void SinGrowsAsDemonsActivate()
    {
        var beacon = Ready(id => id == A(1) ? Demon with { BeaconOfCorruption = true } : Rifleman);
        beacon.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(1, beacon.M(A(1)).SinMarkers);

        var totem = Ready(id => id == A(1) ? Demon : id == A(2) ? Demon with { Totemic = true } : Rifleman).Put(A(2), "5", "2");
        totem.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(1, totem.M(A(1)).SinMarkers);

        var far = Ready(id => id == A(1) ? Demon : id == A(2) ? Demon with { Totemic = true } : Rifleman).Put(A(2), "8", "2");
        far.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(0, far.M(A(1)).SinMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Glory Lost: +1 DICE to Melee Attacks while friends with Glory Lost hold 3 or more SIN MARKERS")]
    public void GloryLostNeedsThreeSin()
    {
        var fiend = new ModelProfile(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { Traits = ModelTraits.Demonic, GloryLost = true };
        var play = Ready(id => id == A(1) || id == A(2) ? fiend : Rifleman).Put(B(1), "5", "2").Sin(A(1), 2).Sin(A(2), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        var blow = play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 4, 4, 1, 1).Events.OfType<MeleeSuccessRolled>().Single();
        Assert.Equal(1, blow.Check.NetDice);

        var short_ = Ready(id => id == A(1) || id == A(2) ? fiend : Rifleman).Put(B(1), "5", "2").Sin(A(1), 2);
        short_.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal(0, short_.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 1, 1).Events.OfType<MeleeSuccessRolled>().Single().Check.NetDice);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Black Heart: cast before its own Success Roll for 1 SIN MARKER, +1 DICE; paid by a friendly DEMONIC model")]
    public void BlackHeartAddsADie()
    {
        var play = Ready(id => id == A(1) ? Demon with { BlackHeart = true } : id == A(2) ? Demon : Rifleman).Sin(A(2), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)));
        Assert.Equal(new PendingDecision(DecisionKind.CastSpell, Seat.One), play.State.Pending);
        var events = play.Do(new CastSpell(Seat.One), 1, 4, 4, 2, 2).Events;
        Assert.Equal(new[] { new SinPayment(A(2), 1) }, events.OfType<SpellCast>().Single().Paid.ToArray());
        Assert.Equal(1, events.OfType<RangedSuccessRolled>().Single().Check.NetDice);
        Assert.Equal(0, play.M(A(2)).SinMarkers);
        // The hit's BLOOD MARKER became a SIN MARKER on A1 (Mortal Suffering).
        Assert.Equal(1, play.M(A(1)).SinMarkers);
        Assert.Contains(SpellKind.BlackHeart, play.State.SpellsCast);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Black Heart: not cast when declined, and not offered with no SIN MARKERS to pay")]
    public void BlackHeartCanBeDeclinedAndNeedsSin()
    {
        var play = Ready(id => id == A(1) ? Rifleman with { Traits = ModelTraits.Demonic, BlackHeart = true } : Rifleman).Sin(A(1), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)));
        var events = play.Do(new DeclineSpell(Seat.One), 1, 1).Events;
        Assert.Equal(new SpellDeclined(A(1), SpellKind.BlackHeart), events.OfType<SpellDeclined>().Single());
        Assert.Equal(0, events.OfType<RangedSuccessRolled>().Single().Check.NetDice);
        Assert.Equal(1, play.M(A(1)).SinMarkers);

        var none = Ready(id => id == A(1) ? Rifleman with { Traits = ModelTraits.Demonic, BlackHeart = true } : Rifleman);
        none.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Single(none.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1).Events.OfType<RangedSuccessRolled>());
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Blood Magic: cast before its attack's Injury Roll for 1 SIN MARKER, +1 INJURY DICE")]
    public void BloodMagicAddsAnInjuryDie()
    {
        var play = Ready(id => id == A(1) ? Rifleman with { Traits = ModelTraits.Demonic, BloodMagic = true } : Rifleman).Sin(A(1), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(new PendingDecision(DecisionKind.CastSpell, Seat.One), play.State.Pending);
        var injury = play.Do(new CastSpell(Seat.One), 1, 2, 2).Events.OfType<InjuryRolled>().Single();
        Assert.Equal(1, injury.Injury.NetDice);
        Assert.Equal(0, play.M(A(1)).SinMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Raining Blood: 1 BLOOD MARKER on each of as many enemies within 18\" as SIN MARKERS paid, once per activation")]
    public void RainingBloodMarksEnemiesInReach()
    {
        var play = Ready(id => id == A(1) ? Demon with { RainingBlood = true } : Rifleman).Sin(A(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new RainBlood(Seat.One, A(1), [B(1), B(2)]), ReasonCode.NotACandidate);
        play.Refused(new RainBlood(Seat.One, A(1), [A(2)]), ReasonCode.NotACandidate);
        var events = play.Do(new RainBlood(Seat.One, A(1), [B(1)])).Events;
        Assert.Equal(new SpellCast(A(1), SpellKind.RainingBlood, 1, [new SinPayment(A(1), 1)]), events.OfType<SpellCast>().Single());
        Assert.Equal(1, play.M(B(1)).BloodMarkers);
        Assert.Equal(1, play.M(A(1)).SinMarkers);
        play.Refused(new RainBlood(Seat.One, A(1), [B(1)]), ReasonCode.SpellNotReady);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Raining Blood: refused when friendly DEMONIC models hold too few SIN MARKERS")]
    public void RainingBloodNeedsTheSin()
    {
        var play = Ready(id => id == A(1) ? Demon with { RainingBlood = true } : Rifleman);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new RainBlood(Seat.One, A(1), [B(1)]), ReasonCode.SpellNotReady);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Burning Inferno: 2 SIN MARKERS give BLAST 2\", FIRE and ARMOUR PIERCING; a Cast Spell ACTION, not a Shoot ACTION")]
    public void InfernoWithTwoSinPiercesArmour()
    {
        var play = Ready(id => id == A(1) ? Rifleman with { Traits = ModelTraits.Demonic, BurningInferno = true } : Armoured).Sin(A(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)) { Weapon = ModelProfile.InfernoWeapon + 1 }, 4, 4, 1, 1).Events;
        Assert.Equal(2, events.OfType<SpellCast>().Single().Cost);
        Assert.Equal(-1, events.OfType<InjuryRolled>().Single().Injury.Modifier);
        Assert.Equal(1, events.OfType<InjuryRolled>().Single().ExtraMarkers);
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.Inferno));
        Assert.False(play.State.Actions.HasFlag(ActionsTaken.Shoot));
        Assert.Equal(0, play.M(A(1)).SinMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Burning Inferno: 3 SIN MARKERS give BLAST 3\" and IGNORE ARMOUR against the model hit directly")]
    public void InfernoWithThreeSinIgnoresArmour()
    {
        var play = Ready(id => id == A(1) ? Rifleman with { Traits = ModelTraits.Demonic, BurningInferno = true } : Armoured).Sin(A(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new Shoot(Seat.One, A(1), B(1)) { Weapon = ModelProfile.InfernoWeapon + 2 }, ReasonCode.SpellNotReady);

        var paid = Ready(id => id == A(1) ? Rifleman with { Traits = ModelTraits.Demonic, BurningInferno = true } : Armoured).Sin(A(1), 3);
        paid.Do(new ActivateModel(Seat.One, A(1)));
        var events = paid.Do(new Shoot(Seat.One, A(1), B(1)) { Weapon = ModelProfile.InfernoWeapon + 2 }, 4, 4, 1, 1).Events;
        Assert.Equal(0, events.OfType<InjuryRolled>().Single().Injury.Modifier);
        Assert.Equal(0, paid.M(A(1)).SinMarkers);
    }
}
