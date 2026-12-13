using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U180 GOLEM (Body of Gold) and U181 Too Proud to Fall (rules 1.1 Court variant powers, Warbands 1.0.2 pp. 158, 161).
public class CourtPrideGreedTests
{
    private static BoardPlay Ready(ModelProfile target, int sin = 0)
    {
        var play = new BoardPlay(2, id => id == B(1) ? target : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "6");
        if (sin > 0)
        {
            play.Sin(B(1), sin);
        }
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U180 GOLEM: an Out of Action result is Down instead, every time")]
    public void AGolemIsOnlyTakenDown()
    {
        var play = Ready(Rifleman with { Traits = ModelTraits.Golem });
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 6, 6).Events;
        var injury = events.OfType<InjuryRolled>().Single();
        Assert.Equal(InjuryOutcome.OutOfAction, injury.Injury.Outcome);
        Assert.True(injury.Tough);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, B(2)));
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, A(2)));
        play.Do(new Shoot(Seat.One, A(2), B(1)), 4, 4);
        // Its BLOOD MARKERS are offered to the opponent as usual (GOLEM only stops its own player removing them).
        var again = play.Do(new SpendMarkers(Seat.One, 0), 6, 6).Events.OfType<InjuryRolled>().Single();
        Assert.True(again.Tough);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
    }

    [Fact]
    [Trait("Rule", "U181 Too Proud to Fall: a roll that would take it Down is shown; cast, it stays standing with the markers")]
    public void TooProudStaysStanding()
    {
        var play = Ready(Rifleman with { Traits = ModelTraits.Demonic, TooProud = true }, 3);
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 4, 4).Events;
        Assert.Equal(InjuryOutcome.Down, events.OfType<InjuryForeseen>().Single().Injury.Outcome);
        Assert.Equal(new PendingDecision(DecisionKind.TooProud, Seat.Two), play.State.Pending);
        var answer = play.Do(new StandProud(Seat.Two)).Events;
        Assert.Equal(2, answer.OfType<SpellCast>().Single().Cost);
        var injury = answer.OfType<InjuryRolled>().Single();
        Assert.True(injury.Proud);
        Assert.Equal(InjuryOutcome.NoEffect, injury.Result);
        Assert.Equal(ModelStatus.Standing, play.M(B(1)).Status);
        Assert.Equal(injury.ResultMarkers, play.M(B(1)).BloodMarkers);
        Assert.True(injury.ResultMarkers > 0);
        Assert.Equal(1, play.M(B(1)).SinMarkers);
    }

    [Fact]
    [Trait("Rule", "U181 Too Proud to Fall: declined it falls; not asked without the SIN MARKERS or for a Minor Hit")]
    public void TooProudDeclinedOrNotAsked()
    {
        var proud = Rifleman with { Traits = ModelTraits.Demonic, TooProud = true };
        var play = Ready(proud, 3);
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 4, 4);
        var answer = play.Do(new FallDown(Seat.Two)).Events;
        Assert.False(answer.OfType<InjuryRolled>().Single().Proud);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        Assert.Equal(3, play.M(B(1)).SinMarkers);

        var poor = Ready(proud, 1);
        var events = poor.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 4, 4).Events;
        Assert.DoesNotContain(events, e => e is InjuryForeseen);
        Assert.Equal(ModelStatus.Down, poor.M(B(1)).Status);

        var grazed = Ready(proud, 3);
        var minor = grazed.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1).Events;
        Assert.DoesNotContain(minor, e => e is InjuryForeseen);
    }
}

// U182 Light of Samael (rules 1.1 Court, Pride, cost 2).
public class LightOfSamaelTests
{
    private static readonly ModelProfile Caster = Rifleman with { Traits = ModelTraits.Demonic, LightOfSamael = true };

    private static BoardPlay Ready(int sin)
    {
        var play = new BoardPlay(2, id => id == A(1) ? Caster : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "40", "40").Put(A(2), "4", "6");
        play.Sin(A(1), sin);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U182 Light of Samael: an Injury Roll for the enemy, then a small model is driven back a D6\" away")]
    public void BurnsAndDrivesBack()
    {
        var play = Ready(2);
        var before = play.M(B(1)).Position!.Value;
        var events = play.Do(new CastHex(Seat.One, A(1), SpellKind.LightOfSamael, B(1), 2), 4, 4, 3).Events;
        Assert.Equal(2, events.OfType<SpellCast>().Single().Cost);
        var burned = events.OfType<SamaelBurned>().Single();
        Assert.Equal(InjuryOutcome.Down, burned.Result);
        Assert.Equal(3, burned.Driven);
        var after = play.M(B(1));
        Assert.Equal(ModelStatus.Down, after.Status);
        Assert.Equal(burned.DrivenTo, after.Position);
        Assert.True(after.Position!.Value.X > before.X);
        Assert.Equal(0, play.M(A(1)).SinMarkers);
        play.Refused(new CastHex(Seat.One, A(1), SpellKind.LightOfSamael, B(1), 2), ReasonCode.SpellNotReady);
    }

    [Fact]
    [Trait("Rule", "U182 Light of Samael: an enemy within 24\" only")]
    public void OnlyAnEnemyInReach()
    {
        var play = Ready(4);
        play.Refused(new CastHex(Seat.One, A(1), SpellKind.LightOfSamael, A(2), 2), ReasonCode.NotACandidate);
        play.Refused(new CastHex(Seat.One, A(1), SpellKind.LightOfSamael, B(2), 2), ReasonCode.NotACandidate);
    }
}

