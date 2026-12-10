using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Blessing of the Serpent Moon (U152) and Slavemaster (U153).
public class CourtCommandTests
{
    private static readonly ModelProfile Demon = Rifleman with { Traits = ModelTraits.Demonic };
    private static readonly ModelProfile Sorcerer = Demon with { SerpentMoon = true };
    private static readonly ModelProfile Master = Demon with { Slavemaster = true };
    private static readonly ModelProfile Fiend = Demon with { ChainFiend = true };

    private static BoardPlay Ready(Func<ModelId, ModelProfile> profileFor)
    {
        var play = new BoardPlay(2, profileFor).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Blessing of the Serpent Moon: cast by the Sorcerer's player before an Injury Roll against it, -1 per 2 SIN MARKERS")]
    public void TheMoonLowersTheInjuryAgainstTheSorcerer()
    {
        var play = Ready(id => id == B(1) ? Sorcerer : Rifleman).Sin(B(1), 4);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(new PendingDecision(DecisionKind.SerpentMoon, Seat.Two), play.State.Pending);
        play.Refused(new InvokeSerpentMoon(Seat.Two, 3), ReasonCode.SpellNotReady);
        play.Refused(new InvokeSerpentMoon(Seat.Two, 6), ReasonCode.SpellNotReady);
        play.Refused(new InvokeSerpentMoon(Seat.One, 2), ReasonCode.NotYourTurn);
        var events = play.Do(new InvokeSerpentMoon(Seat.Two, 4), 4, 4).Events;
        Assert.Equal(4, events.OfType<SpellCast>().Single().Cost);
        var injury = events.OfType<InjuryRolled>().Single();
        Assert.Equal(InjuryOutcome.MinorHit, injury.Result);
        Assert.Equal(0, play.M(B(1)).SinMarkers);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Blessing of the Serpent Moon: declined, the Injury Roll is not changed; not offered with fewer than 2 SIN MARKERS")]
    public void TheMoonCanBeDeclinedAndNeedsTwoSin()
    {
        var play = Ready(id => id == B(1) ? Sorcerer : Rifleman).Sin(B(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4);
        var events = play.Do(new InvokeSerpentMoon(Seat.Two, 0), 4, 4).Events;
        Assert.Equal(new SpellDeclined(B(1), SpellKind.SerpentMoon), events.OfType<SpellDeclined>().Single());
        Assert.Equal(InjuryOutcome.Down, events.OfType<InjuryRolled>().Single().Result);

        var poor = Ready(id => id == B(1) ? Sorcerer : Rifleman).Sin(B(1), 1);
        poor.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Single(poor.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 4, 4).Events.OfType<InjuryRolled>());
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Slavemaster: 1 SIN MARKER, a friendly Chain Fiend within 18\" makes the ordered Shoot ACTION, then the caster goes on")]
    public void TheFiendShootsWhenOrderedAndTheCasterGoesOn()
    {
        var play = Ready(id => id == A(1) ? Master : id == A(2) ? Fiend : Rifleman).Put(A(2), "5", "4").Sin(A(1), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        var cast = play.Do(new CommandFiend(Seat.One, A(1), A(2))).Events;
        Assert.Equal(new FiendChosen(A(1), A(2)), cast.OfType<FiendChosen>().Single());
        Assert.Equal(new PendingDecision(DecisionKind.FiendOrder, Seat.One), play.State.Pending);
        play.Do(new OrderFiend(Seat.One, FiendOrder.Shoot));
        Assert.Equal(A(2), play.State.ActiveModel);
        play.Refused(new MoveModel(Seat.One, A(2), Path(("6", "4"))), ReasonCode.NotCommanded);
        play.Refused(new Shoot(Seat.One, A(1), B(1)), ReasonCode.NotCommanded);
        var shot = play.Do(new Shoot(Seat.One, A(2), B(1)), 1, 1).Events;
        Assert.Contains(new CommandEnded(A(2)), shot);
        Assert.Equal(A(1), play.State.ActiveModel);
        Assert.Null(play.State.Commanded);
        play.Refused(new CommandFiend(Seat.One, A(1), A(2)), ReasonCode.ActionAlreadyTaken);
        // The caster's own Shoot is still open.
        Assert.Single(play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1).Events.OfType<RangedSuccessRolled>());
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Slavemaster: Move (no Charge or Retreat), Sacrifice, and ending the command early")]
    public void MoveSacrificeAndEnd()
    {
        var moving = Ready(id => id == A(1) ? Master : id == A(2) ? Fiend : Rifleman).Put(A(2), "5", "6").Sin(A(1), 1);
        moving.Do(new ActivateModel(Seat.One, A(1)));
        moving.Do(new CommandFiend(Seat.One, A(1), A(2)));
        moving.Do(new OrderFiend(Seat.One, FiendOrder.Move));
        moving.Refused(new ChargeModel(Seat.One, A(2), B(1)), ReasonCode.NotCommanded);
        moving.Do(new MoveModel(Seat.One, A(2), Path(("6", "8"))));
        Assert.Equal(P("6", "8"), moving.M(A(2)).Position);
        Assert.Equal(A(1), moving.State.ActiveModel);

        var sacrificed = Ready(id => id == A(1) ? Master : id == A(2) ? Fiend : Rifleman).Put(A(2), "5", "6").Sin(A(1), 1);
        sacrificed.Do(new ActivateModel(Seat.One, A(1)));
        sacrificed.Do(new CommandFiend(Seat.One, A(1), A(2)));
        sacrificed.Do(new OrderFiend(Seat.One, FiendOrder.Sacrifice));
        Assert.Equal(ModelStatus.OutOfAction, sacrificed.M(A(2)).Status);
        Assert.Equal(A(1), sacrificed.State.ActiveModel);

        var ended = Ready(id => id == A(1) ? Master : id == A(2) ? Fiend : Rifleman).Put(A(2), "5", "6").Sin(A(1), 1);
        ended.Do(new ActivateModel(Seat.One, A(1)));
        ended.Do(new CommandFiend(Seat.One, A(1), A(2)));
        ended.Do(new OrderFiend(Seat.One, FiendOrder.Fight));
        Assert.Contains(new CommandEnded(A(2)), ended.Do(new EndActivation(Seat.One)).Events);
        Assert.Equal(A(1), ended.State.ActiveModel);
        Assert.Null(ended.State.Commanded);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Slavemaster: only a friendly Chain Fiend within 18\", and only with a SIN MARKER to pay")]
    public void SlavemasterNeedsAFiendInReachAndSin()
    {
        var far = Ready(id => id == A(1) ? Master : id == A(2) ? Fiend : Rifleman).Sin(A(1), 1);
        far.Do(new ActivateModel(Seat.One, A(1)));
        far.Refused(new CommandFiend(Seat.One, A(1), A(2)), ReasonCode.NotACandidate);
        far.Refused(new CommandFiend(Seat.One, A(1), B(1)), ReasonCode.NotACandidate);

        var poor = Ready(id => id == A(1) ? Master : id == A(2) ? Fiend : Rifleman).Put(A(2), "5", "6");
        poor.Do(new ActivateModel(Seat.One, A(1)));
        poor.Refused(new CommandFiend(Seat.One, A(1), A(2)), ReasonCode.SpellNotReady);
        Assert.DoesNotContain(TurnSequence.LegalCommands(poor.State), c => c is CommandFiend);

        var rich = Ready(id => id == A(1) ? Master : id == A(2) ? Fiend : Rifleman).Put(A(2), "5", "6").Sin(A(1), 1);
        rich.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Contains(new CommandFiend(Seat.One, A(1), A(2)), TurnSequence.LegalCommands(rich.State));
    }
}
