using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 BLESSING MARKERS (U145): a model's own player may spend them, +1 DICE each on its Success Roll and -1 INJURY
// DICE each on an Injury Roll against it, asked before the opponent's Blood Marker offer. Greedy Hearts places 1 after
// deployment for each enemy model worth 150 ducats or more.
public class BlessingTests
{
    private static BoardPlay Ready()
    {
        var play = new BoardPlay(2).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 BLESSING MARKERS: +1 DICE each on the model's own Success Roll")]
    public void BlessingsHelpTheShot()
    {
        var play = Ready().Bless(A(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)));
        Assert.Equal(new PendingDecision(DecisionKind.SpendBlessings, Seat.One), play.State.Pending);
        play.Refused(new SpendBlessings(Seat.One, 3), ReasonCode.InvalidMarkerCount);
        // +2 DICE: 4 dice, the 2 highest kept.
        var shot = play.Do(new SpendBlessings(Seat.One, 2), 1, 1, 4, 4, 1, 1).Events.OfType<RangedSuccessRolled>().Single();
        Assert.Equal(2, shot.Check.NetDice);
        Assert.Equal(0, play.M(A(1)).BlessingMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 BLESSING MARKERS: on its own Success Roll the model's player is asked before the opponent's Blood Marker offer")]
    public void BlessingsComeBeforeTheOpponentsMarkers()
    {
        var play = Ready().Bless(A(1), 1).Mark(A(1), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)));
        Assert.Equal(new PendingDecision(DecisionKind.SpendBlessings, Seat.One), play.State.Pending);
        play.Do(new SpendBlessings(Seat.One, 1));
        Assert.Equal(new PendingDecision(DecisionKind.SpendMarkersOnSuccessRoll, Seat.Two), play.State.Pending);
        var shot = play.Do(new SpendMarkers(Seat.Two, 1), 1, 1).Events.OfType<RangedSuccessRolled>().Single();
        Assert.Equal(0, shot.Check.NetDice); // +1 for the Blessing, -1 for the Blood Marker
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 BLESSING MARKERS: -1 INJURY DICE each on an Injury Roll against the model, before the Blood Marker offer")]
    public void BlessingsWardOffInjury()
    {
        var play = Ready().Bless(B(1), 1).Mark(B(1), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(new PendingDecision(DecisionKind.SpendBlessings, Seat.Two), play.State.Pending);
        play.Do(new SpendBlessings(Seat.Two, 1));
        Assert.Equal(new PendingDecision(DecisionKind.SpendMarkersOnInjuryRoll, Seat.One), play.State.Pending);
        var injury = play.Do(new SpendMarkers(Seat.One, 0), 6, 6, 1).Events.OfType<InjuryRolled>().Single();
        Assert.Equal(-1, injury.Injury.NetDice);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Greedy Hearts: 1 BLESSING MARKER after deployment per enemy model worth 150 ducats or more")]
    public void GreedHeartsCountTheRichEnemies()
    {
        var setup = new BoardPlay(2, id => id == A(1) ? Rifleman with { GreedyHearts = true } : id == B(1) ? Rifleman with { Valuable = true } : Rifleman);
        setup.ToActivation();
        Assert.Equal(1, setup.M(A(1)).BlessingMarkers);
        Assert.Equal(0, setup.M(A(2)).BlessingMarkers);
    }
}