// U183 Charge of Hatred (rules 1.1 Court, Wrath).
public class ChargeOfHatredTests
{
    private static readonly ModelProfile Hater = Rifleman with { Traits = ModelTraits.Demonic, ChargeOfHatred = true };

    private static BoardPlay Ready()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Hater : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "14", "2").Put(B(2), "15", "8").Put(A(2), "2", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U183 Charge of Hatred: at the closest enemy in sight it charges 12\" with no roll at all")]
    public void TheClosestEnemyIsChargedWithoutARoll()
    {
        var play = Ready();
        var events = play.Do(new ChargeModel(Seat.One, A(1), B(1))).Events;
        Assert.DoesNotContain(events, e => e is ChargeRolled or HatredRolled);
        Assert.True(events.OfType<ChargeMoved>().Single().Reached);
    }

    [Fact]
    [Trait("Rule", "U183 Charge of Hatred: at another enemy a Risky roll first; a Failure, no move and the activation ends")]
    public void AnotherEnemyNeedsTheRiskyRoll()
    {
        var play = Ready();
        var failed = play.Do(new ChargeModel(Seat.One, A(1), B(2)), 1, 1).Events;
        Assert.Equal(SuccessOutcome.Failure, failed.OfType<HatredRolled>().Single().Check.Outcome);
        Assert.DoesNotContain(failed, e => e is ChargeMoved);
        Assert.Contains(failed, e => e is ActivationEnded);

        var passed = Ready().Do(new ChargeModel(Seat.One, A(1), B(2)), 4, 4).Events;
        Assert.Equal(SuccessOutcome.Success, passed.OfType<HatredRolled>().Single().Check.Outcome);
        Assert.True(passed.OfType<ChargeMoved>().Single().Reached);
    }
}

// U184 Charm of Acedia (rules 1.1 Court, Sloth, cost 1).
public class CharmOfAcediaTests
{
    private static readonly ModelProfile Charmer = Rifleman with { Traits = ModelTraits.Demonic, CharmOfAcedia = true };

