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

// Rules 1.1 (U131): PISTOL in a Fight or a free strike makes a single Ranged Attack at the target within 1": the Ranged
// Characteristic, and none of the melee-only modifiers (FEAR, BLOCK).
public class PistolTests
{
    // Ranged -1 DICE, Melee +1 DICE: before 1.1 the better (+1) was used; now the Ranged (-1).
    private static readonly ModelProfile Pistoleer = new(L("6"), L("0.5"), L("12"))
    {
        RangedAlsoMelee = true,
        RangedWeaponKeywords = WeaponKeywords.Pistol,
        RangedDice = -1,
        MeleeDice = 1,
    };

    private static BoardPlay Duel(ModelProfile a, ModelProfile b)
    {
        var play = new BoardPlay(1, id => id == A(1) ? a : b).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5.1", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "PISTOL, rules 1.1 (U131): the attack in a Fight uses the Ranged Characteristic")]
    public void APistolInMeleeUsesTheRangedCharacteristic()
    {
        Assert.Equal(-1, Pistoleer.MeleeCharacteristicUsed);
        Assert.Equal(-1, Pistoleer.MeleeAttackDice);
        var play = Duel(Pistoleer, Brawler);
        var rolled = play.Do(new FightModel(Seat.One, A(1), B(1)), 6, 6, 1, 1, 1).Events.OfType<MeleeSuccessRolled>().Single();
        Assert.Equal(-1, rolled.Check.NetDice);
        // A blade keeps the Melee Characteristic.
        Assert.Equal(1, (Brawler with { MeleeDice = 1, RangedDice = -1 }).MeleeCharacteristicUsed);
    }

    [Fact]
    [Trait("Rule", "PISTOL, rules 1.1 (U131): FEAR and BLOCK, which are about Melee Attacks, do not touch a pistol's attack")]
    public void FearAndBlockDoNotTouchAPistolsAttack()
    {
        var fearsome = Brawler with { Traits = ModelTraits.Fear };
        var play = Duel(Pistoleer, fearsome);
        Assert.False(Board.Fears(play.State, A(1), B(1)));
        Assert.False(play.Do(new FightModel(Seat.One, A(1), B(1)), 6, 6, 1, 1, 1).Events.OfType<MeleeAttackDeclared>().Single().Fear);

        var blade = Duel(Brawler, fearsome);
        Assert.True(Board.Fears(blade.State, A(1), B(1)));
        Assert.True(blade.Do(new FightModel(Seat.One, A(1), B(1)), 6, 6, 1, 1, 1).Events.OfType<MeleeAttackDeclared>().Single().Fear);

        // A forged pistol attack that claims FEAR is refused.
        var again = Duel(Pistoleer, fearsome);
        Assert.Throws<InvalidEventException>(() => Reducer.Apply(again.State, new MeleeAttackDeclared(A(1), B(1), false, null) { Fear = true }));
        Reducer.Apply(again.State, new MeleeAttackDeclared(A(1), B(1), false, null));
    }
}
