using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U157: the Alchemist's Elemental Change ACTION (Warbands p. 82, rules 1.1): a Risky Success Roll at +1 DICE; on a
// Success the FIRE, GAS or SHRAPNEL its Mastery of the Elements gave its weapons becomes one of the other two.
public class ElementalChangeTests
{
    private static readonly ModelProfile Armoured = new(L("6"), L("0.5"), L("18"), armour: -2, hasMeleeWeapon: true);

    // FIRE from Mastery on its gun (slot 1), its melee weapon had FIRE itself (slot 2 not set).
    private static readonly ModelProfile Alchemist = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true)
    {
        RangedWeaponKeywords = WeaponKeywords.Fire,
        MeleeWeaponKeywords = WeaponKeywords.Fire,
        Element = WeaponKeywords.Fire,
        ElementSlots = 1,
        ElementalChange = true,
    };

    private static BoardPlay Ready(ModelProfile? target = null)
    {
        var play = new BoardPlay(1, id => id.Value.StartsWith('A') ? Alchemist : target ?? Armoured).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "12", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    private static TakeSelfAction To(SelfActionKind kind) => new(Seat.One, A(1), kind);

    [Fact]
    [Trait("Rule", "U157 Elemental Change: a Risky roll at +1 DICE; on a Success the element becomes GAS")]
    public void ASuccessSwitchesTheElement()
    {
        var play = Ready();
        var rolled = play.Do(To(SelfActionKind.ElementGas), 6, 6, 1).Events.OfType<SelfActionRolled>().Single();
        Assert.Equal((true, true, 1), (rolled.Succeeded, rolled.Check.Risky, rolled.Check.NetDice));
        Assert.Equal(WeaponKeywords.Gas, play.M(A(1)).Element);

        // The gun had FIRE from Mastery: now GAS only. The melee weapon had FIRE itself: it keeps FIRE and gains GAS.
        var gun = Reducer.Elemental(play.State, A(1), AttackKind.Ranged, 0);
        Assert.Equal(WeaponKeywords.Gas, gun.RangedWeaponKeywords);
        Assert.Equal(WeaponKeywords.Fire | WeaponKeywords.Gas, gun.MeleeWeaponKeywords);

        // Once per activation.
        play.Refused(To(SelfActionKind.ElementShrapnel), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "U157 Elemental Change: only to one of the other two elements")]
    public void ItCannotSwitchToItsOwnElement()
    {
        Ready().Refused(To(SelfActionKind.ElementFire), ReasonCode.InvalidChoice);
        var other = new BoardPlay(1, id => Armoured).ToActivation();
        other.Put(A(1), "4", "2").Put(B(1), "12", "2");
        other.Do(new ActivateModel(Seat.One, A(1)));
        other.Refused(To(SelfActionKind.ElementGas), ReasonCode.NoSuchAction);
    }

    [Fact]
    [Trait("Rule", "U157 Elemental Change: a failed Risky roll changes nothing and ends the activation")]
    public void AFailureChangesNothing()
    {
        var play = Ready();
        Assert.False(play.Do(To(SelfActionKind.ElementGas), 3, 3, 1).Events.OfType<SelfActionRolled>().Single().Succeeded);
        Assert.Equal(WeaponKeywords.None, play.M(A(1)).Element);
        Assert.True(play.State.MustEndActivation || play.State.ActiveModel is null);
    }

    [Fact]
    [Trait("Rule", "U157 Elemental Change: the attacks after it carry the new element (GAS against NEGATE FIRE)")]
    public void TheNewElementPlacesItsMarker()
    {
        var play = Ready(Armoured with { Negates = WeaponKeywords.Fire });
        play.Do(To(SelfActionKind.ElementGas), 6, 6, 1);
        var injury = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1).Events.OfType<InjuryRolled>().Single();
        Assert.Equal(1, injury.ExtraMarkers);
    }
}
