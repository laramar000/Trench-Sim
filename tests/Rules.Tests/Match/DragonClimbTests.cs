using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U196: climbing onto the Dragon (Scenario VI), on an empty 36" table with the Dragon at 18, 18 (its base reaches 2.362").
public class DragonClimbTests
{
    private static BoardPlay Hunt(int turn = 2, ModelProfile? profile = null, DragonState? dragon = null)
    {
        var play = new BoardPlay(2, _ => profile ?? MeleePlay.Brawler, DragonHunt.TurnLimit, new Scenario(Field("36", [], new BoardPlay().Setup.Scenario!.Battlefield.Zones.ToArray()), []), DragonHunt.ScenarioId).ToActivation();
        play.State = play.State with { Turn = turn, Dragon = dragon ?? new DragonState { At = P("18", "18"), ActedTurn = turn } };
        return play;
    }

    [Fact]
    [Trait("Rule", "U196: a model climbs onto the Dragon by ending a move with its whole base on it; the ground there is Difficult")]
    public void AModelMovesOntoTheDragon()
    {
        var play = Hunt().Put(A(1), "14", "18");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new MoveModel(Seat.One, A(1), Path(("16", "18"))), ReasonCode.MoveIllegal);
        play.Do(new MoveModel(Seat.One, A(1), Path(("17", "18"))));
        Assert.Equal(P("17", "18"), play.M(A(1)).Position);
        Assert.True(DragonHunt.Rides(play.State, play.M(A(1))));
        Assert.Equal(L("3"), SightHeights.StandingHeight(TurnSequence.TableNow(play.State)!, new ModelBody("A1", P("17", "18"), L("0.5")), ModelLevelAt(play, "17", "18")));
        // The last inches are Difficult: 4" on the table costs more than 4".
        Assert.True(play.State.Actions.HasFlag(ActionsTaken.Move));
        Assert.False(Movement.CheckPath(TurnSequence.MoveTable(play.State, A(1))!, new ModelBody("A1", P("14", "18"), L("0.5")), Path(("18", "18")), L("5"), []).IsLegal);
        Assert.True(Movement.CheckPath(TurnSequence.MoveTable(play.State, A(1))!, new ModelBody("A1", P("14", "18"), L("0.5")), Path(("18", "18")), L("8"), []).IsLegal);
    }

    private static ModelPosition ModelLevelAt(BoardPlay play, string x, string y) => Elevation.Of(TurnSequence.TableNow(play.State)!, new ModelBody("A1", P(x, y), L("0.5")));

    [Fact]
    [Trait("Rule", "U196: on the Dragon attacks are Risky, get +1 DICE and lose Inexorable's -1 INJURY DICE; it cannot attack the model")]
    public void ARiderStrikesTheDragon()
    {
        var play = Hunt().Put(A(1), "18", "18").Put(A(2), "15", "18").Put(B(1), "30", "30").Put(B(2), "30", "20");
        var rider = play.M(A(1));
        var beside = play.M(A(2));
        Assert.Equal(DragonHunt.AttackDiceFor(play.State, beside, AttackKind.Melee, 0) + 1, DragonHunt.AttackDiceFor(play.State, rider, AttackKind.Melee, 0));
        var (up, _, _) = DragonHunt.WoundOf(play.State, rider, AttackKind.Melee, 0, false);
        var (_, down, _) = DragonHunt.WoundOf(play.State, beside, AttackKind.Melee, 0, false);
        Assert.Equal((0, 1), (up, down));
        Assert.Equal(A(2), DragonHunt.Prey(play.State));
        Assert.DoesNotContain(DragonHunt.Aim(play.State), b => b.Target == A(1));

        play.Do(new ActivateModel(Seat.One, A(1)));
        // +1 DICE: three dice, all low: a Risky Failure ends the activation (then the Dragon's D6).
        var events = play.Do(new AttackDragon(Seat.One, A(1), AttackKind.Melee, 0), 1, 1, 2, 1).Events;
        var attack = events.OfType<DragonAttacked>().Single();
        Assert.True(attack.Check.Risky);
        Assert.Contains(events, e => e is ActivationEnded { Reason: ActivationEndReason.RiskyFailure });
    }

    [Fact]
    [Trait("Rule", "U196: riders go with the Dragon when it moves, then each makes a Success Roll; a Failure throws it off, an Injury Roll and Down")]
    public void TheDragonCarriesItsRidersAndThrowsOneOff()
    {
        var play = Hunt(dragon: new DragonState { At = P("18", "18"), ActedTurn = 1, ActOwed = true, MoveFirst = true })
            .Put(A(1), "18", "17").Put(A(2), "18", "19").Put(B(1), "18", "31").Put(B(2), "2", "2");
        var hunting = play.State with { ActiveModel = null, Dragon = play.State.Dragon! with { Prey = B(1), Acting = true, ActOwed = false } };
        var (to, crushed) = DragonHunt.Flight(hunting);
        Assert.NotEqual(P("18", "18"), to);
        var moved = Reducer.Apply(hunting, new DragonMoved(to, crushed));
        Assert.Equal(to.Y - L("1"), moved.FindModel(A(1))!.Position!.Value.Y);
        Assert.Equal([A(1), A(2)], moved.LedgesOwed.Select(o => o.Model).ToArray());
        Assert.All(moved.LedgesOwed, o => Assert.True(o.Thrown));
        // A1 holds on standing; A2 fails, lands clear of the Dragon and owes the Fall.
        var held = Reducer.Apply(moved, new LedgeRolled(A(1), SuccessRoll.Roll(new FixedDice([6, 6]))));
        Assert.Equal(ModelStatus.Standing, held.FindModel(A(1))!.Status);
        var landing = Board.LedgeOf(held, held.FindModel(A(2))!)!.Value.Landing;
        var off = Reducer.Apply(held, new LedgeRolled(A(2), SuccessRoll.Roll(new FixedDice([1, 1]))) { Landing = landing });
        Assert.False(DragonHunt.Rides(off, off.FindModel(A(2))!));
        Assert.Equal((A(2), DragonHunt.Back), (off.LedgeFall!.Model, off.LedgeFall.Drop));
    }

    [Fact]
    [Trait("Rule", "U196: Off My Back: an enemy takes a model on the Dragon Down and it falls off; it may hold on instead")]
    public void ARiderTakenDownRollsToHoldOn()
    {
        foreach (var (rolls, off) in new[] { (new[] { 6, 6 }, false), (new[] { 1, 1, 1, 1, 1 }, true) })
        {
            var play = Hunt(profile: Rifleman).Put(A(1), "18", "10").Put(A(2), "2", "2").Put(B(1), "18", "17").Put(B(2), "30", "30");
            play.Do(new ActivateModel(Seat.One, A(1)));
            // Hit, Down, then the roll to hold on (and the Fall's 2D6 +1 INJURY DICE).
            var events = play.Do(new Shoot(Seat.One, A(1), B(1)), [6, 5, 4, 4, .. rolls]).Events;
            Assert.Equal(off, events.OfType<LedgeRolled>().Single().Landing is not null);
            Assert.Equal(off, events.Any(e => e is GloriousDeedCompleted { Deed: GloriousDeed.OffMyBack, Seat: Seat.One, Model: { } m } && m == A(1)));
            Assert.Equal(!off, DragonHunt.Rides(play.State, play.M(B(1))));
            Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        }
    }

    [Fact]
    [Trait("Rule", "U196: Dragon Slayer: 2 VP for the melee kill from its back")]
    public void TheKillFromItsBackIsDragonSlayer()
    {
        Assert.Equal(2, Deeds.PointsFor(GloriousDeed.DragonSlayer));
        foreach (var riding in new[] { true, false })
        {
            var play = Hunt(dragon: new DragonState { At = P("18", "18"), ActedTurn = 2, Undying = 3 })
                .Put(A(1), riding ? "18" : "15", "18").Put(A(2), "2", "2").Put(B(1), "30", "30").Put(B(2), "30", "20");
            play.Do(new ActivateModel(Seat.One, A(1)));
            var events = play.Do(new AttackDragon(Seat.One, A(1), AttackKind.Melee, 0), riding ? [6, 6, 6, 6, 6, 6] : [6, 6, 6, 6]).Events;
            Assert.True(play.State.Dragon!.Slain, string.Join("; ", events));
            Assert.Equal(riding, events.Any(e => e is GloriousDeedCompleted { Deed: GloriousDeed.DragonSlayer }));
        }
    }

    [Fact]
    [Trait("Rule", "U194: a warband whose last model the Dragon takes Out of Action has lost at once, whatever the phase")]
    public void TheDragonCanEndTheMatch()
    {
        var play = Hunt().Put(A(1), "2", "2").Put(A(2), "2", "8").Put(B(1), "30", "30").Put(B(2), "30", "20");
        var over = play.State with { Models = [.. play.State.Models.Select(m => m.Seat == Seat.Two ? m with { Status = ModelStatus.OutOfAction, Position = null } : m)], Phase = Phase.Morale };
        Assert.Equal(Seat.One, Reducer.Apply(over, new MatchEnded(Seat.One, OutcomeReason.AllEnemiesOutOfAction)).Outcome!.Winner);
    }
}
