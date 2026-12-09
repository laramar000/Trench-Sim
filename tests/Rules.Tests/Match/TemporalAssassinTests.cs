using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Temporal Assassin (U149): after the Fight that follows its charge, the Assassin may split through time to
// within 1" of a second enemy its charge could have reached and fight it with the same weapon; then no more Fights.
public class TemporalAssassinTests
{
    private static readonly ModelProfile Assassin = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { TemporalAssassin = true };

    private static BoardPlay Charged(ModelProfile? profile = null)
    {
        var play = new BoardPlay(2, id => id == A(1) ? profile ?? Assassin : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "10", "8").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 6);
        if (play.State.Pending is { Kind: DecisionKind.CarryOnCharge })
        {
            play.Do(new StopCharge(Seat.One));
        }
        return play;
    }

    private static SplitThroughTime Split(BoardPlay play) =>
        new(Seat.One, A(1), B(2), TurnSequence.SplitPoints(play.State, A(1), B(2))[0]);

    [Fact]
    [Trait("Rule", "Rules 1.1 Temporal Assassin: a second Fight against another enemy the charge could reach")]
    public void TheAssassinFightsASecondTarget()
    {
        var play = Charged();
        Assert.Empty(TurnSequence.SplitPoints(play.State, A(1), B(2)));
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        var points = TurnSequence.SplitPoints(play.State, A(1), B(2));
        Assert.NotEmpty(points);
        play.Refused(new SplitThroughTime(Seat.One, A(1), B(1), points[0]), ReasonCode.PlacementIllegal);
        var split = play.Do(Split(play)).Events.OfType<TimeSplit>().Single();
        Assert.Equal((A(1), B(2), points[0]), (split.Model, split.Target, split.At));
        Assert.Equal(points[0], play.M(A(1)).Position);
        play.Refused(new FightModel(Seat.One, A(1), B(1)), ReasonCode.WrongWeapon);
        play.Do(new FightModel(Seat.One, A(1), B(2)), 1, 1, 1); // B2 is behind a wall: -1 DICE
        play.Refused(new FightModel(Seat.One, A(1), B(2)), ReasonCode.ActionAlreadyTaken);
        play.Refused(new SplitThroughTime(Seat.One, A(1), B(2), points[0]), ReasonCode.PlacementIllegal);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Temporal Assassin: only after a charge, and only for a model that has it")]
    public void OnlyAfterTheChargesFight()
    {
        var plain = Charged(new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true));
        plain.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        plain.Refused(new SplitThroughTime(Seat.One, A(1), B(2), P("10", "7")), ReasonCode.NoSuchAction);

        var walked = new BoardPlay(2, id => id == A(1) ? Assassin : Rifleman).ToActivation();
        walked.Put(A(1), "4", "2").Put(B(1), "4.9", "3").Put(B(2), "10", "8").Put(A(2), "4", "30");
        walked.Do(new ActivateModel(Seat.One, A(1)));
        walked.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        Assert.Empty(TurnSequence.SplitPoints(walked.State, A(1), B(2)));
    }
}
