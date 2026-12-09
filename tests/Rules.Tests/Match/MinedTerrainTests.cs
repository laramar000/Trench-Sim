using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U146): Set Mine ACTION and Defuse Mine (the Combat Engineer and the Sultanate Sapper), MINED terrain.
// Set Mine: touching a terrain piece up to 8" by 8" without MINED, a Success Roll at +2 DICE (not Risky); on a Success the
// piece is MINED. A model without NEGATE MINED whose base comes to touch a MINED piece halts there and the piece goes off:
// an Injury Roll with SHRAPNEL, then MINED is gone; a model still standing carries on. Defuse Mine: once per activation,
// touching a MINED piece, a Risky roll; a Success removes MINED, a Failure leaves it (rules 1.1) and ends the activation.
public class MinedTerrainTests
{
    private static readonly ModelProfile Engineer = Rifleman with { SetsMines = true, Defuses = true, Traits = ModelTraits.NegateMined };

    private static TakeSelfAction SetMine => new(Seat.One, A(1), SelfActionKind.SetMine);

    private static TakeSelfAction Defuse => new(Seat.One, A(1), SelfActionKind.Defuse);

    // A1 (4, 2) touching a low crate just west of it (0.06" from its base); B1 at (3, 6), north of the crate.
    private static BoardPlay Ready(bool big = false, Func<ModelId, ModelProfile>? profiles = null)
    {
        var piece = new TerrainBlock("crate", big ? F("2.5", "0.5", "3.45", "9.6") : F("2.5", "0.5", "3.45", "3.5"), TerrainProfile.Low);
        var play = new BoardPlay(2, profiles ?? (id => id == A(1) ? Engineer : Rifleman), scenario: MeleePlay.WithTerrain(piece)).ToActivation();
        play.Put(A(1), "4", "2").Put(B(1), "3", "6").Put(A(2), "4", "30").Put(B(2), "30", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        return play;
    }

    // A1 mines the crate (6, 6, 1, 1: a Success at +2 DICE) and ends its activation; B1 activates.
    private static BoardPlay Mined(Func<ModelId, ModelProfile>? profiles = null)
    {
        var play = Ready(profiles: profiles);
        var rolled = play.Do(SetMine, 6, 6, 1, 1).Events.OfType<SelfActionRolled>().Single();
        Assert.Equal((true, false, 2), (rolled.Succeeded, rolled.Check.Risky, rolled.Check.NetDice));
        Assert.Equal("crate", Assert.Single(play.State.Mined));
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, B(1)));
        return play;
    }

    [Fact]
    [Trait("Rule", "1.1 Set Mine: only touching a terrain piece up to 8\" by 8\" that is not MINED yet")]
    public void SetMineNeedsASmallPieceInContact()
    {
        Ready(big: true).Refused(SetMine, ReasonCode.NotAgainstTerrain);
        Assert.Null(TurnSequence.Check(Ready().State, SetMine));
        Ready().Refused(Defuse, ReasonCode.NotAgainstTerrain);
    }

    [Fact]
    [Trait("Rule", "1.1 MINED: a model that comes to touch the piece halts, the piece goes off with SHRAPNEL and loses MINED")]
    public void AModelTouchingAMinedPieceSetsItOff()
    {
        var play = Mined();
        // B1 walks from (3, 6) to (3, 3.9): its base first touches the crate (y 3.5) when its centre reaches y 3.99.
        var events = play.Do(new MoveModel(Seat.Two, B(1), Path(("3", "3.9"))), 1, 1).Events;
        var exploded = events.OfType<MineExploded>().Single();
        Assert.Equal(("crate", true, InjuryOutcome.MinorHit), (exploded.Marker, exploded.Terrain, exploded.Result));
        Assert.Empty(play.State.Mined);
        Assert.Single(events.OfType<MoveResumed>());
        Assert.Equal(P("3", "3.9"), play.M(B(1)).Position);
        Assert.Equal(2, play.M(B(1)).BloodMarkers); // the Minor Hit's marker and SHRAPNEL's
        Assert.Null(play.State.MineStop);
    }

    [Fact]
    [Trait("Rule", "1.1 MINED: the halt is where the base first touches the piece; taken Down there, the move and activation end")]
    public void AModelTakenDownStopsAtThePiece()
    {
        var play = Mined();
        var events = play.Do(new MoveModel(Seat.Two, B(1), Path(("3", "3.9"))), 4, 4).Events;
        Assert.Equal(InjuryOutcome.Down, events.OfType<MineExploded>().Single().Result);
        var at = play.M(B(1)).Position!.Value;
        Assert.True(at.Y > Length.Parse("3.98") && at.Y < Length.Parse("4.1"), $"halted at {at}");
        Assert.Equal(ModelStatus.Down, play.M(B(1)).Status);
        Assert.Contains(events, e => e is ActivationEnded { Reason: ActivationEndReason.TakenDown });
    }

    [Fact]
    [Trait("Rule", "1.1 NEGATE MINED: the model never sets a MINED piece off")]
    public void NegateMinedWalksPast()
    {
        var play = Mined(id => id == A(1) ? Engineer : Rifleman with { Traits = ModelTraits.NegateMined });
        var events = play.Do(new MoveModel(Seat.Two, B(1), Path(("3", "3.9")))).Events;
        Assert.Empty(events.OfType<MineExploded>());
        Assert.Equal("crate", Assert.Single(play.State.Mined));
        Assert.Equal(P("3", "3.9"), play.M(B(1)).Position);
    }

    [Fact]
    [Trait("Rule", "1.1 Defuse Mine: a Risky roll; a Success removes MINED, a Failure leaves it and ends the activation")]
    public void DefuseRemovesMinedOrLeavesIt()
    {
        var failed = Ready();
        failed.Do(SetMine, 6, 6, 1, 1);
        var roll = failed.Do(Defuse, 1, 2).Events.OfType<SelfActionRolled>().Single();
        Assert.Equal((false, true), (roll.Succeeded, roll.Check.Risky));
        Assert.Equal("crate", Assert.Single(failed.State.Mined));
        Assert.True(failed.State.MustEndActivation || failed.State.ActiveModel is null);

        var done = Ready();
        done.Do(SetMine, 6, 6, 1, 1);
        Assert.True(done.Do(Defuse, 6, 5).Events.OfType<SelfActionRolled>().Single().Succeeded);
        Assert.Empty(done.State.Mined);
        Assert.Equal(ReasonCode.NotAgainstTerrain, TurnSequence.Check(done.State with { Actions = done.State.Actions & ~ActionsTaken.Defuse }, Defuse)!.Code);
    }

    [Fact]
    [Trait("Rule", "1.1 MINED: a model already touching the piece when it starts moving does not set it off by moving on")]
    public void AModelAlreadyTouchingDoesNotSetItOff()
    {
        var play = Mined();
        // B1 first walks into the crate and sets it off; then A1 re-mines it and B1, still touching, walks away.
        play.Do(new MoveModel(Seat.Two, B(1), Path(("3", "3.9"))), 1, 1);
        Assert.Empty(play.State.Mined);
        Assert.True(TurnSequence.MineStops(play.State with { Mined = ["crate"] }, B(1), Path(("3", "6"))).IsEmpty);
    }
}
