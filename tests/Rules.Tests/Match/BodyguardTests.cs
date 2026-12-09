using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 Bodyguard (U142): when a model is hit by one enemy attack, its player may have a standing friend with
// Bodyguard and the same faction keyword (PILGRIM or CULT) within 1" take the hit: the Injury Roll is made against the
// Bodyguard. Not against a blast. Asked before the Blood Marker offer.
public class BodyguardTests
{
    private static readonly ModelProfile Pilgrim = Rifleman with { Traits = ModelTraits.Pilgrim };
    private static readonly ModelProfile Giant = Rifleman with { Traits = ModelTraits.Pilgrim, Guards = true };
    private static readonly ModelProfile Brawler = new(L("6"), L("0.5"), L("18"), hasMeleeWeapon: true);

    // A1 shoots at B1 at (10, 2); B2 (the guard unless guard is false) stands at (10, b2Y).
    private static BoardPlay Shot(ModelProfile? target = null, ModelProfile? guard = null, string b2Y = "3.2")
    {
        var play = new BoardPlay(2, id => id == B(1) ? target ?? Pilgrim : id == B(2) ? guard ?? Giant : Brawler).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "10", b2Y).Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Bodyguard: the Bodyguard takes the hit and the Injury Roll is made against it")]
    public void TheBodyguardTakesTheHit()
    {
        var play = Shot();
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(new PendingDecision(DecisionKind.Bodyguard, Seat.Two), play.State.Pending);
        Assert.Equal(B(2), Assert.Single(TurnSequence.Guards(play.State)));
        var events = play.Do(new GuardHit(Seat.Two, B(2)), 6, 6).Events;
        Assert.Equal(new HitTakenByGuard(B(2), B(1)), events.OfType<HitTakenByGuard>().Single());
        Assert.Equal(B(2), events.OfType<InjuryRolled>().Single().Target);
        Assert.Equal((ModelStatus.Standing, ModelStatus.OutOfAction), (play.M(B(1)).Status, play.M(B(2)).Status));
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Bodyguard: its player may let the hit stay")]
    public void TheHitMayStay()
    {
        var play = Shot();
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4);
        play.Refused(new GuardHit(Seat.One, B(2)), ReasonCode.NotYourTurn);
        play.Refused(new GuardHit(Seat.Two, B(1)), ReasonCode.NotACandidate);
        var events = play.Do(new DeclineGuard(Seat.Two), 6, 6).Events;
        Assert.Equal(B(1), events.OfType<InjuryRolled>().Single().Target);
        Assert.Equal(ModelStatus.OutOfAction, play.M(B(1)).Status);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Bodyguard: only a friend with the same faction keyword, standing, within 1\"")]
    public void OnlyANearbyFriendOfTheFaithGuards()
    {
        // The target is no PILGRIM.
        var stranger = Shot(target: Rifleman);
        stranger.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1);
        Assert.Null(stranger.State.Pending);

        // The guard stands more than 1" away.
        var far = Shot(b2Y: "4.2");
        far.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1);
        Assert.Null(far.State.Pending);

        // No Bodyguard at all: nothing is asked and nothing new is hashed.
        var none = Shot(guard: Pilgrim);
        none.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1);
        Assert.Null(none.State.Pending);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Bodyguard: asked before the offer to spend the target's Blood Markers, which then are the guard's")]
    public void TheMarkerOfferFollowsTheGuard()
    {
        var play = Shot();
        play.Mark(B(2), 2);
        play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(DecisionKind.Bodyguard, play.State.Pending!.Kind);
        play.Do(new GuardHit(Seat.Two, B(2)));
        Assert.Equal(new PendingDecision(DecisionKind.SpendMarkersOnInjuryRoll, Seat.One), play.State.Pending);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Bodyguard: a melee hit too")]
    public void AMeleeHitCanBeTaken()
    {
        var play = Shot(b2Y: "3.2");
        play.Put(A(1), "9", "1.2");
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4);
        Assert.Equal(DecisionKind.Bodyguard, play.State.Pending!.Kind);
        var events = play.Do(new GuardHit(Seat.Two, B(2)), 1, 1).Events;
        Assert.Equal(B(2), events.OfType<InjuryRolled>().Single().Target);
    }
}
