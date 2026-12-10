using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// A CLEAVE Fight's later attacks are not given up when a decision before an Injury Roll is answered in between
// (Blessings, a spell, Bodyguard, Abyssal Claws held).
public class CleaveOfferTests
{
    [Fact]
    [Trait("Rule", "U100 CLEAVE with U145: answering the Blessing offer keeps the Fight's next attack")]
    public void ABlessingAnswerKeepsTheNextAttack()
    {
        var play = new BoardPlay(1, id => id == A(1) ? Brawler with { MeleeWeaponCleave = 2 } : Brawler).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5", "2");
        play.Bless(B(1), 1);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(new PendingDecision(DecisionKind.SpendBlessings, Seat.Two), play.State.Pending);
        play.Do(new SpendBlessings(Seat.Two, 0), 1, 2);
        Assert.NotNull(play.State.AttacksLeft);
        // The second attack follows.
        Assert.Null(TurnSequence.Check(play.State, new FightModel(Seat.One, A(1), B(1))));
    }

    [Fact]
    [Trait("Rule", "U100 CLEAVE with U158: holding the Abyssal Claws move keeps the Fight's next attack")]
    public void HoldingTheClawsKeepsTheNextAttack()
    {
        var play = new BoardPlay(1, id => id == A(1) ? Brawler with { MeleeWeaponCleave = 2, AbyssalClaws = true } : Brawler).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 4, 4);
        Assert.Equal(new PendingDecision(DecisionKind.ClawMove, Seat.One), play.State.Pending);
        play.Do(new HoldClaws(Seat.One));
        Assert.NotNull(play.State.AttacksLeft);
    }
}