    private static BoardPlay Ready()
    {
        var play = new BoardPlay(2, id => id == A(1) ? Charmer : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "30", "30").Put(B(2), "40", "40").Put(A(2), "2", "20");
        play.Sin(A(1), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new CastHex(Seat.One, A(1), SpellKind.CharmOfAcedia, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U184 Charm of Acedia: the next ACTION's first Success Roll is an automatic Success, no dice")]
    public void TheNextRollIsAutomatic()
    {
        var play = Ready();
        Assert.Equal(0, play.M(A(1)).SinMarkers);
        var events = play.Do(new DashModel(Seat.One, A(1), Path(("6", "2")))).Events;
        Assert.Contains(events, e => e is CharmUsed);
        var dash = events.OfType<DashRolled>().Single();
        Assert.True(dash.Check.Automatic);
        Assert.Equal(SuccessOutcome.Success, dash.Check.Outcome);
        Assert.Null(play.State.Charm);
    }

    [Fact]
    [Trait("Rule", "U184 Charm of Acedia: an ACTION without a roll uses it up")]
    public void AnActionWithoutARollUsesItUp()
    {
        var play = Ready();
        play.Do(new MoveModel(Seat.One, A(1), Path(("6", "2"))));
        Assert.Null(play.State.Charm);
        var dash = play.Do(new DashModel(Seat.One, A(1), Path(("8", "2"))), 4, 4).Events.OfType<DashRolled>().Single();
        Assert.False(dash.Check.Automatic);
    }
}

// U185 Forbidden Pleasures (rules 1.1 Court, Lust).
public class ForbiddenPleasuresTests
{
    [Fact]
    [Trait("Rule", "U185 Forbidden Pleasures: before deployment its player picks a friend without DEMONIC: 3 BLOOD MARKERS")]
    public void AFriendIsPickedBeforeDeployment()
    {
        var giver = BoardPlay.Rifleman with { Traits = ModelTraits.Demonic, ForbiddenPleasures = true };
        var play = new BoardPlay(2, id => id == A(1) ? giver : BoardPlay.Rifleman);
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, Rules.Core.Scenarios.ClaimNoMansLand.West));
        Assert.Equal(new PendingDecision(DecisionKind.ForbiddenPleasures, Seat.One), play.State.Pending);
        Assert.Equal([new GivePleasures(Seat.One, A(2)), new GivePleasures(Seat.One, null)], TurnSequence.LegalCommands(play.State));
        play.Refused(new GivePleasures(Seat.One, A(1)), ReasonCode.InvalidChoice);
        play.Refused(new GivePleasures(Seat.One, B(1)), ReasonCode.InvalidChoice);
        // The deployment order roll-off follows the pick.
        var events = play.Do(new GivePleasures(Seat.One, A(2)), 5, 2).Events;
        Assert.Equal(new PleasuresGiven(A(1), A(2)), events.OfType<PleasuresGiven>().Single());
        Assert.Equal(3, play.M(A(2)).BloodMarkers);
        Assert.NotEqual(DecisionKind.ForbiddenPleasures, play.State.Pending?.Kind);
    }
}

// U186 Daemonium Meridianum (rules 1.1 Court, Sloth).
public class DaemoniumTests
{
    [Fact]
    [Trait("Rule", "U186 Daemonium Meridianum: an enemy's move counts the ground within 6\" of it as Difficult")]
    public void EnemiesAreSlowedNearIt()
    {
        var demon = BoardPlay.Rifleman with { Traits = ModelTraits.Demonic, Daemonium = true };
        var play = new BoardPlay(2, id => id == B(1) ? demon : BoardPlay.Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "14", "2").Put(B(2), "40", "40").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        // 6" of open ground would be a full move; 2 1/2" of it lies within 6" of the demon, so it costs too much.
        play.Refused(new MoveModel(Seat.One, A(1), Path(("10", "2"))), ReasonCode.MoveIllegal);
        play.Do(new MoveModel(Seat.One, A(1), Path(("8", "2"))));

        // Far from the demon nobody is slowed.
        var far = new BoardPlay(2, id => id == B(1) ? demon : BoardPlay.Rifleman).ToActivation();
        far.Put(A(1), "4", "2").Put(B(1), "40", "2").Put(B(2), "40", "40").Put(A(2), "4", "30");
        far.Do(new ActivateModel(Seat.One, A(1)));
        far.Do(new MoveModel(Seat.One, A(1), Path(("10", "2"))));
    }
}

// U187 Call of the Flesh (rules 1.1 Court, Lust, cost 2).
public class CallOfTheFleshTests
{
    private static readonly ModelProfile Caller = BoardPlay.Rifleman with { Traits = ModelTraits.Demonic, CallOfTheFlesh = true };

    private static BoardPlay Cast(string bx)
    {
        var play = new BoardPlay(2, id => id == A(1) ? Caller : BoardPlay.Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), bx, "2").Put(B(2), "40", "40").Put(A(2), "4", "30");
        play.Sin(A(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        var events = play.Do(new CastHex(Seat.One, A(1), SpellKind.CallOfTheFlesh, A(1), 2)).Events;
        Assert.Equal(new ActivationEnded(A(1), ActivationEndReason.Spell), events.OfType<ActivationEnded>().Single());
        return play;
    }

    [Fact]
    [Trait("Rule", "U187 Call of the Flesh: the next enemy to activate first moves straight at the caster, and cannot attack it")]
    public void AFarEnemyMovesAtTheCaster()
    {
        var play = Cast("30");
        var events = play.Do(new ActivateModel(Seat.Two, B(1))).Events;
        var lured = events.OfType<LureMoved>().Single();
        Assert.Equal(A(1), lured.Caster);
        Assert.Equal(24, Math.Round(play.M(B(1)).Position!.Value.X.Thousandths / 1000.0));
        Assert.Null(play.State.Lured);
        play.Refused(new Shoot(Seat.Two, B(1), A(1)), ReasonCode.TargetSpurned);
    }

    [Fact]
    [Trait("Rule", "U187 Call of the Flesh: within 12\" of the caster it must charge it first")]
    public void ANearEnemyMustChargeTheCaster()
    {
        var play = Cast("14");
        play.Do(new ActivateModel(Seat.Two, B(1)));
        Assert.Equal(A(1), play.State.MustCharge);
        play.Refused(new MoveModel(Seat.Two, B(1), Path(("20", "2"))), ReasonCode.MustCharge);
        play.Refused(new EndActivation(Seat.Two), ReasonCode.MustCharge);
        var charge = play.Do(new ChargeModel(Seat.Two, B(1), A(1)), 6).Events;
        Assert.True(charge.OfType<ChargeMoved>().Single().Reached);
    }
}
