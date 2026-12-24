using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U220): Uncaring Gluttony.
public class GluttonyTests
{
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), L("0"), hasMeleeWeapon: true);
    private static readonly ModelProfile Glutton = Blade with { Traits = ModelTraits.Demonic, Perks = Perks.Gluttonous };
    private static readonly ModelProfile Medic = Blade with { Treats = true, Kit = new("medi-kit", "Medi-kit", Blade) };

    [Fact]
    [Trait("Rule", "U220: Uncaring Gluttony (2 SIN MARKERS): one piece of Equipment of an enemy that has not activated is no more use")]
    public void APieceOfEquipmentIsRuined()
    {
        var play = new BoardPlay(3, id => id == A(1) ? Glutton : id == B(1) || id == B(2) ? Medic : Blade).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "12", "2").Sin(A(1), 3);
        play.Do(new ActivateModel(Seat.One, A(1)));
        var ruin = new CastHex(Seat.One, A(1), SpellKind.UncaringGluttony, B(1), 2) { Piece = "medi-kit" };
        Assert.Contains(ruin, TurnSequence.LegalCommands(play.State));
        play.Refused(ruin with { Piece = "binoculars" }, ReasonCode.NotACandidate);
        play.Refused(ruin with { Piece = null }, ReasonCode.NotACandidate);
        play.Refused(ruin with { Target = A(2) }, ReasonCode.NotACandidate);
        var before = StateHash.Compute(play.State);
        play.Do(ruin);
        Assert.False(play.State.Setup!.ProfileOf(B(1))!.Treats);
        Assert.True(play.State.Setup.ProfileOf(B(2))!.Treats);
        Assert.Equal(1, play.M(A(1)).SinMarkers);
        Assert.NotEqual(before, StateHash.Compute(play.State));
        play.Refused(ruin, ReasonCode.SpellNotReady);
        Assert.Equal(A(1), play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U220: not at an enemy that has activated this Turn; Equipment is only listed against a side with the spell")]
    public void OnlyAnEnemyThatHasNotActivated()
    {
        var play = new BoardPlay(3, id => id == A(1) ? Glutton : id == B(1) ? Medic : Blade).ToActivation(Seat.Two);
        play.Put(A(1), "4", "2").Put(B(1), "12", "2").Sin(A(1), 3);
        play.Do(new ActivateModel(Seat.Two, B(1)));
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new CastHex(Seat.One, A(1), SpellKind.UncaringGluttony, B(1), 2) { Piece = "medi-kit" }, ReasonCode.NotACandidate);

        Assert.All(new BoardPlay(2, _ => Medic).Setup.Models, m => Assert.Null(m.Profile!.Kit));
    }
}
