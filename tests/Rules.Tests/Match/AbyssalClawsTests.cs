using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// U158: Abyssal Claws (Warbands p. 108, rules 1.1): once per Turn, after an attack with the claws takes a target Down or
// Out of Action, the model may move up to 3" (no free strikes); ending within 1" of another enemy it may fight again.
public class AbyssalClawsTests
{
    private static readonly ModelProfile Clawed = Brawler with { AbyssalClaws = true };

    // A1 (claws) in contact with B1; B2 2.5" further east, out of reach.
    private static BoardPlay Ready()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Clawed : Brawler).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5", "2").Put(B(2), "8.5", "2").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    // The fight takes B1 Down (4+4 hits, 4+4 is Down); A1's player is asked about the claws.
    private static BoardPlay Downed()
    {
        var play = Ready();
        var events = play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 4, 4).Events;
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        Assert.Equal(new DecisionRequested(DecisionKind.ClawMove, Seat.One), events.Last());
        return play;
    }

    [Fact]
    [Trait("Rule", "U158 Abyssal Claws: a 3\" move after taking a target Down; within 1\" of another enemy it fights again")]
    public void TheClawsMoveOnAndFightAgain()
    {
        var play = Downed();
        var to = P("7", "2");
        var moved = play.Do(new ClawStep(Seat.One, to)).Events.OfType<ClawMoved>().Single();
        Assert.True(moved.FightsAgain);
        Assert.Equal(to, play.M(A(1)).Position);
        Assert.Null(TurnSequence.Check(play.State, new FightModel(Seat.One, A(1), B(2))));
        // Once per Turn: taking B2 Down asks nothing more.
        var again = play.Do(new FightModel(Seat.One, A(1), B(2)), 4, 4, 4, 4).Events;
        Assert.Equal(ModelStatus.Down, play.M(B(2)).Status);
        Assert.DoesNotContain(again, e => e is DecisionRequested { Kind: DecisionKind.ClawMove });
    }

    [Fact]
    [Trait("Rule", "U158 Abyssal Claws: up to 3\", and a move that ends away from enemies does not fight again")]
    public void TheMoveIsAtMostThreeInches()
    {
        var play = Downed();
        play.Refused(new ClawStep(Seat.One, P("4", "6")), ReasonCode.MoveIllegal);
        var moved = play.Do(new ClawStep(Seat.One, P("4", "4.5"))).Events.OfType<ClawMoved>().Single();
        Assert.False(moved.FightsAgain);
        play.Refused(new FightModel(Seat.One, A(1), B(2)), ReasonCode.ActionAlreadyTaken);
    }

    [Fact]
    [Trait("Rule", "U158 Abyssal Claws: the player may stay")]
    public void ThePlayerMayStay()
    {
        var play = Downed();
        play.Do(new HoldClaws(Seat.One));
        Assert.Equal(P("4", "2"), play.M(A(1)).Position);
        Assert.Null(play.State.Pending);
    }

    [Fact]
    [Trait("Rule", "U158 Abyssal Claws: only a hit that takes the target Down or Out of Action")]
    public void AWoundAsksNothing()
    {
        var play = Ready();
        var events = play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 1, 2).Events;
        Assert.Equal(ModelStatus.Standing, play.M(B(1)).Status);
        Assert.DoesNotContain(events, e => e is DecisionRequested { Kind: DecisionKind.ClawMove });
    }

    // ---- After a free strike (U246) ----

    private static readonly ModelProfile Striker = Clawed with { Gear = Gear.ClawsStrike };

    // A1 retreats from B1 (claws), east to west; A2 stands where the test puts it. The free strike hits with 4+4.
    private static BoardPlay Struck(string ax, string ay, ModelProfile? claws = null, params int[] dice)
    {
        var play = new BoardPlay(3, id => id == B(1) ? claws ?? Striker : Brawler).ToActivation();
        play.Put(A(1), "10", "10").Put(B(1), "11.4", "10").Put(A(2), ax, ay).Put(A(3), "2", "30").Put(B(2), "30", "30").Put(B(3), "30", "34");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new RetreatModel(Seat.One, A(1), Path(("6", "10"))));
        play.Do(new FreeFight(Seat.Two, B(1)), dice.Length > 0 ? dice : [4, 4, 4, 4]);
        return play;
    }

    [Fact]
    [Trait("Rule", "U246 Abyssal Claws after a free strike: the activation waits for the move, then for one Fight with the claws")]
    public void AFreeStrikeMovesOnAndFightsAgain()
    {
        var play = Struck("12", "14.8");
        // It fell where it got just outside the striker's 1" (U130); its activation waits.
        Assert.Equal(ModelStatus.Down, play.M(A(1)).Status);
        Assert.Equal(P("9.399", "10"), play.M(A(1)).Position);
        Assert.Equal((new PendingDecision(DecisionKind.ClawMove, Seat.Two), A(1)), (play.State.Pending, play.State.ActiveModel));
        play.Refused(new ClawStep(Seat.One, P("12", "13")), ReasonCode.NotYourTurn);
        play.Refused(new ClawStep(Seat.Two, P("12", "13.5")), ReasonCode.MoveIllegal);

        var moved = play.Do(new ClawStep(Seat.Two, P("11.8", "12.9"))).Events;
        Assert.True(moved.OfType<ClawMoved>().Single().FightsAgain);
        Assert.DoesNotContain(moved, e => e is ActivationEnded);
        Assert.Equal(B(1), play.State.ActiveModel);
        play.Refused(new MoveModel(Seat.Two, B(1), Path(("12", "12"))), ReasonCode.NotCommanded);
        play.Refused(new ActivateModel(Seat.One, A(2)), ReasonCode.ActivationInProgress);

        var fight = play.Do(new FightModel(Seat.Two, B(1), A(2)), 4, 4, 4, 4).Events;
        Assert.Equal(ModelStatus.Down, play.M(A(2)).Status);
        Assert.DoesNotContain(fight, e => e is DecisionRequested { Kind: DecisionKind.ClawMove });
        // Back to the struck model, whose activation ends; B1 has not used its own.
        Assert.Equal([new CommandEnded(B(1)), new ActivationEnded(A(1), ActivationEndReason.TakenDown)], fight.TakeLast(2));
        Assert.Null(play.State.ActiveModel);
        Assert.Null(play.State.Commanded);
        Assert.False(play.M(B(1)).ActivatedThisTurn);
        Assert.Null(TurnSequence.Check(play.State, new ActivateModel(Seat.Two, B(1))));

        // Once per Turn, its own activation included.
        play.Do(new ActivateModel(Seat.Two, B(1)));
        play.Put(A(3), "13.1", "12.9");
        Assert.DoesNotContain(play.Do(new FightModel(Seat.Two, B(1), A(3)), 4, 4, 4, 4).Events, e => e is DecisionRequested { Kind: DecisionKind.ClawMove });
    }

    [Fact]
    [Trait("Rule", "U246: staying, or ending away from other enemies, ends the struck model's activation at once")]
    public void StayingOrMovingClearEndsTheActivation()
    {
        foreach (var answer in new Command[] { new HoldClaws(Seat.Two), new ClawStep(Seat.Two, P("13", "10")) })
        {
            var play = Struck("12", "14.8");
            Assert.Equal(new ActivationEnded(A(1), ActivationEndReason.TakenDown), play.Do(answer).Events.Last());
            Assert.Null(play.State.ActiveModel);
        }
    }

    [Fact]
    [Trait("Rule", "U246: the offer comes after an Out of Action result too, and the fight may be left")]
    public void OutOfActionAsksTooAndTheFightMayBeLeft()
    {
        var play = Struck("12", "14.8", null, 4, 4, 6, 6);
        Assert.Equal(ModelStatus.OutOfAction, play.M(A(1)).Status);
        play.Do(new ClawStep(Seat.Two, P("11.8", "12.9")));
        Assert.Equal(new ActivationEnded(A(1), ActivationEndReason.TakenDown), play.Do(new EndActivation(Seat.Two)).Events.Last());
    }

    [Fact]
    [Trait("Rule", "U246: a free strike's CLEAVE attacks are all made before the move; the Fight has them too, no other weapon")]
    public void CleaveComesBeforeTheMove()
    {
        var play = Struck("12", "14.8", Striker with { MeleeWeaponCleave = 2, SecondMeleeWeapon = new Weapon(Rules.Core.Geometry.Length.Zero) }, 4, 4, 4, 4, 1, 1);
        Assert.Equal(DecisionKind.ClawMove, play.State.Pending!.Kind);
        play.Do(new ClawStep(Seat.Two, P("11.8", "12.9")));
        play.Refused(new FightModel(Seat.Two, B(1), A(2)) { Weapon = 1 }, ReasonCode.NotCommanded);
        play.Do(new FightModel(Seat.Two, B(1), A(2)), 1, 1);
        Assert.Equal(B(1), play.State.ActiveModel);
        Assert.Equal(new ActivationEnded(A(1), ActivationEndReason.TakenDown), play.Do(new FightModel(Seat.Two, B(1), A(2)), 1, 1).Events.Last());
    }

    [Fact]
    [Trait("Rule", "U246: a RISKY failure in that Fight ends the Fight, and the struck model's activation as it would have")]
    public void ARiskyFailureEndsOnlyTheFight()
    {
        var play = Struck("12", "14.8", Striker with { MeleeWeaponKeywords = WeaponKeywords.Risky });
        play.Do(new ClawStep(Seat.Two, P("11.8", "12.9")));
        var fight = play.Do(new FightModel(Seat.Two, B(1), A(2)), 1, 1).Events;
        Assert.Equal([new CommandEnded(B(1)), new ActivationEnded(A(1), ActivationEndReason.TakenDown)], fight.TakeLast(2));
        Assert.False(play.State.MustEndActivation);
    }

    [Fact]
    [Trait("Rule", "U246 with U142: a Bodyguard taken Down for the retreater asks once the Retreat is over; the retreater's activation goes on")]
    public void ABodyguardTakenDownAsksAfterTheRetreat()
    {
        var pilgrim = Brawler with { Traits = ModelTraits.Pilgrim };
        var play = new BoardPlay(3, id => id == B(1) ? Striker : id == A(2) ? pilgrim with { Guards = true } : pilgrim).ToActivation();
        play.Put(A(1), "10", "10").Put(B(1), "11.4", "10").Put(A(2), "10", "11.5").Put(A(3), "12", "14.8").Put(B(2), "30", "30").Put(B(3), "30", "34");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new RetreatModel(Seat.One, A(1), Path(("6", "10"))));
        play.Do(new FreeFight(Seat.Two, B(1)), 4, 4);
        play.Do(new GuardHit(Seat.One, A(2)), 4, 4);
        Assert.Equal(P("6", "10"), play.M(A(1)).Position);
        Assert.Equal(DecisionKind.ClawMove, play.State.Pending!.Kind);
        play.Do(new ClawStep(Seat.Two, P("11.8", "12.9")));
        play.Do(new FightModel(Seat.Two, B(1), A(3)), 1, 1);
        Assert.Equal((A(1), true), (play.State.ActiveModel, play.State.Actions.HasFlag(ActionsTaken.Retreat)));
        play.Do(new EndActivation(Seat.One));
    }

    [Fact]
    [Trait("Rule", "U246: a match set up before the rule was played keeps its events and hashes")]
    public void AnOlderSetupIsNotAsked() => Assert.Null(Struck("12", "14.8", Clawed).State.ActiveModel);

    [Fact]
    [Trait("Rule", "U246: whole bot matches with claws on both sides end, and the log replays")]
    public void BotMatchesWithClawsEnd()
    {
        var failures = new List<string>();
        var lent = 0;
        for (var seed = 1; seed <= 40; seed++)
        {
            var warbands = Sim.Content.Load(Sim.Content.MeleePath()).Select(w => w with
            {
                Models = [.. w.Models.Select((m, i) => m with { Profile = m.Profile with { AbyssalClaws = m.Profile.HasMeleeWeapon, Gear = Gear.ClawsStrike, Guards = i % 2 == 0, BurstingGut = i % 3 == 1, Perks = i % 4 == 1 ? Perks.Buzzing : Perks.None, Traits = m.Profile.Traits | ModelTraits.Pilgrim } })],
            }).ToList();
            var result = Sim.Runner.Run(seed, warbands);
            if (!result.Terminal)
            {
                failures.Add(result.Describe());
            }
            lent += result.Log.OfType<CommandEnded>().Count();
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.True(lent > 0, "no free strike's claws fought again");
    }
}
