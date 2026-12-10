using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U155): the Shadow Hunter's Shadow-walker spell (cost 2): cast as it Retreats, enemies get no free strikes.
public class ShadowWalkerTests
{
    private static readonly ModelProfile Hunter = Brawler with { Traits = ModelTraits.Demonic, ShadowWalker = true };

    private static BoardPlay Engaged(int sin)
    {
        var play = new BoardPlay(2, id => id == A(1) ? Hunter : Brawler).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5.4", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play.Sin(A(1), sin);
    }

    [Fact]
    [Trait("Rule", "U155 Shadow-walker: cast as the model Retreats (2 SIN MARKERS), no free strikes come")]
    public void CastingItLeavesWithoutFreeStrikes()
    {
        var play = Engaged(3);
        play.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))));
        Assert.Equal(new PendingDecision(DecisionKind.CastSpell, Seat.One), play.State.Pending);
        Assert.Equal(SpellKind.ShadowWalker, TurnSequence.OfferedSpell(play.State));
        play.Refused(new CastSpell(Seat.Two), ReasonCode.NotYourTurn);
        var events = play.Do(new CastSpell(Seat.One)).Events;
        var cast = events.OfType<SpellCast>().Single();
        Assert.Equal((A(1), SpellKind.ShadowWalker, 2), (cast.Caster, cast.Spell, cast.Cost));
        Assert.Empty(events.OfType<MeleeAttackDeclared>());
        Assert.Single(events.OfType<RetreatResolved>());
        Assert.Equal(1, play.M(A(1)).SinMarkers);
        Assert.Null(play.State.Retreat);
    }

    [Fact]
    [Trait("Rule", "U155 Shadow-walker: declining it, the free strikes are offered as usual; with under 2 SIN it is not offered")]
    public void DecliningOrTooPoorGivesTheFreeStrikes()
    {
        var play = Engaged(3);
        play.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))));
        play.Do(new DeclineSpell(Seat.One));
        Assert.Equal(new PendingDecision(DecisionKind.FreeFight, Seat.Two), play.State.Pending);
        Assert.Equal(3, play.M(A(1)).SinMarkers);

        var poor = Engaged(1);
        poor.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))));
        Assert.Equal(new PendingDecision(DecisionKind.FreeFight, Seat.Two), poor.State.Pending);
    }
}
