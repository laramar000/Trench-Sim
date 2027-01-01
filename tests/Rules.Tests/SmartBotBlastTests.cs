using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.State;
using Rules.Tests.Match;
using Sim;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests;

// The computer player aims a BLAST at a point (U105) when that catches the enemy better than a shot at one model.
public class SmartBotBlastTests
{
    private static readonly ModelProfile Mortar = new(L("6"), L("0.5"), L("18")) { RangedWeaponBlast = 3 };

    // A1 has the weapon under test and is activated. The scenes run along the south edge, clear of the map's terrain.
    private static BoardPlay Scene(ModelProfile attacker, int perSide = 2)
    {
        var play = new BoardPlay(perSide, id => id == A(1) ? attacker : Rifleman).ToActivation();
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    private static List<Command> Proposed(MatchState state) => new SmartBot(Seat.One, 5).Propose(state).ToList();

    private static ModelId[] Caught(BoardPlay play, ShootPoint shot) => [.. TurnSequence.BlastHitsAt(play.State, shot.Attacker, shot.At, shot.Weapon)];

    [Fact]
    public void ItAimsBetweenTwoEnemiesThatNoShotAtOneOfThemCatches()
    {
        var play = Scene(Mortar).Put(A(1), "7", "2").Put(B(1), "12", "2").Put(B(2), "18", "2").Put(A(2), "2", "30");
        Assert.Equal([B(1)], TurnSequence.BlastHits(play.State, A(1), B(1)).ToArray());
        Assert.Equal([B(2)], TurnSequence.BlastHits(play.State, A(1), B(2)).ToArray());

        var proposed = Proposed(play.State);
        var first = proposed.First(c => c is Shoot or ShootPoint);
        var aimed = Assert.IsType<ShootPoint>(first);
        Assert.Equal([B(1), B(2)], Caught(play, aimed));
        Assert.Null(TurnSequence.Check(play.State, aimed));
        // The same seed and state, the same attacks in the same order.
        Assert.Equal(proposed.Where(c => c is Shoot or ShootPoint), Proposed(play.State).Where(c => c is Shoot or ShootPoint));
    }

    [Fact]
    public void ItAimsOffItsTargetToSpareItsOwn()
    {
        var play = Scene(Mortar, 3).Put(A(1), "10", "2").Put(B(1), "20", "2").Put(A(2), "22.5", "2").Put(A(3), "17.5", "2")
            .Put(B(2), "30", "30").Put(B(3), "30", "20");
        Assert.Equal(3, TurnSequence.BlastHits(play.State, A(1), B(1)).Count);

        var proposed = Proposed(play.State);
        Assert.Equal([B(1)], Caught(play, Assert.IsType<ShootPoint>(proposed.First(c => c is Shoot or ShootPoint))));
        // Never a point that catches more of its own than of the enemy.
        Assert.All(proposed.OfType<ShootPoint>(), shot => Assert.True(Caught(play, shot).Count(id => id.Value[0] == 'A') <= 1));
    }

    [Fact]
    public void ItAimsABurningInfernoAtAPointToo()
    {
        var caster = Rifleman with { Traits = ModelTraits.Demonic, BurningInferno = true };
        var play = Scene(caster).Sin(A(1), 3).Put(A(1), "7", "2").Put(B(1), "12", "2").Put(B(2), "18", "2").Put(A(2), "2", "30");

        var aimed = Proposed(play.State).OfType<ShootPoint>().First();
        Assert.Equal(ModelProfile.InfernoWeapon + 2, aimed.Weapon);
        Assert.Equal([B(1), B(2)], Caught(play, aimed));
    }

    // A Punt Gun has BLAST only once it is overcharged (U207): the point aim uses that radius.
    [Fact]
    public void ItAimsAnOverchargedPuntGunAtAPoint()
    {
        var punt = Rifleman with { RangedWeaponKeywords = WeaponKeywords.Overcharges, Rites = Rites.Overdrive, Traits = ModelTraits.NegateHeavy };
        var play = Scene(punt).Put(A(1), "7", "2").Put(B(1), "12", "2").Put(B(2), "18", "2").Put(A(2), "2", "30");
        Assert.DoesNotContain(Proposed(play.State), c => c is ShootPoint);
        play.Do(new UseRite(Seat.One, A(1), Rites.Overdrive));

        var aimed = Proposed(play.State).OfType<ShootPoint>().First();
        Assert.Equal([B(1), B(2)], Caught(play, aimed));
        Assert.Null(TurnSequence.Check(play.State, aimed));
    }

    // Rules 1.1: a grenade is thrown at a model, never at a point.
    [Fact]
    public void ItNeverAimsAGrenadeAtAPoint()
    {
        var grenadier = Rifleman with { Grenade = new Weapon(L("12")) { Blast = 3 } };
        var play = Scene(grenadier).Put(A(1), "7", "2").Put(B(1), "12", "2").Put(B(2), "18", "2").Put(A(2), "2", "30");

        var proposed = Proposed(play.State);
        Assert.Contains(proposed, c => c is Shoot { Weapon: ModelProfile.GrenadeWeapon });
        Assert.DoesNotContain(proposed, c => c is ShootPoint);
    }
}
