using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Living Battering Ram ACTION (U139): right after a Charge ACTION, a Success Roll against every standing model
// within 1" (friend or foe, in the setup's order), -1 DICE against a base of 40 mm or larger; on a Success that model is
// taken Down. Not Risky.
public class BatteringRamTests
{
    private static readonly ModelProfile Bull = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true) { BatteringRam = true };
    private static readonly ModelProfile Large = new(L("6"), L("0.787"), L("18"));

    private static TakeSelfAction Ram => new(Seat.One, A(1), SelfActionKind.Ram);

    // A1 (the bull) charges B1 at (10, 2) with a 6; B2 stands at (10, b2Y).
    private static BoardPlay Charged(ModelProfile? b2 = null, string b2Y = "3.1")
    {
        var play = new BoardPlay(2, id => id == A(1) ? Bull : id == B(2) ? b2 ?? Rifleman : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "10", b2Y).Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 6);
        if (play.State.Pending is { Kind: DecisionKind.CarryOnCharge })
        {
            play.Do(new StopCharge(Seat.One));
        }
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Living Battering Ram: a Success Roll against every model within 1\"; Down on a Success")]
    public void TheRamRollsAgainstEachModelWithinAnInch()
    {
        var play = Charged();
        Assert.Equal([B(1), B(2)], TurnSequence.RamTargets(play.State, A(1)));
        // B1: 4 + 4 is a Success; B2: 1 + 1 fails.
        var rolls = play.Do(Ram, 4, 4, 1, 1).Events.OfType<SelfActionRolled>().ToList();
        Assert.Equal([B(1), B(2)], rolls.Select(r => r.Target!.Value));
        Assert.All(rolls, r => Assert.Equal((false, 0), (r.Check.Risky, r.Check.NetDice)));
        Assert.Equal((ModelStatus.Down, ModelStatus.Standing), (play.M(B(1)).Status, play.M(B(2)).Status));
        Assert.Null(play.State.InProgress);
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.Ram));
        play.Refused(Ram, ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Living Battering Ram: -1 DICE against a model on a 40 mm base or larger")]
    public void ALargeBaseIsHarderToKnockDown()
    {
        var play = Charged(Large, "3.4");
        var rolls = play.Do(Ram, 4, 4, 5, 5, 6).Events.OfType<SelfActionRolled>().ToList();
        Assert.Equal((0, -1), (rolls[0].Check.NetDice, rolls[1].Check.NetDice));
        Assert.Equal(ModelStatus.Down, play.M(B(2)).Status);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Living Battering Ram: only immediately after a Charge ACTION")]
    public void TheRamComesRightAfterTheCharge()
    {
        var before = new BoardPlay(2, id => id == A(1) ? Bull : Rifleman).ToActivation();
        before.Put(A(1), "4", "2").Put(B(1), "4.9", "3").Put(B(2), "30", "30").Put(A(2), "4", "30");
        before.Do(new ActivateModel(Seat.One, A(1)));
        // B1 is already within 1", but there was no charge.
        Assert.Equal(TurnSequence.RefRam, before.Refused(Ram, ReasonCode.ActionExcluded).RuleRef);

        // After the charge another ACTION came first.
        var play = Charged();
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        play.Refused(Ram, ReasonCode.ActionExcluded);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Living Battering Ram: only a model with the ability")]
    public void OnlyTheBullRams()
    {
        var play = new BoardPlay(2).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 6);
        play.Refused(Ram, ReasonCode.NoSuchAction);
        // A plain charge leaves nothing new in the hash.
        Assert.Equal(ActionsTaken.None, play.State.ActionsAtCharge);
    }
}
