using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// U158: Abyssal Claws (Warbands p. 108, rules 1.1): once per Turn, after an attack with the claws takes a target Down or
// Out of Action, the model may move up to 3" (no free strikes); ending within 1" of another enemy it may fight again.
public class AbyssalClawsTests
{
    private static readonly ModelProfile Clawed = Brawler with { AbyssalClaws = true };

    // A1 (claws) in contact with B1; B2 2.5" further east, out of reach.
    private static BoardPlay Ready()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Clawed : Brawler).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5", "2").Put(B(2), "8.5", "2").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    // The fight takes B1 Down (4+4 hits, 4+4 is Down); A1's player is asked about the claws.
    private static BoardPlay Downed()
    {
        var play = Ready();
        var events = play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 4, 4).Events;
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        Assert.Equal(new DecisionRequested(DecisionKind.ClawMove, Seat.One), events.Last());
        return play;
    }

    [Fact]
    [Trait("Rule", "U158 Abyssal Claws: a 3\" move after taking a target Down; within 1\" of another enemy it fights again")]
    public void TheClawsMoveOnAndFightAgain()
    {
        var play = Downed();
        var to = P("7", "2");
        var moved = play.Do(new ClawStep(Seat.One, to)).Events.OfType<ClawMoved>().Single();
        Assert.True(moved.FightsAgain);
        Assert.Equal(to, play.M(A(1)).Position);
        Assert.Null(TurnSequence.Check(play.State, new FightModel(Seat.One, A(1), B(2))));
        // Once per Turn: taking B2 Down asks nothing more.
        var again = play.Do(new FightModel(Seat.One, A(1), B(2)), 4, 4, 4, 4).Events;
        Assert.Equal(ModelStatus.Down, play.M(B(2)).Status);
        Assert.DoesNotContain(again, e => e is DecisionRequested { Kind: DecisionKind.ClawMove });
    }

    [Fact]
    [Trait("Rule", "U158 Abyssal Claws: up to 3\", and a move that ends away from enemies does not fight again")]
    public void TheMoveIsAtMostThreeInches()
    {
        var play = Downed();
        play.Refused(new ClawStep(Seat.One, P("4", "6")), ReasonCode.MoveIllegal);
        var moved = play.Do(new ClawStep(Seat.One, P("4", "4.5"))).Events.OfType<ClawMoved>().Single();
        Assert.False(moved.FightsAgain);
        play.Refused(new FightModel(Seat.One, A(1), B(2)), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "U158 Abyssal Claws: the player may stay")]
    public void ThePlayerMayStay()
    {
        var play = Downed();
        play.Do(new HoldClaws(Seat.One));
        Assert.Equal(P("4", "2"), play.M(A(1)).Position);
        Assert.Null(play.State.Pending);
    }

    [Fact]
    [Trait("Rule", "U158 Abyssal Claws: only a hit that takes the target Down or Out of Action")]
    public void AWoundAsksNothing()
    {
        var play = Ready();
        var events = play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 1, 2).Events;
        Assert.Equal(ModelStatus.Standing, play.M(B(1)).Status);
        Assert.DoesNotContain(events, e => e is DecisionRequested { Kind: DecisionKind.ClawMove });
    }
}
