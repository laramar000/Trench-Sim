using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U175 (core rules p. 42, Down Results): a model taken Down within 1" of a ledge makes a Success Roll first; on a Failure
// it Falls from the nearest ledge (an Injury Roll for 3" or more, +1 INJURY DICE per full 3") and is then Down. On The
// High Ground, an enemy on an Objective that Falls Out of Action this way is Back to the Mud. A1 stands on obj-1 (6"),
// B1 on the central obj-5 (8", x and y 16-20"), its base 0.11" from the west and south edges.
public class LedgeTests
{
    private static Scenario Map() => HighGroundDeedTests.Map();

    private static BoardPlay ShotDown()
    {
        var play = HighGroundTests.Started(Map());
        play.Put(A(1), "14.4", "8.4").Put(B(1), "16.6", "16.6");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U175 p. 42: a model taken Down by a ledge that passes its roll stays on the platform, Down")]
    public void APassedLedgeRollKeepsTheModelUp()
    {
        var play = ShotDown();
        // Hit 3+4, injury 4+4 = Down; ledge roll 4+4 passes.
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 3, 4, 4, 4, 4, 4).Events;
        var ledge = events.OfType<LedgeRolled>().Single();
        Assert.Equal(SuccessOutcome.Success, ledge.Check.Outcome);
        Assert.Null(ledge.Landing);
        Assert.Empty(events.OfType<ModelFell>());
        Assert.Equal(P("16.6", "16.6"), play.M(B(1)).Position);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
    }

    [Fact]
    [Trait("Rule", "U175 p. 42 and Falling p. 41: a failed ledge roll Falls 8\" to the ground beside the nearest side, +2 INJURY DICE")]
    public void AFailedLedgeRollFallsToTheGroundBesideTheNearestSide()
    {
        var play = ShotDown();
        // Hit, Down, ledge roll 1+1 fails; the Fall's four dice 1 1 1 1 = a Minor Hit: it ends Down on the ground.
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 3, 4, 4, 4, 1, 1, 1, 1, 1, 1).Events;
        var ledge = events.OfType<LedgeRolled>().Single();
        Assert.Equal(SuccessOutcome.Failure, ledge.Check.Outcome);
        var fell = events.OfType<ModelFell>().Single();
        Assert.Equal("obj-5", fell.Tower);
        Assert.Equal(L("8"), fell.Drop);
        Assert.Equal(2, fell.Injury.NetDice);
        Assert.False(fell.Injury.TargetAlreadyDown);
        var radius = play.Setup.ProfileOf(B(1))!.BaseRadius;
        Assert.Equal(new Rules.Core.Geometry.Point2(L("16") - radius, L("16.6")), play.M(B(1)).Position);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        Assert.Null(play.State.LedgeFall);
        Assert.True(play.State.LedgesOwed.IsDefaultOrEmpty);
    }

    [Fact]
    [Trait("Rule", "The High Ground p. 194: Back to the Mud: an enemy on an Objective Falls off it Out of Action")]
    public void AFallOffAnObjectiveOutOfActionIsBackToTheMud()
    {
        var play = ShotDown();
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 3, 4, 4, 4, 1, 1, 6, 6, 6, 6).Events;
        Assert.Equal(InjuryOutcome.OutOfAction, events.OfType<ModelFell>().Single().Result);
        Assert.Equal(ModelStatus.OutOfAction, play.M(B(1)).Status);
        Assert.Contains(events, e => e is GloriousDeedCompleted { Deed: GloriousDeed.BackToTheMud, Seat: Seat.One, Model: { } m } && m == A(1));
    }

    [Fact]
    [Trait("Rule", "U175 p. 42: a model taken Down away from every ledge makes no ledge roll")]
    public void AModelAwayFromTheLedgeMakesNoRoll()
    {
        var play = HighGroundTests.Started(Map());
        play.Put(A(1), "14.4", "8.4").Put(B(1), "18", "18");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 3, 4, 4, 4, 4).Events;
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        Assert.Empty(events.OfType<LedgeRolled>());
    }

    [Fact]
    public void TheHighGroundHasBackToTheMud() =>
        Assert.Contains(GloriousDeed.BackToTheMud, Deeds.For(HighGroundTests.Started(Map()).Setup));
}
