using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// U154: Alchemical Fire (rules 1.1 changelog): the bearer's attacks and burns are not affected by NEGATE FIRE.
public class AlchemicalFireTests
{
    private static readonly ModelProfile Armoured = new(L("6"), L("0.5"), L("18"), armour: -2, hasMeleeWeapon: true);

    [Fact]
    [Trait("Rule", "U154 Alchemical Fire: FIRE places its extra BLOOD MARKER even on a NEGATE FIRE target")]
    public void FireIgnoresNegateFire()
    {
        var gun = new ModelProfile(L("6"), L("0.5"), L("18")) { RangedWeaponKeywords = WeaponKeywords.Fire | WeaponKeywords.Gas };
        var fireproof = Armoured with { Negates = WeaponKeywords.Fire | WeaponKeywords.Gas };
        Assert.Equal(0, AttackDice.ExtraMarkers(gun, AttackKind.Ranged, fireproof));
        Assert.Equal(1, AttackDice.ExtraMarkers(gun with { AlchemicalFire = true }, AttackKind.Ranged, fireproof));

        var play = new BoardPlay(1, id => id.Value.StartsWith('A') ? gun with { AlchemicalFire = true } : fireproof).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "12", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var injury = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1).Events.OfType<InjuryRolled>().Single();
        Assert.Equal(1, injury.ExtraMarkers);
        Assert.Equal(1, play.M(B(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U154 Alchemical Fire: a Crown of Hellfire's burn reaches a NEGATE FIRE model")]
    public void BurnsIgnoreNegateFire()
    {
        var play = new BoardPlay(1, id => id == A(1) ? Brawler with { BurnsAtActivationEnd = true, AlchemicalFire = true } : Brawler with { Negates = WeaponKeywords.Fire }).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5.1", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Equal([B(1)], play.Do(new EndActivation(Seat.One)).Events.OfType<BloodMarkersPlaced>().Single().Targets.ToArray());
    }
}
