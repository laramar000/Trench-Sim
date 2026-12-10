using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Time Slip (U143): when an enemy attack at a model with Time Slip fails its Success Roll, the model's player may
// redeploy it within 6" (centre to centre), more than 1" from every enemy; or it stays.
public class TimeSlipTests
{
    private static readonly ModelProfile Assassin = Rifleman with { TimeSlip = true };

    private static BoardPlay Missed(int first = 1)
    {
        var play = new BoardPlay(2, id => id == B(1) ? Assassin : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "10").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)), first, 1);
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Time Slip: after a failed attack at it, the model may be redeployed within 6\"")]
    public void AFailedAttackLetsItSlip()
    {
        var play = Missed();
        Assert.Equal(new PendingDecision(DecisionKind.TimeSlip, Seat.Two), play.State.Pending);
        var to = P("14", "10");
        play.Refused(new SlipAway(Seat.Two, P("17", "10")), ReasonCode.PlacementIllegal);
        play.Refused(new SlipAway(Seat.One, to), ReasonCode.NotYourTurn);
        var events = play.Do(new SlipAway(Seat.Two, to)).Events;
        Assert.Equal(new TimeSlipped(B(1), P("10", "10"), to), events.OfType<TimeSlipped>().Single());
        Assert.Equal(to, play.M(B(1)).Position);
        Assert.Null(play.State.Pending);
        Assert.Null(play.State.SlipOwed);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Time Slip: a Risky attack that misses asks the Time Slip first, then the attacker's activation ends")]
    public void ARiskyMissAsksTheSlipBeforeTheActivationEnds()
    {
        var play = new BoardPlay(2, id => id == B(1) ? Assassin : id == A(1) ? Rifleman with { RangedWeaponKeywords = WeaponKeywords.Risky } : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "10").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var shot = play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1).Events;
        Assert.True(shot.OfType<RangedSuccessRolled>().Single().Check.RiskyFailure);
        Assert.DoesNotContain(shot, e => e is ActivationEnded);
        Assert.Equal(new PendingDecision(DecisionKind.TimeSlip, Seat.Two), play.State.Pending);
        var events = play.Do(new StayPut(Seat.Two)).Events;
        Assert.Equal(new ActivationEnded(A(1), ActivationEndReason.RiskyFailure), events.OfType<ActivationEnded>().Single());
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Time Slip: not within 1\" of an enemy")]
    public void ItSlipsClearOfEnemies()
    {
        var play = Missed();
        // A2 at (4, 30) is far; A1 at (4, 2): (5, 3) is within 1" of it.
        play.Refused(new SlipAway(Seat.Two, P("5", "6.5")), ReasonCode.PlacementIllegal);
        Assert.All(TurnSequence.LegalCommands(play.State).OfType<SlipAway>(), s => Assert.Null(Rules.Core.Board.SlipRefusal(play.State, play.M(B(1)), s.At)));
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Time Slip: the model may stay")]
    public void ItMayStay()
    {
        var play = Missed();
        var events = play.Do(new StayPut(Seat.Two)).Events;
        Assert.Single(events.OfType<TimeSlipDeclined>());
        Assert.Equal(P("10", "10"), play.M(B(1)).Position);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Time Slip: only after a failed attack, and only for a model with it")]
    public void OnlyAMissCounts()
    {
        var hit = new BoardPlay(2, id => id == B(1) ? Assassin : Rifleman).ToActivation();
        hit.Put(A(1), "4", "2").Put(B(1), "10", "10").Put(B(2), "30", "30").Put(A(2), "4", "30");
        hit.Do(new ActivateModel(Seat.One, A(1)));
        hit.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1);
        Assert.Null(hit.State.Pending);

        var plain = new BoardPlay(2).ToActivation();
        plain.Put(A(1), "4", "2").Put(B(1), "10", "10").Put(B(2), "30", "30").Put(A(2), "4", "30");
        plain.Do(new ActivateModel(Seat.One, A(1)));
        plain.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1);
        Assert.Null(plain.State.Pending);
        Assert.Null(plain.State.SlipOwed);
    }
}
