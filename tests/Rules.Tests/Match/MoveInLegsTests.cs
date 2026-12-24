using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// U236: one Move, Dash or Retreat may go in several straight legs, as far in all as the model's Movement. Every leg is
// held to what a straight move is.
public class MoveInLegsTests
{
    // A1 stands at (2,3), the wall 1" thick straight in front of it, open north of y 5.
    private static BoardPlay Behind(ModelProfile? profile = null) =>
        new BoardPlay(2, id => id == A(1) ? profile ?? Rifleman : Rifleman, scenario: WithTerrain(Wall("screen", "3.5", "0", "4.5", "4"))).ToActivation();

    private static BoardPlay Active(ModelProfile? profile = null)
    {
        var play = Behind(profile);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U236; Movement p. 35: round a wall in one Move, the legs added together")]
    public void AMoveGoesRoundAWallInLegsAndReplays()
    {
        var play = Active();
        play.Refused(new MoveModel(Seat.One, A(1), Path(("6", "3"))), ReasonCode.MoveIllegal);

        var result = play.Do(new MoveModel(Seat.One, A(1), Path(("2", "5"), ("5", "5"))));
        var moved = Assert.Single(result.Events.OfType<ModelMoved>());
        Assert.Equal(L("5"), moved.Cost);
        Assert.True(moved.Path.SequenceEqual(Path(("2", "5"), ("5", "5"))));
        Assert.Equal(P("5", "5"), play.M(A(1)).Position);

        // The log alone gives the same match again.
        var again = play.Log.Aggregate(MatchState.None, Reducer.Apply);
        Assert.Equal(StateHash.Compute(play.State), StateHash.Compute(again));
    }

    [Fact]
    [Trait("Rule", "U236; Movement p. 35: the whole path, not each leg, is within Movement")]
    public void TheLegsTogetherAreNoLongerThanMovement()
    {
        var play = Active();
        play.Refused(new MoveModel(Seat.One, A(1), Path(("2", "5"), ("6.001", "5"))), ReasonCode.MoveIllegal);
        play.Do(new MoveModel(Seat.One, A(1), Path(("2", "5"), ("6", "5"))));
    }

    [Fact]
    [Trait("Rule", "U236; Movement p. 35: blocking terrain on any leg")]
    public void ALaterLegThroughTheWallIsRefused()
    {
        var play = Active();
        play.Refused(new MoveModel(Seat.One, A(1), Path(("2", "2"), ("5.5", "2"))), ReasonCode.MoveIllegal);
    }

    [Fact]
    [Trait("Rule", "U236; Movement p. 35: no leg comes within 1\" of an enemy, wherever the move ends")]
    public void ACornerOrALegWithinAnInchOfAnEnemyIsRefused()
    {
        var play = Active();
        play.Put(B(1), "2", "7");
        // 1" or less at the corner, though it ends well clear.
        play.Refused(new MoveModel(Seat.One, A(1), Path(("2", "5"), ("5", "5"))), ReasonCode.MoveIllegal);
        play.Put(B(1), "3.5", "6.9");
        // The corner is clear and so is the end; the leg between them passes the enemy.
        play.Refused(new MoveModel(Seat.One, A(1), Path(("2", "5"), ("5.5", "5"))), ReasonCode.MoveIllegal);
        play.Put(B(1), "3.5", "7.1");
        play.Do(new MoveModel(Seat.One, A(1), Path(("2", "5"), ("5.5", "5"))));
    }

    [Fact]
    [Trait("Rule", "U236; Movement p. 35: a friend may be passed over at a corner, not stopped on")]
    public void ACornerMayBeOnAFriendButTheEndMayNot()
    {
        var play = Active();
        play.Put(A(2), "2", "5");
        play.Refused(new MoveModel(Seat.One, A(1), Path(("2", "5"))), ReasonCode.MoveIllegal);
        play.Do(new MoveModel(Seat.One, A(1), Path(("2", "5"), ("5", "5"))));
    }

    [Fact]
    [Trait("Rule", "U236; Actions p. 34: a Dash is moved like a Move")]
    public void ADashGoesInLegs()
    {
        var play = Active();
        play.Refused(new DashModel(Seat.One, A(1), Path(("6", "3"))), ReasonCode.MoveIllegal);
        var result = play.Do(new DashModel(Seat.One, A(1), Path(("2", "5"), ("5", "5"))), 6, 6);
        Assert.Equal(L("5"), result.Events.OfType<ModelMoved>().Single().Cost);
        Assert.Equal(P("5", "5"), play.M(A(1)).Position);
    }

    [Fact]
    [Trait("Rule", "U236; Retreating p. 37: a Retreat may bend, after the free strikes")]
    public void ARetreatGoesInLegsAfterTheFreeStrike()
    {
        var play = SkirmishWith(WithTerrain(Wall("screen", "6.5", "14", "7.5", "18")), "5", "17", "3.6", "17");
        play.Put(B(2), "30", "30");
        play.Refused(new RetreatModel(Seat.One, A(1), Path(("9", "17"))), ReasonCode.MoveIllegal);
        play.Refused(new RetreatModel(Seat.One, A(1), Path(("5.5", "19"), ("3.6", "18.9"))), ReasonCode.RetreatEndsEngaged);
        play.Do(new RetreatModel(Seat.One, A(1), Path(("5.5", "19"), ("8", "19"))));
        Assert.Equal(new PendingDecision(DecisionKind.FreeFight, Seat.Two), play.State.Pending);
        Assert.Equal(P("5", "17"), play.M(A(1)).Position);
        play.Do(new DeclineFreeFights(Seat.Two));
        Assert.Equal(P("8", "19"), play.M(A(1)).Position);
    }

    [Fact]
    [Trait("Rule", "U236, U235: an oval base turns at each corner and ends along the last leg")]
    public void AnOvalBaseTurnsAtTheCorner()
    {
        var play = Active(Ovals.Of(Rifleman));
        play.Do(new MoveModel(Seat.One, A(1), Path(("2", "6"), ("5", "6"))));
        var facing = play.M(A(1)).Facing!.Value;
        Assert.True(facing.X > Length.Zero && facing.Y == Length.Zero, facing.ToString());
    }

    [Fact]
    [Trait("Rule", "U236: which refusals are only about stopping there")]
    public void OnlyTheEndIsToldApartFromTheWay()
    {
        var play = Active();
        play.Put(A(2), "2", "5").Put(B(1), "2", "0.5");
        MoveResult Check(params (string, string)[] path) => Movement.CheckPath(play.Setup.Scenario!.Battlefield, BodyOf(play, A(1)), Path(path), L("6"),
            [Friend(BodyOf(play, A(2))), Enemy(BodyOf(play, B(1)))]);
        Assert.True(Check(("2", "5")) is { IsLegal: false, OnlyTheEnd: true });      // on a friend
        Assert.True(Check(("6", "3")) is { IsLegal: false, OnlyTheEnd: false });     // through the wall
        Assert.True(Check(("2", "2.4")) is { IsLegal: false, OnlyTheEnd: false });   // within 1" of an enemy
        Assert.True(Check(("2", "9.5")) is { IsLegal: false, OnlyTheEnd: false });   // too far
        Assert.True(Check(("2", "7")) is { IsLegal: true, OnlyTheEnd: false });
    }
}
