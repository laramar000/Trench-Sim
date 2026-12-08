using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 PILGRIM (U138): a PILGRIM model without ELITE must Dash towards an enemy model it can see (it ends nearer to
// one); with none in sight it moves freely. Path of Righteousness: a friend with it within 6" lifts the limit.
public class PilgrimDashTests
{
    private static readonly ModelProfile Pilgrim = Rifleman with { Traits = ModelTraits.Pilgrim };
    private static readonly ModelProfile ElitePilgrim = Rifleman with { Traits = ModelTraits.Pilgrim | ModelTraits.Elite };
    private static readonly ModelProfile Castigator = Rifleman with { Traits = ModelTraits.Pilgrim | ModelTraits.Elite, PathOfRighteousness = true };

    // A1 at (4, 2), the enemies at (12, 2) and (13, 2); A2 at (4, a2Y).
    private static BoardPlay Ready(ModelProfile a1, ModelProfile? a2 = null, string a2Y = "30", params TerrainBlock[] terrain)
    {
        var play = new BoardPlay(2, id => id == A(1) ? a1 : id == A(2) ? a2 ?? Rifleman : Rifleman, scenario: MeleePlay.WithTerrain(terrain)).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "12", "2").Put(B(2), "13", "2").Put(A(2), "4", a2Y);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    private static DashModel Dash(string x) => new(Seat.One, A(1), Path((x, "2")));

    private static bool Allowed(BoardPlay play, DashModel dash) => TurnSequence.Check(play.State, dash) is null;

    [Fact]
    [Trait("Rule", "Rules 1.1 PILGRIM: a Dash without ELITE moves towards a visible enemy")]
    public void APilgrimMustDashTowardsAVisibleEnemy()
    {
        var play = Ready(Pilgrim);
        var refused = play.Refused(Dash("1"), ReasonCode.MoveIllegal);
        Assert.Equal(TurnSequence.PilgrimDashText, refused.Text);
        Assert.True(Allowed(play, Dash("7")));
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 PILGRIM: a model with ELITE, or without PILGRIM, dashes freely")]
    public void EliteAndOtherModelsDashFreely()
    {
        Assert.True(Allowed(Ready(ElitePilgrim), Dash("1")));
        Assert.True(Allowed(Ready(Rifleman), Dash("1")));
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 PILGRIM: with no enemy visible the model moves normally")]
    public void WithNoEnemyInSightAPilgrimDashesFreely()
    {
        var wall = new TerrainBlock("wall", F("8", "0.5", "8.4", "3.5"), TerrainProfile.Wall, TerrainKind.Impassable);
        Assert.True(Allowed(Ready(Pilgrim, terrain: wall), Dash("1")));
    }

    [Theory]
    [InlineData("7.9", true)]   // bases 4.9" apart
    [InlineData("10", false)]   // 7" apart
    [Trait("Rule", "Rules 1.1 Path of Righteousness: a Dash started within 6\" of the Castigator ignores PILGRIM's limit")]
    public void PathOfRighteousnessLiftsTheLimitWithinSixInches(string a2Y, bool free)
    {
        Assert.Equal(free, Allowed(Ready(Pilgrim, Castigator, a2Y), Dash("1")));
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Path of Righteousness: only a friendly Castigator lifts the limit")]
    public void AnEnemyCastigatorDoesNotHelp()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Pilgrim : id == B(2) ? Castigator : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "12", "2").Put(B(2), "4", "5").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        // B2 is an enemy within 6", and in sight: the Dash must go towards one of them.
        Assert.False(Allowed(play, new DashModel(Seat.One, A(1), Path(("2", "1")))));
        Assert.True(Allowed(play, new DashModel(Seat.One, A(1), Path(("5", "2")))));
    }
}
