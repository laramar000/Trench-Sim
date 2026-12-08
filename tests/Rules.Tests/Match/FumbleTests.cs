using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U132): FUMBLE. A Ranged Attack's Success Roll of exactly 2 hits the model using the weapon instead.
public class FumbleTests
{
    private static readonly ModelProfile Thrower = new(L("6"), L("0.5"), L("18")) { RangedWeaponKeywords = WeaponKeywords.Fumble };

    private static BoardPlay Play(ModelProfile attacker, int perSide = 1)
    {
        var play = new BoardPlay(perSide, id => id.Value.StartsWith('A') ? attacker : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "12", "2");
        if (perSide > 1)
        {
            play.Put(A(2), "5.5", "2").Put(B(2), "30", "30");
        }
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "FUMBLE, rules 1.1: a roll of 2 hits the attacker instead of the target")]
    public void ARollOfTwoHitsTheAttacker()
    {
        var play = Play(Thrower);
        var result = play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1, 1, 2); // fumble, then a Minor Hit
        Assert.True(result.Events.OfType<RangedSuccessRolled>().Single().Fumbled);
        var injury = result.Events.OfType<InjuryRolled>().Single();
        Assert.Equal((A(1), A(1), InjuryOutcome.MinorHit), (injury.Attacker, injury.Target, injury.Result));
        Assert.Equal(1, play.M(A(1)).BloodMarkers);
        Assert.Equal(0, play.M(B(1)).BloodMarkers);
        Assert.Equal(A(1), play.State.ActiveModel); // a Minor Hit: the activation goes on
        Assert.Null(play.State.InProgress);
        Assert.DoesNotContain(result.Events, e => e is DecisionRequested { Kind: DecisionKind.SpendMarkersOnInjuryRoll });
    }

    [Fact]
    [Trait("Rule", "FUMBLE, rules 1.1: an attacker its own fumble takes Down ends its activation")]
    public void AFumbleThatTakesTheAttackerDownEndsItsActivation()
    {
        var play = Play(Thrower);
        var result = play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1, 4, 4);
        Assert.Equal(ModelStatus.Down, play.M(A(1)).Status);
        Assert.Contains(result.Events, e => e is ActivationEnded { Reason: ActivationEndReason.TakenDown });
    }

    [Fact]
    [Trait("Rule", "FUMBLE, rules 1.1: any other failed roll just misses; a weapon without FUMBLE misses on a 2")]
    public void OnlyARollOfTwoWithTheKeywordFumbles()
    {
        var three = Play(Thrower);
        var missed = three.Do(new Shoot(Seat.One, A(1), B(1)), 1, 2).Events;
        Assert.False(missed.OfType<RangedSuccessRolled>().Single().Fumbled);
        Assert.Empty(missed.OfType<InjuryRolled>());

        var plain = Play(new ModelProfile(L("6"), L("0.5"), L("18")));
        var two = plain.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1).Events;
        Assert.False(two.OfType<RangedSuccessRolled>().Single().Fumbled);
        Assert.Empty(two.OfType<InjuryRolled>());
    }

    [Fact]
    [Trait("Rule", "FUMBLE, rules 1.1, with BLAST: the blast is centred on the attacker and catches its friends")]
    public void AFumbledBlastIsCentredOnTheAttacker()
    {
        var play = Play(Thrower with { RangedWeaponBlast = 2 }, perSide: 2);
        var result = play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1, 1, 2, 1, 2);
        var blast = result.Events.OfType<BlastHit>().Single();
        Assert.Equal((A(1), A(1)), (blast.Attacker, blast.Target));
        Assert.Equal([A(1), A(2)], blast.Hit.ToArray());
        Assert.Equal([A(1), A(2)], result.Events.OfType<InjuryRolled>().Select(i => i.Target).ToArray());
        Assert.Equal(0, play.M(B(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U132: a roll event that hides or invents a fumble is refused")]
    public void AForgedFumbleIsRefused()
    {
        var play = Play(Thrower);
        var declared = TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(1)), new FixedDice(1, 1, 1, 2)).Events;
        var state = Reducer.Apply(play.State, declared[0]);
        var rolled = (RangedSuccessRolled)declared[1];
        Assert.Throws<InvalidEventException>(() => Reducer.Apply(state, new RangedSuccessRolled(rolled.Attacker, rolled.Target, rolled.Check)));
        var three = TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(1)), new FixedDice(1, 2)).Events;
        var missed = (RangedSuccessRolled)three[1];
        Assert.Throws<InvalidEventException>(() => Reducer.Apply(state, missed with { Fumbled = true }));
    }

    [Fact]
    [Trait("Rule", "Grenades, rules 1.1: a grenade with BLAST cannot be aimed at a point")]
    public void AGrenadeCannotBeAimedAtAPoint()
    {
        var play = Play(new ModelProfile(L("6"), L("0.5"), L("18")) { Grenade = new Weapon(L("6")) { Blast = 3 } });
        play.Refused(new ShootPoint(Seat.One, A(1), P("8", "6")) { Weapon = ModelProfile.GrenadeWeapon }, ReasonCode.NotACandidate);
    }
}
