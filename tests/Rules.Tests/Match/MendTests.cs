using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U163): the Al-inbiq Kit's Mend ACTION: a Risky Success Roll; on a Success up to D3 BLOOD or INFECTION MARKERS
// (BLOOD first) come off the model itself or a friendly ARTIFICIAL model within 1".
public class MendTests
{
    private static readonly ModelProfile Alchemist = Rifleman with { Mends = true };
    private static readonly ModelProfile Homunculus = Rifleman with { Traits = ModelTraits.Artificial };

    // A1 (4, 2) is activated; A2 (ARTIFICIAL) 0.5" away from it; A3 (not ARTIFICIAL) beside it.
    private static BoardPlay Ready()
    {
        var play = new BoardPlay(3, id => id == A(1) ? Alchemist : id == A(2) ? Homunculus : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(A(2), "5.5", "2").Put(A(3), "2.5", "2").Put(B(1), "30", "30").Put(B(2), "30", "26").Put(B(3), "30", "22");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    private static TakeSelfAction Mend(ModelId target) => new(Seat.One, A(1), SelfActionKind.Mend) { Target = target };

    [Fact]
    [Trait("Rule", "U163 Mend: Risky; on a Success D3 markers come off a friendly ARTIFICIAL model within 1\", BLOOD first")]
    public void AMendRemovesBloodThenInfection()
    {
        var play = Ready().Mark(A(2), 1).Infect(A(2), 2);
        play.Refused(Mend(A(3)), ReasonCode.NothingToTreat);
        // Success roll 4, 4; then the D3: a 6 is 3.
        var rolled = play.Do(Mend(A(2)), 4, 4, 6).Events.OfType<SelfActionRolled>().Single();
        Assert.Equal((true, true, 3), (rolled.Succeeded, rolled.Check.Risky, rolled.Removed));
        Assert.Equal((0, 0), (play.M(A(2)).BloodMarkers, play.M(A(2)).InfectionMarkers));
        play.Refused(Mend(A(2)), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "U163 Mend: a D3 of 1 removes one marker; a Failure ends the activation; no marker, no Mend")]
    public void AMendCanFailOrRemoveOne()
    {
        var play = Ready().Mark(A(2), 2);
        var rolled = play.Do(Mend(A(2)), 5, 4, 1).Events.OfType<SelfActionRolled>().Single();
        Assert.Equal(1, rolled.Removed);
        Assert.Equal(1, play.M(A(2)).BloodMarkers);

        var failed = Ready().Mark(A(2), 2);
        var events = failed.Do(Mend(A(2)), 1, 1).Events;
        Assert.Equal(0, events.OfType<SelfActionRolled>().Single().Removed);
        Assert.Contains(events, e => e is ActivationEnded { Reason: ActivationEndReason.RiskyFailure });

        Ready().Refused(Mend(A(2)), ReasonCode.NothingToTreat);
    }
}
