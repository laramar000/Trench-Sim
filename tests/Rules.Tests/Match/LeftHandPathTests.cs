using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U161: Left-Hand Path (rules 1.1, the Shadow Hunter's spell, cost 2): its Move or Dash ACTION may be a vanishing; it
// reappears up to 24" away, more than 1" from every enemy, and need not touch terrain.
public class LeftHandPathTests
{
    private static readonly ModelProfile Hunter = Rifleman with { Traits = ModelTraits.Demonic, LeftHandPath = true };

    private static BoardPlay Ready(int sin = 2)
    {
        var play = new BoardPlay(2, id => id == A(1) ? Hunter : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "20", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Sin(A(1), sin);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U161 Left-Hand Path: 2 SIN MARKERS, the Move ACTION; it reappears up to 24\" away")]
    public void ItVanishesAndReappears()
    {
        var play = Ready();
        var events = play.Do(new VanishModel(Seat.One, A(1), false)).Events;
        Assert.Equal(2, events.OfType<SpellCast>().Single().Cost);
        Assert.Equal(new DecisionRequested(DecisionKind.VanishTo, Seat.One), events.Last());
        play.Refused(new VanishTo(Seat.One, P("4", "27")), ReasonCode.MoveIllegal);      // 25" away
        play.Refused(new VanishTo(Seat.One, P("19.5", "3")), ReasonCode.MoveIllegal);    // within 1" of B1
        var moved = play.Do(new VanishTo(Seat.One, P("17", "2"))).Events.OfType<ModelVanished>().Single();
        Assert.Equal(P("17", "2"), moved.At);
        Assert.Equal(P("17", "2"), play.M(A(1)).Position);
        Assert.Equal(0, play.M(A(1)).SinMarkers);
        play.Refused(new MoveModel(Seat.One, A(1), [P("17", "4")]), ReasonCode.ActionAlreadyTaken);
        Assert.Null(TurnSequence.Check(play.State, new DashModel(Seat.One, A(1), [P("17", "4")])));
    }

    [Fact]
    [Trait("Rule", "U161 Left-Hand Path: as the Dash; refused without the SIN MARKERS or within 1\" of an enemy")]
    public void ItNeedsSinAndAFreeModel()
    {
        var dash = Ready();
        dash.Do(new VanishModel(Seat.One, A(1), true));
        dash.Do(new VanishTo(Seat.One, P("10", "10")));
        Assert.Null(TurnSequence.Check(dash.State, new MoveModel(Seat.One, A(1), [P("10", "12")])));
        dash.Refused(new VanishModel(Seat.One, A(1), true), ReasonCode.ActionAlreadyTaken);

        Ready(1).Refused(new VanishModel(Seat.One, A(1), false), ReasonCode.SpellNotReady);

        var engaged = new BoardPlay(2, id => id == A(1) ? Hunter : Rifleman).ToActivation();
        engaged.Put(A(1), "4", "2").Put(B(1), "5", "2").Put(B(2), "30", "30").Put(A(2), "4", "30").Sin(A(1), 2);
        engaged.Do(new ActivateModel(Seat.One, A(1)));
        engaged.Refused(new VanishModel(Seat.One, A(1), false), ReasonCode.MoveIllegal);
    }
}
