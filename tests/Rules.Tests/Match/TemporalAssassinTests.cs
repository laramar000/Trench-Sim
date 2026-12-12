using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Temporal Assassin (U149), as the warband book orders it: once its Charge Bonus is rolled, before it moves, a
// Sultanate Assassin that has not fought this activation may split through time, naming a second enemy it could have
// chosen for the Charge. It charges and fights the first; then it is redeployed within 1" of the second and fights that
// with the same Melee Weapon; then no more Fights that activation.
public class TemporalAssassinTests
{
    private static readonly ModelProfile Assassin = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { TemporalAssassin = true };

    // A1 charges B1 (Charge Bonus 6); B2 is another enemy it could have charged. Stops at the split question.
    private static BoardPlay Charging(ModelProfile? profile = null)
    {
        var play = new BoardPlay(2, id => id == A(1) ? profile ?? Assassin : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "10", "8").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 6);
        return play;
    }

    private static void StopIfAsked(BoardPlay play)
    {
        if (play.State.Pending is { Kind: DecisionKind.CarryOnCharge })
        {
            play.Do(new StopCharge(Seat.One));
        }
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Temporal Assassin: the second target is named after the Charge Bonus, before the move")]
    public void TheSecondTargetIsNamedBeforeTheMove()
    {
        var play = Charging();
        Assert.Equal(new PendingDecision(DecisionKind.SplitTarget, Seat.One), play.State.Pending);
        Assert.Equal(P("4", "2"), play.M(A(1)).Position);
        var legal = TurnSequence.LegalCommands(play.State);
        Assert.Contains(new NameSplitTarget(Seat.One, B(2)), legal);
        Assert.Contains(new DeclineSplit(Seat.One), legal);
        Assert.DoesNotContain(new NameSplitTarget(Seat.One, B(1)), legal);
        play.Refused(new NameSplitTarget(Seat.One, B(1)), ReasonCode.NotACandidate);
        play.Refused(new NameSplitTarget(Seat.One, A(2)), ReasonCode.NotACandidate);
        play.Refused(new NameSplitTarget(Seat.Two, B(2)), ReasonCode.NotYourTurn);
        var declared = play.Do(new NameSplitTarget(Seat.One, B(2))).Events.OfType<SplitDeclared>().Single();
        Assert.Equal((A(1), B(1), B(2)), (declared.Model, declared.First, declared.Second));
        Assert.Single(play.Log.OfType<ChargeMoved>());
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Temporal Assassin: fight the first target, be redeployed by the second, fight it with the same weapon")]
    public void TheAssassinFightsBothTargets()
    {
        var play = Charging();
        play.Do(new NameSplitTarget(Seat.One, B(2)));
        StopIfAsked(play);
        play.Refused(new FightModel(Seat.One, A(1), B(2)), ReasonCode.WrongWeapon);
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        Assert.Equal(new PendingDecision(DecisionKind.SplitPlace, Seat.One), play.State.Pending);
        var points = TurnSequence.SplitPoints(play.State, A(1), B(2));
        Assert.NotEmpty(points);
        Assert.Equal(points.Select(at => new SplitThroughTime(Seat.One, A(1), B(2), at)), TurnSequence.LegalCommands(play.State));
        play.Refused(new SplitThroughTime(Seat.One, A(1), B(1), points[0]), ReasonCode.PlacementIllegal);
        play.Refused(new SplitThroughTime(Seat.One, A(1), B(2), P("30", "30")), ReasonCode.PlacementIllegal);
        play.Refused(new EndActivation(Seat.One), ReasonCode.DecisionPending);
        var split = play.Do(new SplitThroughTime(Seat.One, A(1), B(2), points[0])).Events.OfType<TimeSplit>().Single();
        Assert.Equal((A(1), B(2), points[0]), (split.Model, split.Target, split.At));
        Assert.Equal(points[0], play.M(A(1)).Position);
        Assert.Null(play.State.Pending);
        play.Refused(new FightModel(Seat.One, A(1), B(1)), ReasonCode.WrongWeapon);
        play.Do(new FightModel(Seat.One, A(1), B(2)), 1, 1, 1); // B2 is behind a wall: -1 DICE
        play.Refused(new FightModel(Seat.One, A(1), B(2)), ReasonCode.ActionAlreadyTaken);
        Assert.Single(play.Log.OfType<TimeSplit>());
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Temporal Assassin: declined, the charge goes on as normal")]
    public void DeclinedTheChargeGoesOnAsNormal()
    {
        var play = Charging();
        Assert.Single(play.Do(new DeclineSplit(Seat.One)).Events.OfType<SplitDeclined>());
        StopIfAsked(play);
        Assert.Null(play.State.Split);
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        Assert.Null(play.State.Pending);
        Assert.Empty(TurnSequence.LegalCommands(play.State).OfType<SplitThroughTime>());
        Assert.Empty(play.Log.OfType<TimeSplit>());
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Temporal Assassin: only a model that has it, only with a charge, only before a Fight")]
    public void OnlyWithAChargeBeforeAnyFight()
    {
        var plain = Charging(new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true));
        Assert.DoesNotContain(plain.Log.OfType<DecisionRequested>(), d => d.Kind == DecisionKind.SplitTarget);
        plain.Refused(new NameSplitTarget(Seat.One, B(2)), plain.State.Pending is null ? ReasonCode.NoDecisionPending : ReasonCode.WrongDecision);

        // Engaged already, it fights without a charge: no split, and nothing to redeploy afterwards.
        var walked = new BoardPlay(2, id => id == A(1) ? Assassin : Rifleman).ToActivation();
        walked.Put(A(1), "4", "2").Put(B(1), "4.9", "3").Put(B(2), "10", "8").Put(A(2), "4", "30");
        walked.Do(new ActivateModel(Seat.One, A(1)));
        walked.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        Assert.Null(walked.State.Pending);
        Assert.Null(walked.State.Split);

        // No other enemy it could have charged: no question.
        var alone = new BoardPlay(2, id => id == A(1) ? Assassin : Rifleman).ToActivation();
        alone.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        alone.Do(new ActivateModel(Seat.One, A(1)));
        alone.Do(new ChargeModel(Seat.One, A(1), B(1)), 6);
        Assert.DoesNotContain(alone.Log.OfType<DecisionRequested>(), d => d.Kind == DecisionKind.SplitTarget);
        Assert.Single(alone.Log.OfType<ChargeMoved>());
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Temporal Assassin: no place by the second target, the split ends")]
    public void WithNoPlaceTheSplitEnds()
    {
        var play = Charging();
        play.Do(new NameSplitTarget(Seat.One, B(2)));
        StopIfAsked(play);
        play.SetStatus(B(2), ModelStatus.OutOfAction);
        var lapsed = play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        Assert.Single(lapsed.Events.OfType<SplitLapsed>());
        Assert.Null(play.State.Split);
        Assert.Null(play.State.Pending);
        play.Refused(new FightModel(Seat.One, A(1), B(1)), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Temporal Assassin: a charge that falls short ends the split")]
    public void AShortChargeEndsTheSplit()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Assassin : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "15", "2").Put(B(2), "13", "8").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1);
        Assert.Equal(DecisionKind.SplitTarget, play.State.Pending?.Kind);
        play.Do(new NameSplitTarget(Seat.One, B(2)));
        Assert.False(play.Log.OfType<ChargeMoved>().Single().Reached);
        Assert.Null(play.State.Split);
    }
}
