using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U189 Field Shrine (rules 1.1, core rules 1.0.2 p. 82).
public class FieldShrineTests
{
    private static readonly ModelProfile Bearer = Rifleman with { FieldShrine = true };

    [Fact]
    [Trait("Rule", "U189 Field Shrine: after its model deploys, its player sets it up wholly within the zone, or not")]
    public void ItIsSetUpAfterItsModelDeploys()
    {
        var play = new BoardPlay(1, id => id == A(1) ? Bearer : Rifleman);
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West), 5, 2);
        var asked = false;
        while (play.State.Phase == Phase.Deployment)
        {
            if (play.State.Pending is { Kind: DecisionKind.PlaceShrine } pending)
            {
                asked = true;
                Assert.Equal(Seat.One, pending.Seat);
                var offered = TurnSequence.LegalCommands(play.State).OfType<PlaceShrine>().ToList();
                Assert.Contains(offered, c => c.At is null);
                play.Refused(new PlaceShrine(Seat.One, P("30", "10")), ReasonCode.PlacementIllegal);
                var place = offered.First(c => c.At is not null);
                var last = play.State.Models.All(m => m.Deployed);
                var placed = play.Do(place, last ? [6, 1] : []).Events.OfType<ShrinePlaced>().Single();
                Assert.Equal(place.At, placed.At);
                continue;
            }
            var seat = TurnSequence.NextDeployer(play.State)!.Value;
            var next = play.State.Models.First(m => m.Seat == seat && !m.Deployed);
            var lastModel = play.State.Models.Count(m => !m.Deployed) == 1 && next.Id != A(1);
            play.Do(new PlaceModel(seat, next.Id, P(seat == Seat.One ? "2" : "34", "3")), lastModel ? [6, 1] : []);
        }
        Assert.True(asked);
        Assert.Single(play.State.Shrines);
        Assert.Contains(Board.ScenarioOf(play.State)!.Battlefield.Terrain, t => t.Id == Board.ShrineId(A(1)));
    }

    private static BoardPlay WithShrine(string x, string y, Seat first = Seat.One)
    {
        var play = new BoardPlay(2).ToActivation(first);
        play.Put(A(1), "2", "2").Put(A(2), "4", "20").Put(B(1), "10", "2").Put(B(2), "30", "30");
        play.State = play.State with { Shrines = [new FieldShrine(Board.ShrineId(A(1)), Seat.One, A(1), P(x, y))] };
        return play;
    }

    [Fact]
    [Trait("Rule", "U189 Field Shrine: Impassable terrain on a 40 mm base")]
    public void ItBlocksMovement()
    {
        var play = WithShrine("6", "20");
        play.Do(new ActivateModel(Seat.One, A(2)));
        play.Refused(new MoveModel(Seat.One, A(2), Path(("9", "20"))), ReasonCode.MoveIllegal);
        play.Do(new MoveModel(Seat.One, A(2), Path(("5", "22"), ("7", "22"))));
    }

    [Fact]
    [Trait("Rule", "U189 Field Shrine: each friendly shrine counts as 3 more standing models for Morale, at most 9")]
    public void ItCountsForMorale()
    {
        var play = WithShrine("4", "10");
        play.SetStatus(A(2), ModelStatus.Down);
        Assert.False(TurnRules.NeedsMoraleCheck(play.State, Seat.One));
        play.State = play.State with { Shrines = [] };
        Assert.True(TurnRules.NeedsMoraleCheck(play.State, Seat.One));
        Assert.Equal(9, TurnRules.ShrineBonus(play.State with { Shrines = [.. Enumerable.Range(0, 4).Select(i => new FieldShrine($"s{i}", Seat.One, A(1), P("4", "10")))] }, Seat.One));
    }

    [Fact]
    [Trait("Rule", "U189 Field Shrine: an enemy attacks it as a model; a success tears it down")]
    public void TearItDown()
    {
        var play = WithShrine("4", "10", Seat.Two);
        play.Put(B(1), "12", "10");
        play.Do(new ActivateModel(Seat.Two, B(1)));
        play.Refused(new AttackShrine(Seat.One, A(1), Board.ShrineId(A(1)), AttackKind.Ranged), ReasonCode.ActivationInProgress);
        var missed = play.Do(new AttackShrine(Seat.Two, B(1), Board.ShrineId(A(1)), AttackKind.Ranged), 1, 2).Events.OfType<ShrineAttacked>().Single();
        Assert.False(missed.Destroyed);
        Assert.Single(play.State.Shrines);
        play.Refused(new AttackShrine(Seat.Two, B(1), Board.ShrineId(A(1)), AttackKind.Ranged), ReasonCode.ActionAlreadyTaken);

        var again = WithShrine("4", "10", Seat.Two);
        again.Put(B(1), "12", "10");
        again.Do(new ActivateModel(Seat.Two, B(1)));
        Assert.True(again.Do(new AttackShrine(Seat.Two, B(1), Board.ShrineId(A(1)), AttackKind.Ranged), 4, 4).Events.OfType<ShrineAttacked>().Single().Destroyed);
        Assert.Empty(again.State.Shrines);
        Assert.DoesNotContain(Board.ScenarioOf(again.State)!.Battlefield.Terrain, t => t.Id == Board.ShrineId(A(1)));
    }

    [Fact]
    [Trait("Rule", "U189 Field Shrine: in the blast radius of a BLAST attack it is torn down once the attack is over")]
    public void ABlastTearsItDown()
    {
        var play = new BoardPlay(2, id => id == B(1) ? new ModelProfile(L("6"), L("0.5"), L("18")) { RangedWeaponBlast = 2 } : Rifleman).ToActivation(Seat.Two);
        play.Put(A(1), "2", "2").Put(A(2), "2", "30").Put(B(1), "14", "10").Put(B(2), "30", "30");
        play.State = play.State with { Shrines = [new FieldShrine(Board.ShrineId(A(1)), Seat.One, A(1), P("6", "10"))] };
        play.Do(new ActivateModel(Seat.Two, B(1)));
        var result = TurnSequence.Decide(play.State, new ShootPoint(Seat.Two, B(1), P("7", "10")), new FixedDice([4, 4, .. Enumerable.Repeat(4, 20)]));
        Assert.True(result.IsAccepted, result.Rejection?.Text);
        Assert.Equal(new ShrineToppled(Board.ShrineId(A(1))), result.Events.OfType<ShrineToppled>().Single());
        Assert.Empty(result.State!.Shrines);
    }
}
