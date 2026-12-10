using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U156): a Plague Thrall's Bursting Gut, its Burst ACTION (the Trigger ACTION): every other model within 3"
// takes a hit with -1 INJURY DICE, GAS and INFECTION MARKERS; then the Thrall is taken Out of Action (no roll).
public class BurstingGutTests
{
    private static readonly ModelProfile Thrall = Brawler with { BurstingGut = true };

    // A1 (the Thrall, 10, 10) is activated. B1 is 0.1" away, A2 (a friend) 1.5" away; A3 and B3 are far off.
    private static BoardPlay Near(ModelProfile? b1 = null)
    {
        var play = new BoardPlay(3, id => id == A(1) ? Thrall : id == B(1) ? b1 ?? Brawler : Brawler).ToActivation();
        play.Put(A(1), "10", "10").Put(B(1), "11.1", "10").Put(B(2), "30", "10").Put(A(2), "10", "12.5")
            .Put(A(3), "2", "30").Put(B(3), "30", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U156 Bursting Gut: -1 INJURY DICE, GAS and INFECTION on each model within 3\", then the Thrall is Out of Action")]
    public void TheGutHitsEveryoneNearThenTheThrallIsGone()
    {
        var play = Near();
        // Each hit: 3 dice with -1 INJURY DICE -> 3 dice, the lowest two kept: A2 2, 2, 6 (Minor Hit), B1 3, 3, 6 (Minor Hit).
        var hitOrder = play.State.Models.Select(m => m.Id).Where(id => id == A(2) || id == B(1)).ToList();
        var dice = hitOrder.SelectMany(id => id == A(2) ? new[] { 2, 2, 6 } : new[] { 3, 3, 6 }).ToArray();
        var events = play.Do(new TriggerMartyrdom(Seat.One, A(1)), dice).Events;
        var triggered = events.OfType<MartyrdomTriggered>().Single();
        Assert.Equal(hitOrder.Append(A(1)).ToList(), triggered.Hit.ToList());
        Assert.Empty(triggered.Close);
        var injuries = events.OfType<InjuryRolled>().ToList();
        Assert.Equal(hitOrder, injuries.Select(i => i.Target).ToList());
        Assert.All(injuries, i => Assert.Equal(-1, i.Injury.NetDice));
        Assert.All(injuries, i => Assert.Equal(1, i.ExtraMarkers));
        // INFECTION MARKERS instead of BLOOD: the Minor Hit's marker and GAS's extra one.
        Assert.Equal((0, 2, 0, 2), (play.M(B(1)).BloodMarkers, play.M(B(1)).InfectionMarkers, play.M(A(2)).BloodMarkers, play.M(A(2)).InfectionMarkers));
        Assert.Equal(new GutSpent(A(1)), events.OfType<GutSpent>().Single());
        Assert.Equal(ModelStatus.OutOfAction, play.M(A(1)).Status);
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U156 Bursting Gut: with nobody within 3\" the Thrall still bursts; a NEGATE GAS model takes no GAS marker")]
    public void AloneOrAgainstNegateGas()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Thrall : Brawler).ToActivation();
        play.Put(A(1), "10", "10").Put(B(1), "30", "10").Put(A(2), "2", "30").Put(B(2), "30", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new TriggerMartyrdom(Seat.One, A(1))).Events;
        Assert.Empty(events.OfType<InjuryRolled>());
        Assert.Equal(ModelStatus.OutOfAction, play.M(A(1)).Status);

        var masked = Near(Brawler with { Negates = WeaponKeywords.Gas });
        var hitOrder = masked.State.Models.Select(m => m.Id).Where(id => id == A(2) || id == B(1)).ToList();
        var injuries = masked.Do(new TriggerMartyrdom(Seat.One, A(1)), [.. hitOrder.SelectMany(_ => new[] { 2, 2, 6 })]).Events.OfType<InjuryRolled>().ToList();
        Assert.Equal(0, injuries.Single(i => i.Target == B(1)).ExtraMarkers);
    }
    // U164: Seat Two's B1 (18, 10) is activated; the Thrall A1 (10, 10) waits; A2 and the rest are far off.
    private static BoardPlay Waiting()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Thrall : Brawler).ToActivation(Seat.Two);
        play.Put(A(1), "10", "10").Put(B(1), "18", "10").Put(A(2), "2", "30").Put(B(2), "30", "30");
        play.Do(new ActivateModel(Seat.Two, B(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U164 Bursting Gut: an enemy that ends a move within 3\" lets the Thrall's player burst it then")]
    public void AnEnemyEndingAMoveCloseCanBeBurstOn()
    {
        var play = Waiting();
        var moved = play.Do(new MoveModel(Seat.Two, B(1), Path(("12.5", "10")))).Events;
        Assert.Equal(new DecisionRequested(DecisionKind.Burst, Seat.One), moved.Last());
        play.Refused(new BurstGut(Seat.Two), ReasonCode.NotYourTurn);
        // B1's roll: 3 dice, -1 INJURY DICE: 6, 6, 1 keeps 1 and 6 = 7, Down.
        var events = play.Do(new BurstGut(Seat.One), 6, 6, 1).Events;
        Assert.Equal(A(1), events.OfType<MartyrdomTriggered>().Single().Model);
        Assert.Equal(B(1), events.OfType<InjuryRolled>().Single().Target);
        Assert.Equal(A(1), events.OfType<GutSpent>().Single().Model);
        Assert.Equal((ModelStatus.OutOfAction, ModelStatus.Down), (play.M(A(1)).Status, play.M(B(1)).Status));
        Assert.Contains(events, e => e is ActivationEnded { Model: var m, Reason: ActivationEndReason.TakenDown } && m == B(1));
    }

    [Fact]
    [Trait("Rule", "U164 Bursting Gut: the Thrall's player may hold it; a move that ends further away asks nothing")]
    public void TheGutCanBeHeld()
    {
        var play = Waiting();
        play.Do(new MoveModel(Seat.Two, B(1), Path(("16", "10"))));
        Assert.Null(play.State.Pending);
        var dashed = play.Do(new DashModel(Seat.Two, B(1), Path(("12.5", "10"))), 6, 6).Events;
        Assert.Equal(new DecisionRequested(DecisionKind.Burst, Seat.One), dashed.Last());
        var held = play.Do(new HoldGut(Seat.One)).Events;
        Assert.Equal(new GutHeld(A(1)), held.OfType<GutHeld>().Single());
        Assert.Null(play.State.Pending);
        Assert.Equal((ModelStatus.Standing, (ModelId?)B(1)), (play.M(A(1)).Status, play.State.ActiveModel));
    }
}

