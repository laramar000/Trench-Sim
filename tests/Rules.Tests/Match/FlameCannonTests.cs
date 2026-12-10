using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U160: the Flame Cannon (Warbands p. 77, rules 1.1): no Success Roll; a straight 12" line from the firer, stopped by
// terrain taller than it; an Injury Roll for every other model it touches; the firer's own models within 1" of an enemy
// it hits are hit too, as with BLAST.
public class FlameCannonTests
{
    private static readonly ModelProfile Bull = new(Rifleman.Movement, Rifleman.BaseRadius, Length.FromInches(12), 0, 0, true, 0) { FlameWeapon = 1 };

    private static BoardPlay Ready(Scenario? scenario = null)
    {
        var play = new BoardPlay(3, id => id == A(1) ? Bull : Rifleman, scenario: scenario).ToActivation();
        // On the line (y 2): B1 at 10, B2 at 14; B3 beyond its 12" reach; A2 beside B1, off the line; A3 far away.
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "14", "2").Put(B(3), "18", "2")
            .Put(A(2), "10", "3.3").Put(A(3), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U160 Flame Cannon: no Success Roll; every model the 12\" line touches, and friends within 1\" of a hit enemy")]
    public void TheLineHitsWhatItTouches()
    {
        var play = Ready();
        var events = play.Do(new ShootPoint(Seat.One, A(1), P("20", "2")) { Weapon = 0 }, 4, 4, 4, 4, 4, 4).Events;
        Assert.DoesNotContain(events, e => e is PointSuccessRolled or RangedSuccessRolled);
        Assert.Equal([A(2), B(1), B(2)], events.OfType<PointBlastHit>().Single().Hit.ToArray());
        Assert.Equal(3, events.OfType<InjuryRolled>().Count());
        Assert.Equal(ModelStatus.Standing, play.M(B(3)).Status);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
    }

    [Fact]
    [Trait("Rule", "U160 Flame Cannon: the line stops at terrain taller than the firer, not at lower terrain")]
    public void TallTerrainStopsTheLine()
    {
        var wall = new TerrainBlock("wall", F("12", "0", "12.5", "6"), TerrainProfile.Wall, TerrainKind.Impassable);
        var play = Ready(MeleePlay.WithTerrain(wall));
        var events = play.Do(new ShootPoint(Seat.One, A(1), P("20", "2")) { Weapon = 0 }, 4, 4, 4, 4).Events;
        Assert.Equal([A(2), B(1)], events.OfType<PointBlastHit>().Single().Hit.ToArray());

        var low = new TerrainBlock("low", F("12", "0", "12.5", "6"), TerrainProfile.Cover);
        var over = Ready(MeleePlay.WithTerrain(low));
        var through = over.Do(new ShootPoint(Seat.One, A(1), P("20", "2")) { Weapon = 0 }, 4, 4, 4, 4, 4, 4).Events;
        Assert.Contains(B(2), through.OfType<PointBlastHit>().Single().Hit);
    }

    [Fact]
    [Trait("Rule", "U160 Flame Cannon: aimed at a point (its direction), never at a model; a line touching nobody hits nobody")]
    public void ItIsAimedAtAPoint()
    {
        var play = Ready();
        play.Refused(new Shoot(Seat.One, A(1), B(1)), ReasonCode.NotACandidate);
        play.Refused(new ShootPoint(Seat.One, A(1), P("4", "2")) { Weapon = 0 }, ReasonCode.NotACandidate);
        var events = play.Do(new ShootPoint(Seat.One, A(1), P("4", "20")) { Weapon = 0 }).Events;
        Assert.Empty(events.OfType<PointBlastHit>().Single().Hit);
        play.Refused(new ShootPoint(Seat.One, A(1), P("20", "2")) { Weapon = 0 }, ReasonCode.ActionAlreadyTaken);
    }
}
