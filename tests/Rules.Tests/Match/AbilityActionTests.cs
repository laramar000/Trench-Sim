using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U221 on): the abilities that change how an activation goes.
public class AbilityActionTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("24"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Length.Zero, hasMeleeWeapon: true);

    // A1 active at (4,2), B1 where the test wants it, the others far apart.
    private static BoardPlay Table(ModelProfile one, ModelProfile two, string bx = "12", string by = "2", Action<BoardPlay>? before = null, ModelProfile? rest = null)
    {
        var play = new BoardPlay(3, id => id == A(1) ? one : id == B(1) ? two : rest ?? Blade).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), bx, by).Put(A(2), "4", "46").Put(A(3), "24", "46").Put(B(2), "40", "46").Put(B(3), "44", "46");
        before?.Invoke(play);
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U221: Levitate: no Injury Roll for a Fall")]
    public void ALevitatingModelIsNotHurtByAFall()
    {
        var play = MeleePlay.SkirmishWith(FallScenario.WithTower("6"), "18", "7.4", "30", "30", MeleePlay.Brawler with { Perks = Perks.Levitates });
        var events = play.Do(new MoveModel(Seat.One, A(1), Path(("17", "7.4"), ("16", "7.4"), ("15", "7.4")))).Events;
        Assert.Empty(events.OfType<ModelFell>());
        Assert.Equal(P("15", "7.4"), play.M(A(1)).Position);
        Assert.Equal(0, play.M(A(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U222: Annihilator: one Fight ACTION with each Melee Weapon in an activation")]
    public void AnAnnihilatorFightsOnceWithEachWeapon()
    {
        var two = Blade with { SecondMeleeWeapon = new Weapon(Length.Zero) };
        var play = Table(two with { Perks = Perks.Annihilates }, Blade, bx: "5.4");
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 2);
        play.Refused(new FightModel(Seat.One, A(1), B(1)), ReasonCode.ActionAlreadyTaken);
        Assert.False(play.Do(new FightModel(Seat.One, A(1), B(1)) { Weapon = 1 }, 1, 2).Events.OfType<MeleeAttackDeclared>().Single().OffHand);
        Assert.Null(play.State.AttacksLeft);
        play.Refused(new FightModel(Seat.One, A(1), B(1)) { Weapon = 1 }, ReasonCode.ActionAlreadyTaken);

        // Without it the second weapon's attack is the same Fight's.
        play = Table(two, Blade, bx: "5.4");
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 2);
        Assert.NotNull(play.State.AttacksLeft);
    }
}
