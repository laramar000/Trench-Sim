using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Absorb (U141): each time a model within 1" is taken Out of Action, 1 BLOOD MARKER comes off the model with
// Absorb; if the fallen model was on a base of 40 mm or larger and its TOUGH was used, TOUGH comes back instead.
public class AbsorbTests
{
    private static readonly ModelProfile Amalgam = Rifleman with { Absorbs = true, Traits = ModelTraits.Tough };
    private static readonly ModelProfile Large = new(L("6"), L("0.787"), L("18"));

    // B1 (the Amalgam, 2 BLOOD MARKERS) stands beside A1's target B2 at (12, 2); A1 shoots B2 and takes it Out of Action.
    private static BoardPlay ShotDown(ModelProfile? b2 = null, string amalgamX = "12", bool toughSpent = false)
    {
        var play = new BoardPlay(2, id => id == B(1) ? Amalgam : id == B(2) ? b2 ?? Rifleman : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(2), "12", "2").Put(B(1), amalgamX, "3.9").Put(A(2), "4", "30").Mark(B(1), 2);
        if (toughSpent)
        {
            play.State = play.State with { Models = [.. play.State.Models.Select(m => m.Id == B(1) ? m with { ToughSpent = true } : m)] };
        }
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(2)), 4, 4, 6, 5);
        Assert.Equal(ModelStatus.OutOfAction, play.M(B(2)).Status);
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Absorb: a model taken Out of Action within 1\" heals 1 BLOOD MARKER")]
    public void AFallenModelWithinAnInchHealsABloodMarker()
    {
        Assert.Equal(1, ShotDown().M(B(1)).BloodMarkers);
        // Further than 1" away: nothing.
        Assert.Equal(2, ShotDown(amalgamX: "15").M(B(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Absorb: a fallen model on a 40 mm base gives TOUGH back instead")]
    public void ALargeFallenModelGivesToughBack()
    {
        var play = ShotDown(Large, toughSpent: true);
        Assert.Equal((false, 2), (play.M(B(1)).ToughSpent, play.M(B(1)).BloodMarkers));
        // With TOUGH unused, a BLOOD MARKER comes off as usual.
        Assert.Equal(1, ShotDown(Large).M(B(1)).BloodMarkers);
    }
}
