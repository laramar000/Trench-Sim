using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U208 on): the battlekit and abilities GearRules plays.
public class GearTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("24"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Length.Zero, hasMeleeWeapon: true);

    // A1 active at (4,2), B1 where the test wants it, the others far apart.
    private static BoardPlay Table(ModelProfile one, ModelProfile two, string bx = "12", string by = "2", Action<BoardPlay>? before = null)
    {
        var play = new BoardPlay(3, id => id == A(1) ? one : id == B(1) ? two : Blade).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), bx, by).Put(A(2), "4", "46").Put(A(3), "24", "46").Put(B(2), "40", "46").Put(B(3), "44", "46");
        before?.Invoke(play);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U208: Homunculus Bird: an enemy within 1\" must pass a Risky roll to Retreat")]
    public void TheBirdHoldsARetreater()
    {
        var play = Table(Blade, Blade with { Gear = Gear.BirdHeld }, bx: "5.4");
        var held = play.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))), 1, 2);
        Assert.Equal(SuccessOutcome.Failure, held.Events.OfType<GearTested>().Single().Check.Outcome);
        Assert.Empty(held.Events.OfType<RetreatResolved>());
        Assert.Null(play.State.ActiveModel);
        Assert.Equal(P("4", "2"), play.M(A(1)).Position);

        play = Table(Blade, Blade with { Gear = Gear.BirdHeld }, bx: "5.4");
        play.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))), 4, 4);
        Assert.Equal(DecisionKind.FreeFight, play.State.Pending!.Kind);
        play.Do(new DeclineFreeFights(Seat.Two));
        Assert.Equal(P("1.5", "2"), play.M(A(1)).Position);
    }

    [Fact]
    [Trait("Rule", "U208: Homunculus Bird: its roll takes the opponent's markers like any Success Roll")]
    public void MarkersCountOnTheBirdsRoll()
    {
        var play = Table(Blade, Blade with { Gear = Gear.BirdHeld }, bx: "5.4", before: p => p.Mark(A(1), 1));
        play.Do(new RetreatModel(Seat.One, A(1), Path(("1.5", "2"))));
        Assert.Equal(DecisionKind.SpendMarkersOnSuccessRoll, play.State.Pending!.Kind);
        var rolled = play.Do(new SpendMarkers(Seat.Two, 1), 6, 4, 1);
        Assert.Equal(SuccessOutcome.Failure, rolled.Events.OfType<GearTested>().Single().Check.Outcome);
    }

    [Fact]
    [Trait("Rule", "U208: Standard of Greed: an enemy ending a charge within 1\" is taken Down unless it passes a Success Roll")]
    public void TheStandardFellsAChargerThatFails()
    {
        var play = Table(Blade, Blade with { Gear = Gear.GreedFells }, bx: "9");
        var fell = play.Do(new ChargeModel(Seat.One, A(1), B(1)), 4, 1, 2);
        Assert.Equal(ModelStatus.Down, play.M(A(1)).Status);
        Assert.Equal(Gear.GreedFells, fell.Events.OfType<GearTested>().Single().What);
        Assert.Null(play.State.ActiveModel);

        play = Table(Blade, Blade with { Gear = Gear.GreedFells }, bx: "9");
        play.Do(new ChargeModel(Seat.One, A(1), B(1)), 4, 4, 4);
        Assert.Equal(ModelStatus.Standing, play.M(A(1)).Status);
        Assert.Equal(A(1), play.State.ActiveModel);
        Assert.Null(TurnSequence.Check(play.State, new FightModel(Seat.One, A(1), B(1))));
    }

    [Fact]
    [Trait("Rule", "U208: Standard of Greed: no roll for a charge that ends elsewhere")]
    public void TheStandardIsQuietFarAway()
    {
        var play = Table(Blade, Blade, bx: "9");
        Assert.Empty(play.Do(new ChargeModel(Seat.One, A(1), B(1)), 4).Events.OfType<GearTested>());
    }
}
