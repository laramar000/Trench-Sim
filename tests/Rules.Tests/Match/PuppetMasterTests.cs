using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Puppet Master (U147): a Risky ACTION at another model (friend or foe) within 12" and in sight; on a Success
// its D6 is rolled and the Priest's player moves that model up to that many inches in a straight line.
public class PuppetMasterTests
{
    private static readonly ModelProfile Priest = Rifleman with { PuppetMaster = true };

    private static TakeSelfAction Pull(int target = 1) => new(Seat.One, A(1), SelfActionKind.PuppetMaster) { Target = B(target) };

    private static BoardPlay Ready()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Priest : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Puppet Master: on a Success the target is moved up to D6\" in a straight line")]
    public void ASuccessMovesTheTargetUpToItsDie()
    {
        var play = Ready();
        var events = play.Do(Pull(), 4, 4, 3).Events;
        var rolled = events.OfType<SelfActionRolled>().Single();
        Assert.True(rolled.Succeeded);
        Assert.True(rolled.Check.Risky);
        Assert.Equal(new PuppetRolled(A(1), B(1), 3), events.OfType<PuppetRolled>().Single());
        Assert.Equal(new PendingDecision(DecisionKind.PuppetMove, Seat.One), play.State.Pending);
        Assert.Contains(P("10", "2"), TurnSequence.PuppetPoints(play.State));
        play.Refused(new PullStrings(Seat.One, P("14", "2")), ReasonCode.MoveIllegal);
        play.Refused(new PullStrings(Seat.Two, P("13", "2")), ReasonCode.NotYourTurn);
        var moved = play.Do(new PullStrings(Seat.One, P("13", "2"))).Events.OfType<PuppetMoved>().Single();
        Assert.Equal(new PuppetMoved(B(1), P("10", "2"), P("13", "2")), moved);
        Assert.Equal(P("13", "2"), play.M(B(1)).Position);
        Assert.Null(play.State.Puppet);
        Assert.Null(play.State.Pending);
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.PuppetMaster));
        play.Refused(Pull(), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Puppet Master: the model may be left where it is")]
    public void TheModelMayStay()
    {
        var play = Ready();
        play.Do(Pull(), 4, 4, 5);
        play.Do(new PullStrings(Seat.One, P("10", "2")));
        Assert.Equal(P("10", "2"), play.M(B(1)).Position);
        Assert.Null(play.State.Pending);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Puppet Master: only another model within 12\"; a Failure ends the activation")]
    public void ReachAndRisk()
    {
        var play = Ready();
        play.Refused(Pull(2), ReasonCode.TargetOutOfRange);
        play.Refused(new TakeSelfAction(Seat.One, A(1), SelfActionKind.PuppetMaster) { Target = A(1) }, ReasonCode.TargetOutOfRange);
        play.Refused(new TakeSelfAction(Seat.One, A(1), SelfActionKind.PuppetMaster), ReasonCode.UnknownModel);
        var events = play.Do(Pull(), 1, 1).Events;
        Assert.False(events.OfType<SelfActionRolled>().Single().Succeeded);
        Assert.Empty(events.OfType<PuppetRolled>());
        Assert.Contains(events, e => e is ActivationEnded);
        Assert.Equal(P("10", "2"), play.M(B(1)).Position);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Puppet Master: a model without it cannot take the ACTION")]
    public void OnlyThePriest()
    {
        var play = new BoardPlay(2).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(Pull(), ReasonCode.NoSuchAction);
    }
}
