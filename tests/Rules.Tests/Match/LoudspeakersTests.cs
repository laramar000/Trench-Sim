using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Loudspeakers (U148): a Risky ACTION at +2 DICE; on a Success every friend within 8" of the War Prophet moves
// up to 3" towards the nearest enemy it can see, as close as it can; one that comes within 1" of an enemy has charged.
public class LoudspeakersTests
{
    private static readonly ModelProfile Prophet = Rifleman with { Loudspeakers = true };

    private static TakeSelfAction Call(params ModelId[] movers) => new(Seat.One, A(1), SelfActionKind.Loudspeakers) { Movers = [.. movers] };

    private static BoardPlay Ready(string a2Y)
    {
        var play = new BoardPlay(2, id => id == A(1) ? Prophet : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(A(2), "4", a2Y).Put(B(1), "4", "12").Put(B(2), "30", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Loudspeakers: friends within 8\" move up to 3\" towards the nearest enemy in sight")]
    public void FriendsAdvanceThreeInches()
    {
        var play = Ready("6");
        Assert.Equal([A(2)], TurnSequence.RallyCandidates(play.State, A(1)));
        var events = play.Do(Call(A(2)), 4, 4, 1, 1).Events;
        var rolled = events.OfType<SelfActionRolled>().Single();
        Assert.Equal((true, true, 2), (rolled.Succeeded, rolled.Check.Risky, rolled.Check.NetDice));
        var rally = events.OfType<RallyMoved>().Single();
        Assert.Equal((A(2), P("4", "6"), P("4", "9"), (ModelId?)B(1), false), (rally.Model, rally.From, rally.At, rally.Towards, rally.Charged));
        Assert.Equal(P("4", "9"), play.M(A(2)).Position);
        Assert.DoesNotContain(A(2), play.State.ChargedThisTurn);
        Assert.Empty(play.State.Rallying);
        play.Refused(Call(A(2)), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Loudspeakers: a friend that ends within 1\" of an enemy has charged")]
    public void AFriendReachingTheEnemyHasCharged()
    {
        var play = Ready("9.5");
        var rally = play.Do(Call(A(2)), 4, 4, 1, 1).Events.OfType<RallyMoved>().Single();
        Assert.True(rally.Charged);
        Assert.Equal(P("4", "11"), play.M(A(2)).Position);
        Assert.Contains(A(2), play.State.ChargedThisTurn);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Loudspeakers: only friends within 8\"; a Failure ends the activation and nobody moves")]
    public void ReachAndRisk()
    {
        var play = Ready("20");
        Assert.Empty(TurnSequence.RallyCandidates(play.State, A(1)));
        play.Refused(Call(A(2)), ReasonCode.NotACandidate);
        var near = Ready("6");
        var events = near.Do(Call(A(2)), 1, 1, 1, 1).Events;
        Assert.Empty(events.OfType<RallyMoved>());
        Assert.Contains(events, e => e is ActivationEnded);
        Assert.Equal(P("4", "6"), near.M(A(2)).Position);
    }
}
