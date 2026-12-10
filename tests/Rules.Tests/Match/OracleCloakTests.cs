using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U159: Oracle Beast Cloak (rules 1.1, Court spell, cost 3): once per Turn, after an Injury Roll for its model, the
// result becomes No Effect. The roll is shown first, then its player chooses.
public class OracleCloakTests
{
    private static readonly ModelProfile Cloaked = Rifleman with { Traits = ModelTraits.Demonic, OracleCloak = true };

    private static BoardPlay Ready(int sin)
    {
        var play = new BoardPlay(2, id => id == B(1) ? Cloaked : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "6");
        play.Sin(B(1), sin);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U159 Oracle Beast Cloak: the roll is shown, then cast for 3 SIN MARKERS it is No Effect")]
    public void CastAfterTheRollMakesItNoEffect()
    {
        var play = Ready(4);
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 4, 4).Events;
        Assert.Equal(InjuryOutcome.Down, events.OfType<InjuryForeseen>().Single().Injury.Outcome);
        Assert.DoesNotContain(events, e => e is InjuryRolled);
        Assert.Equal(new PendingDecision(DecisionKind.OracleCloak, Seat.Two), play.State.Pending);
        play.Refused(new CloakInjury(Seat.One), ReasonCode.NotYourTurn);
        var answer = play.Do(new CloakInjury(Seat.Two)).Events;
        Assert.Equal(3, answer.OfType<SpellCast>().Single().Cost);
        var injury = answer.OfType<InjuryRolled>().Single();
        Assert.True(injury.Cloaked);
        Assert.Equal(InjuryOutcome.Down, injury.Injury.Outcome);
        Assert.Equal(InjuryOutcome.NoEffect, injury.Result);
        Assert.Equal(ModelStatus.Standing, play.M(B(1)).Status);
        Assert.Equal(1, play.M(B(1)).SinMarkers);
        Assert.Null(play.State.Foreseen);
    }

    [Fact]
    [Trait("Rule", "U159 Oracle Beast Cloak: kept, the roll shown is the one that takes effect")]
    public void KeptTheRollStands()
    {
        var play = Ready(4);
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 4, 4);
        var answer = play.Do(new KeepInjury(Seat.Two)).Events;
        Assert.Equal(new SpellDeclined(B(1), SpellKind.OracleCloak), answer.OfType<SpellDeclined>().Single());
        var injury = answer.OfType<InjuryRolled>().Single();
        Assert.False(injury.Cloaked);
        Assert.Equal(InjuryOutcome.Down, injury.Result);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        Assert.Equal(4, play.M(B(1)).SinMarkers);
    }

    [Fact]
    [Trait("Rule", "U159 Oracle Beast Cloak: not asked with fewer than 3 SIN MARKERS, asked on a Minor Hit")]
    public void NotAskedWhenItCannotHelpOrBePaid()
    {
        var poor = Ready(2);
        var events = poor.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 4, 4).Events;
        Assert.DoesNotContain(events, e => e is InjuryForeseen);
        Assert.Equal(InjuryOutcome.Down, events.OfType<InjuryRolled>().Single().Result);

        // A Minor Hit is asked about too: its BLOOD MARKER is something to cloak.
        var grazed = Ready(4);
        var minor = grazed.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1).Events;
        Assert.Equal(InjuryOutcome.MinorHit, minor.OfType<InjuryForeseen>().Single().Injury.Outcome);
    }

    [Fact]
    [Trait("Rule", "U159 Oracle Beast Cloak: once per Turn")]
    public void OncePerTurn()
    {
        var play = Ready(6);
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 4, 4);
        play.Do(new CloakInjury(Seat.Two));
        Assert.Equal(3, play.M(B(1)).SinMarkers);
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, B(2)));
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, A(2)));
        var events = play.Do(new Shoot(Seat.One, A(2), B(1)), 4, 4, 4, 4).Events;
        Assert.DoesNotContain(events, e => e is InjuryForeseen);
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
    }
}
