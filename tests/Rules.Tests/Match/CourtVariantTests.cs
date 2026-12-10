using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// Rules 1.1 Court variant powers (U165, U166): Proud Defiance, Morphean Mind, Belly of the Beast, Eater of the Flesh, and
// the spells What is Yours is Mine, Exquisite Pain and Coveted Position, paid with SIN MARKERS.
public class CourtVariantTests
{
    private static readonly ModelProfile Demon = Rifleman with { Traits = ModelTraits.Demonic };

    // A1 in contact with B1 (melee); B2 and A2 far off.
    private static BoardPlay Melee(ModelProfile a1, ModelProfile b1)
    {
        var play = new BoardPlay(2, id => id == A(1) ? a1 : id == B(1) ? b1 : Brawler).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "5", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        return play;
    }

    // A1 (the caster) 6" from B1, in the open; B2 and A2 far off.
    private static BoardPlay Casting(ModelProfile caster)
    {
        var play = new BoardPlay(2, id => id == A(1) ? caster : Rifleman).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "10", "2").Put(B(2), "30", "30").Put(A(2), "4", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "U165 Proud Defiance: no Morale Check while a model with it is on the battlefield")]
    public void ProudDefianceSkipsMorale()
    {
        var plain = Melee(Brawler, Brawler).SetStatus(A(2), ModelStatus.OutOfAction);
        Assert.True(TurnRules.NeedsMoraleCheck(plain.State, Seat.One));
        var proud = Melee(Brawler with { ProudDefiance = true }, Brawler).SetStatus(A(2), ModelStatus.OutOfAction);
        Assert.False(TurnRules.NeedsMoraleCheck(proud.State, Seat.One));
        var gone = Melee(Brawler, Brawler with { ProudDefiance = true }).SetStatus(A(2), ModelStatus.OutOfAction);
        Assert.True(TurnRules.NeedsMoraleCheck(gone.State, Seat.One));
        proud.SetStatus(A(1), ModelStatus.Down);
        Assert.False(TurnRules.NeedsMoraleCheck(proud.State, Seat.One));
    }

    [Fact]
    [Trait("Rule", "U165 Morphean Mind: the opponent spends at most 1 BLOOD MARKER against its Success Roll")]
    public void MorpheanMindCapsTheSpend()
    {
        var calm = Melee(Brawler with { MorpheanMind = true }, Brawler).Mark(A(1), 3);
        calm.Do(new ActivateModel(Seat.One, A(1)));
        calm.Do(new FightModel(Seat.One, A(1), B(1)));
        Assert.Equal(new PendingDecision(DecisionKind.SpendMarkersOnSuccessRoll, Seat.Two), calm.State.Pending);
        calm.Refused(new SpendMarkers(Seat.Two, 2), ReasonCode.InvalidMarkerCount);
        Assert.Null(TurnSequence.Check(calm.State, new SpendMarkers(Seat.Two, 1)));

        var plain = Melee(Brawler, Brawler).Mark(A(1), 3);
        plain.Do(new ActivateModel(Seat.One, A(1)));
        plain.Do(new FightModel(Seat.One, A(1), B(1)));
        Assert.Null(TurnSequence.Check(plain.State, new SpendMarkers(Seat.Two, 3)));
    }

    [Fact]
    [Trait("Rule", "U165 Belly of the Beast: a Melee Attack that puts a marker on it puts 1 BLOOD MARKER on the attacker")]
    public void TheBellyBurnsTheAttacker()
    {
        var play = Melee(Brawler, Brawler with { BellyOfTheBeast = true });
        play.Do(new ActivateModel(Seat.One, A(1)));
        // 4 + 4 hits; 2 + 2 is a Minor Hit: 1 BLOOD MARKER on B1.
        play.Do(new FightModel(Seat.One, A(1), B(1)), 4, 4, 2, 2);
        Assert.Equal((1, 1), (play.M(B(1)).BloodMarkers, play.M(A(1)).BloodMarkers));
    }

    [Fact]
    [Trait("Rule", "U165 Eater of the Flesh: its Melee Attack takes 1 BLOOD MARKER off it per marker it puts on a non-CULT, non-DEMONIC target")]
    public void TheEaterFeeds()
    {
        var play = Melee(Brawler with { EaterOfTheFlesh = true }, Brawler).Mark(A(1), 2);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new FightModel(Seat.One, A(1), B(1)));
        play.Do(new SpendMarkers(Seat.Two, 0), 4, 4, 2, 2);
        Assert.Equal((1, 1), (play.M(B(1)).BloodMarkers, play.M(A(1)).BloodMarkers));

        var demon = Melee(Brawler with { EaterOfTheFlesh = true }, Brawler with { Traits = ModelTraits.Demonic }).Mark(A(1), 2);
        demon.Do(new ActivateModel(Seat.One, A(1)));
        demon.Do(new FightModel(Seat.One, A(1), B(1)));
        demon.Do(new SpendMarkers(Seat.Two, 0), 4, 4, 2, 2);
        Assert.Equal(2, demon.M(A(1)).BloodMarkers);
    }

    [Fact]
    [Trait("Rule", "U166 What is Yours is Mine (1 Sin): a BLESSING or BLOOD MARKER moves from a model in sight to the caster")]
    public void WhatIsYoursTakesAMarker()
    {
        var play = Casting(Demon with { StealsMarkers = true }).Sin(A(1), 2).Bless(B(1), 2);
        play.Refused(new CastHex(Seat.One, A(1), SpellKind.WhatIsYours, B(1)), ReasonCode.NotACandidate);
        var events = play.Do(new CastHex(Seat.One, A(1), SpellKind.WhatIsYours, B(1), Blessing: true)).Events;
        Assert.Equal(SpellKind.WhatIsYours, events.OfType<SpellCast>().Single().Spell);
        Assert.Equal(new HexTaken(A(1), SpellKind.WhatIsYours, B(1), true), events.OfType<HexTaken>().Single());
        Assert.Equal((1, 1, 1), (play.M(B(1)).BlessingMarkers, play.M(A(1)).BlessingMarkers, play.M(A(1)).SinMarkers));
        play.Refused(new CastHex(Seat.One, A(1), SpellKind.WhatIsYours, B(1), Blessing: true), ReasonCode.SpellNotReady);
    }

    [Fact]
    [Trait("Rule", "U166 Exquisite Pain (1-2 Sin): as many BLOOD MARKERS as SIN MARKERS paid go on a model in sight")]
    public void ExquisitePainMarksTheTarget()
    {
        var play = Casting(Demon with { ExquisitePain = true }).Sin(A(1), 2);
        play.Refused(new CastHex(Seat.One, A(1), SpellKind.ExquisitePain, B(1), 3), ReasonCode.SpellNotReady);
        play.Do(new CastHex(Seat.One, A(1), SpellKind.ExquisitePain, B(1), 2));
        Assert.Equal((2, 0), (play.M(B(1)).BloodMarkers, play.M(A(1)).SinMarkers));
    }

    [Fact]
    [Trait("Rule", "U166 Coveted Position (2 Sin): the caster and a model within 12\", in sight and clear of others swap places")]
    public void CovetedPositionSwaps()
    {
        var play = Casting(Demon with { CovetedPosition = true }).Sin(A(1), 2);
        play.Refused(new CastHex(Seat.One, A(1), SpellKind.CovetedPosition, B(1), 1), ReasonCode.SpellNotReady);
        play.Do(new CastHex(Seat.One, A(1), SpellKind.CovetedPosition, B(1), 2));
        Assert.Equal((P("10", "2"), P("4", "2")), (play.M(A(1)).Position, play.M(B(1)).Position));

        var crowded = Casting(Demon with { CovetedPosition = true }).Sin(A(1), 2).Put(B(2), "11.5", "2");
        crowded.Refused(new CastHex(Seat.One, A(1), SpellKind.CovetedPosition, B(1), 2), ReasonCode.NotACandidate);
        var far = Casting(Demon with { CovetedPosition = true }).Sin(A(1), 2).Put(B(1), "20", "2");
        far.Refused(new CastHex(Seat.One, A(1), SpellKind.CovetedPosition, B(1), 2), ReasonCode.NotACandidate);
    }
}
