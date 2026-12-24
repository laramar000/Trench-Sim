using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Rules 1.1 (U216-U219): battlekit that changes the table.
public class GearPieceTests
{
    private static readonly ModelProfile Rifle = new(L("6"), L("0.5"), L("24"));
    private static readonly ModelProfile Blade = new(L("6"), L("0.5"), Length.Zero, hasMeleeWeapon: true);
    private static readonly ModelProfile Builder = Rifle with { Gear = Gear.Barricade, Rites = Rites.SetBarricade };
    private static readonly ModelProfile Bearer = Blade with { Gear = Gear.Altar, Perks = Perks.AltarBearer, Rites = Rites.PlaceAltar };
    private static readonly ModelProfile Sapper = Blade with { Gear = Gear.Charges, Rites = Rites.Detonate };
    private static readonly ModelProfile Shield = Blade with { Gear = Gear.Kalkan, Rites = Rites.Shove };

    private static Scenario Table(params TerrainBlock[] terrain) =>
        new(Field("36", terrain, [new DeploymentZone("west", F("0", "0", "6", "36")), new DeploymentZone("east", F("30", "0", "36", "36"))]), []);

    private static BoardPlay Play(ModelProfile one, Func<GearChoice, UseGear?> answer, params TerrainBlock[] terrain) =>
        new BoardPlay(2, id => id == A(1) ? one : Blade, scenario: Table(terrain)).ToActivationAsking(answer);

    [Fact]
    [Trait("Rule", "U216: Winged Barricade: set up in its zone after its bearer deploys: 1/2\" Impassable cover on a 40 mm base")]
    public void ABarricadeIsSetUpWithItsBearer()
    {
        var play = Play(Builder, c =>
        {
            Assert.Equal((A(1), Gear.Barricade), (c.Model, c.What));
            return new UseGear(Seat.One, true) { At = P("4", "3") };
        });
        Assert.Equal("barricade-A1", play.State.SetPieces.Single().Id);
        var block = TurnSequence.TableNow(play.State)!.Terrain.Single();
        Assert.Equal((TerrainProfile.Cover, TerrainKind.Impassable), (block.Profile, block.Kind));
        play.Put(A(1), "2", "3");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.NotNull(TurnSequence.Check(play.State, new MoveModel(Seat.One, A(1), Path(("6", "3")))));
        Assert.NotNull(TurnSequence.Check(play.State, new TakeSelfAction(Seat.One, A(1), SelfActionKind.SetBarricade)));
    }

    [Fact]
    [Trait("Rule", "U216: Combat Deployment: a Risky roll at +2 DICE sets it up within 1\"")]
    public void ABarricadeIsSetUpInTheMatch()
    {
        var play = Play(Builder, _ => null).Put(A(1), "15", "15");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var rolled = play.Do(new TakeSelfAction(Seat.One, A(1), SelfActionKind.SetBarricade), 1, 1, 5, 5);
        Assert.Equal((2, true), (rolled.Events.OfType<SelfActionRolled>().Single().Check.NetDice, rolled.Events.OfType<SelfActionRolled>().Single().Check.Risky));
        Assert.Equal(DecisionKind.Gear, play.State.Pending!.Kind);
        Assert.NotNull(TurnSequence.Check(play.State, new UseGear(Seat.One, true) { At = P("18", "15") }));
        play.Do(new UseGear(Seat.One, true) { At = P("16.5", "15") });
        Assert.Single(play.State.SetPieces);
        Assert.Equal(A(1), play.State.ActiveModel);

        // Failed: Risky, so its activation is over and it still carries it.
        play = Play(Builder, _ => null).Put(A(1), "15", "15");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new TakeSelfAction(Seat.One, A(1), SelfActionKind.SetBarricade), 1, 1, 1, 2);
        Assert.Empty(play.State.SetPieces);
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U217: Golden Calf Altar: set down, it and not its bearer makes the ground within 3\" Difficult for enemies")]
    public void TheAltarStandsOnItsOwn()
    {
        var play = Play(Bearer, _ => null).Put(A(1), "15", "15").Put(B(1), "15", "20");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new UseRite(Seat.One, A(1), Rites.PlaceAltar));
        play.Do(new UseGear(Seat.One, true) { At = P("16.3", "15") });
        Assert.Equal("altar-A1", play.State.SetPieces.Single().Id);
        Assert.NotNull(TurnSequence.Check(play.State, new UseRite(Seat.One, A(1), Rites.PlaceAltar)));
        // The bearer goes far away: the ground by the altar is still slow for B1, and no longer by the bearer.
        play.Put(A(1), "2", "30").Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, B(1)));
        Assert.True(play.State.ActiveModel == B(1));
        var slowed = TurnSequence.MoveTable(play.State, B(1))!.SlowGround;
        Assert.Contains(slowed, f => f.CircleOverlaps(P("16.3", "17"), L("0.1")));
        Assert.DoesNotContain(slowed, f => f.CircleOverlaps(P("3", "30"), L("0.1")));
        Assert.Empty(TurnSequence.MoveTable(play.State, A(2))!.SlowGround);
    }

    [Fact]
    [Trait("Rule", "U218: Explosive Charges: planted after deployment, set off in the bearer's activation: SHRAPNEL on every model on or touching the piece, which is removed")]
    public void ChargesBringAPieceDown()
    {
        var play = Play(Sapper, _ => new UseGear(Seat.One, true) { Terrain = "ruin" }, Barricade("ruin", "10", "10", "12", "12"), Wall("wide", "14", "20", "23", "22"));
        var planted = play.Log.OfType<GearUsed>().Single();
        Assert.Equal((Seat.One, "ruin"), (planted.Only!.Value, planted.Terrain));
        play.Put(A(1), "4", "2").Put(B(1), "11", "11").Put(B(2), "12.5", "11").Put(A(2), "20", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Contains(new UseRite(Seat.One, A(1), Rites.Detonate), RiteRules.Open(play.State, Seat.One, A(1)));
        var blown = play.Do(new UseRite(Seat.One, A(1), Rites.Detonate), 1, 1, 1, 1);
        Assert.Equal([B(1), B(2)], blown.Events.OfType<InjuryRolled>().Select(i => i.Target));
        Assert.All(blown.Events.OfType<InjuryRolled>(), i => Assert.Equal(1, i.ExtraMarkers));
        Assert.Empty(TurnSequence.TableNow(play.State)!.Terrain.Where(t => t.Id == "ruin"));
        Assert.Equal(A(1), play.State.ActiveModel);
        Assert.NotNull(TurnSequence.Check(play.State, new UseRite(Seat.One, A(1), Rites.Detonate)));
    }

    [Fact]
    [Trait("Rule", "U218: Explosive Charges: the other player sees that they are planted, not where, and can follow the match")]
    public void WhereTheChargesAreIsSecret()
    {
        var play = Play(Sapper, _ => new UseGear(Seat.One, true) { Terrain = "ruin" }, Barricade("ruin", "10", "10", "12", "12"));
        play.Put(B(1), "11", "11");
        var seen = MatchState.None;
        foreach (var e in play.Log)
        {
            seen = Reducer.Apply(seen, e is GearUsed { Terrain: not null } secret ? secret with { Terrain = null } : e);
        }
        Assert.Null(seen.Planted.Single().Terrain);
        seen = seen with { Models = play.State.Models };
        Assert.Equal(StateHash.Compute(play.State), StateHash.Compute(seen));
        var from = play.Log.Count;
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new UseRite(Seat.One, A(1), Rites.Detonate), 1, 1);
        foreach (var e in play.Log.Skip(from))
        {
            seen = Reducer.Apply(seen, e);
        }
        Assert.Equal(StateHash.Compute(play.State), StateHash.Compute(seen));
    }

    [Fact]
    [Trait("Rule", "U218: Explosive Charges: its bearer beside the piece is hit like any model, last")]
    public void ChargesHitTheirBearerToo()
    {
        var play = Play(Sapper, _ => new UseGear(Seat.One, true) { Terrain = "ruin" }, Barricade("ruin", "10", "10", "12", "12"));
        play.Put(A(1), "9.5", "11").Put(B(1), "11", "11");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var blown = play.Do(new UseRite(Seat.One, A(1), Rites.Detonate), 1, 1, 4, 4);
        Assert.Equal([B(1), A(1)], blown.Events.OfType<InjuryRolled>().Select(i => i.Target));
        Assert.Equal(2, blown.Events.OfType<InjuryRolled>().Last().Injury.Dice.Kept.Count);
        Assert.Equal(ModelStatus.Down, play.M(A(1)).Status);
        Assert.Null(play.State.ActiveModel);
    }

    [Fact]
    [Trait("Rule", "U219: Wall-Shard Kalkan: its bearer Moves into an enemy and drives it straight on for the rest of its Movement")]
    public void TheKalkanPushes()
    {
        var play = Play(Shield, _ => null).Put(A(1), "4", "20").Put(B(1), "7", "20").Put(B(2), "30", "30").Put(A(2), "2", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new UseRite(Seat.One, A(1), Rites.Shove) { Target = B(1) });
        // 2" to contact, then 4" on.
        Assert.InRange(play.M(B(1)).Position!.Value.X.Thousandths, 10_940, 11_000);
        Assert.InRange(play.M(A(1)).Position!.Value.X.Thousandths, 9_900, 10_000);
        Assert.False(Measure.Overlap(BodyOf(play, A(1)), BodyOf(play, B(1))));
        Assert.Equal(ModelStatus.Standing, play.M(B(1)).Status);
        Assert.NotNull(TurnSequence.Check(play.State, new MoveModel(Seat.One, A(1), Path(("9", "20")))));
        Assert.Null(TurnSequence.Check(play.State, new FightModel(Seat.One, A(1), B(1))));
    }

    private static ModelBody BodyOf(BoardPlay play, ModelId id) => new(id.Value, play.M(id).Position!.Value, L("0.5"));

    [Fact]
    [Trait("Rule", "U219: Wall-Shard Kalkan: an enemy pushed into terrain over 1/2\" takes an Injury Roll; low cover only stops it")]
    public void TheKalkanSlamsItsTarget()
    {
        var play = Play(Shield, _ => null, Wall("wall", "9", "18", "10", "22")).Put(A(1), "4", "20").Put(B(1), "7", "20").Put(B(2), "30", "30").Put(A(2), "2", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var slam = play.Do(new UseRite(Seat.One, A(1), Rites.Shove) { Target = B(1) }, 1, 1);
        Assert.True(slam.Events.OfType<RiteUsed>().Single().Slammed);
        Assert.Equal((B(1), 0), (slam.Events.OfType<InjuryRolled>().Single().Target, slam.Events.OfType<InjuryRolled>().Single().ExtraMarkers));
        Assert.InRange(play.M(B(1)).Position!.Value.X.Thousandths, 8_400, 8_500);
        Assert.Equal(A(1), play.State.ActiveModel);

        play = Play(Shield, _ => null, new TerrainBlock("low", F("9", "18", "10", "22"), TerrainProfile.Cover, TerrainKind.Impassable)).Put(A(1), "4", "20").Put(B(1), "7", "20").Put(B(2), "30", "30").Put(A(2), "2", "2");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Empty(play.Do(new UseRite(Seat.One, A(1), Rites.Shove) { Target = B(1) }).Events.OfType<InjuryRolled>());
    }
}
