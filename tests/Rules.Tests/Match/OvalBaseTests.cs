using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// U235: a model on a 30 x 60 mm oval base in play. Everything is measured to its edge, it points the way it last moved and
// toward the enemy's zone when it is set up, and it turns only as part of being moved.
public class OvalBaseTests
{
    private static readonly ModelProfile Hound = Ovals.Of(MeleePlay.Brawler);
    private static readonly ModelProfile Shooter = Ovals.Of(Rifleman);

    private static Scenario Plain(params TerrainBlock[] terrain) => new(
        Field("36", terrain, [new DeploymentZone("west", F("0", "0", "6", "36")), new DeploymentZone("east", F("30", "0", "36", "36"))]),
        [.. terrain.Where(t => t.Id.StartsWith("objective", StringComparison.Ordinal)).Select(t => t.Id)]);

    // A1 is on an oval base (B1 too when `both`), the rest on round ones; nothing on the table but what the test adds.
    private static BoardPlay Play(ModelProfile a, ModelProfile b, params TerrainBlock[] terrain) =>
        new BoardPlay(2, id => id == A(1) ? a : id == B(1) ? b : MeleePlay.Brawler, scenario: Plain(terrain)).ToActivation();

    private static void Lay(BoardPlay play, ModelId id, string x, string y, bool along)
    {
        play.Put(id, x, y);
        play.State = TurnRules.WithModel(play.State, play.M(id) with { Facing = along ? new Point2(Half, Length.Zero) : new Point2(Length.Zero, Half) });
    }

    private static Length Half => Hound.HalfSpine;

    private static ModelBody Body(BoardPlay play, ModelId id) => ModelBody.Of(play.State, play.M(id));

    [Fact]
    [Trait("Rule", "U235: at deployment it points toward the enemy's zone, turned to keep it wholly in its own")]
    public void ItIsSetUpPointingAtTheEnemy()
    {
        var play = Play(Hound, Hound);
        Assert.Equal(new Point2(Half, Length.Zero), play.M(A(1)).Facing);
        Assert.Equal(new Point2(Length.Zero - Half, Length.Zero), play.M(B(1)).Facing);

        var near = new BoardPlay(1, _ => Hound, scenario: Plain());
        near.Do(new StartMatch(), 6, 1);
        near.Do(new ChooseDeploymentZone(Seat.One, "west"), 5, 2);
        // 0.7" from its zone's edge only the narrow side fits, so it lies along the edge.
        near.Do(new PlaceModel(Seat.One, A(1), P("5.3", "9")));
        var facing = near.M(A(1)).Facing!.Value;
        Assert.True(facing.X < L("0.12") && facing.X > Length.Zero - L("0.12"));
        Assert.True(Body(near, A(1)).Box.MaxX <= L("6"));
    }

    [Fact]
    [Trait("Rule", "U235: range is measured to the base's edge")]
    public void RangeRunsToTheNearestEdge()
    {
        // 18" from the round base's edge at 4.5: to 22.5, and the nose is 1.181" from the centre, the side 0.590".
        var play = new BoardPlay(2, id => id == B(1) ? Hound : Rifleman, scenario: Plain()).ToActivation();
        play.Put(A(1), "4", "20");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Lay(play, B(1), "23.3", "20", along: false);
        play.Refused(new Shoot(Seat.One, A(1), B(1)), ReasonCode.TargetOutOfRange);
        Lay(play, B(1), "23.3", "20", along: true);
        Assert.True(TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(1)), new FixedDice([1, 1, 1, 1, 1, 1])).IsAccepted);
    }

    [Fact]
    [Trait("Rule", "U235: 1\" of an enemy is measured from the base's edge")]
    public void ItIsInMeleeByItsNose()
    {
        var play = Play(Shooter, Hound);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Put(A(2), "20", "30");
        Lay(play, A(1), "10", "20", along: true);
        Lay(play, B(1), "12.7", "20", along: false); // nose to side: 0.93"
        play.Refused(new Shoot(Seat.One, A(1), B(1)), ReasonCode.AttackerEngaged);
        Assert.Contains(Engagement.Pairs(play.State), p => p.One == A(1) && p.Two == B(1));
        Lay(play, A(1), "10", "20", along: false);   // side to side: 1.52"
        Assert.DoesNotContain(Engagement.Pairs(play.State), p => p.One == A(1) && p.Two == B(1));
        Assert.True(TurnSequence.Decide(play.State, new Shoot(Seat.One, A(1), B(1)), new FixedDice([1, 1, 1, 1, 1, 1])).IsAccepted);
    }

    [Fact]
    [Trait("Rule", "U235: a charge ends with the nose in contact")]
    public void AChargeEndsNoseFirst()
    {
        var play = Play(Hound, MeleePlay.Brawler);
        play.Do(new ActivateModel(Seat.One, A(1)));
        Lay(play, A(1), "6", "20", along: false);
        play.Put(B(1), "15", "20");
        var moved = play.Do(new ChargeModel(Seat.One, A(1), B(1)), 6).Events.OfType<ChargeMoved>().Single();
        Assert.True(moved.Reached);
        Assert.InRange(Measure.Gap(Body(play, A(1)), Body(play, B(1))).Thousandths, 0, 3);
        Assert.Equal(new Point2(Half, Length.Zero), play.M(A(1)).Facing);
        Assert.InRange(play.M(A(1)).Position!.Value.X.Thousandths, 13315, 13322);
    }

    [Fact]
    [Trait("Rule", "U235: a charge against an oval base goes to its nearest side")]
    public void AChargeReachesTheSideOfAnOvalBase()
    {
        var play = Play(MeleePlay.Brawler, Hound);
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Put(A(1), "6", "20");
        Lay(play, B(1), "15", "20", along: false);
        Assert.True(play.Do(new ChargeModel(Seat.One, A(1), B(1)), 6).Events.OfType<ChargeMoved>().Single().Reached);
        Assert.InRange(play.M(A(1)).Position!.Value.X.Thousandths, 13905, 13913);
        Assert.InRange(Measure.Gap(Body(play, A(1)), Body(play, B(1))).Thousandths, 0, 3);
    }

    [Fact]
    [Trait("Rule", "U235: turning is free and happens with movement only; it is one more thing the state holds")]
    public void ItTurnsWithItsMoveAndNothingElse()
    {
        var play = Play(Hound, MeleePlay.Brawler);
        play.Do(new ActivateModel(Seat.One, A(1)));
        Lay(play, A(1), "6", "20", along: true);
        var before = StateHash.Compute(play.State);
        play.Do(new MoveModel(Seat.One, A(1), [P("8", "20"), P("8", "23")]));
        Assert.Equal(new Point2(Length.Zero, Half), play.M(A(1)).Facing);
        play.Do(new EndActivation(Seat.One));
        Assert.Equal(new Point2(Length.Zero, Half), play.M(A(1)).Facing);
        Assert.NotEqual(before, StateHash.Compute(play.State));
        var turned = TurnRules.WithModel(play.State, play.M(A(1)) with { Facing = new Point2(Half, Length.Zero) });
        Assert.NotEqual(StateHash.Compute(turned), StateHash.Compute(play.State));
    }

    [Fact]
    [Trait("Rule", "U235: a retreat ends clear by the edge of the base as it then lies")]
    public void ARetreatEndsMoreThanAnInchFromTheEdge()
    {
        var play = Play(Hound, MeleePlay.Brawler with { MeleeDice = 0 });
        play.Do(new ActivateModel(Seat.One, A(1)));
        Lay(play, A(1), "10", "20", along: true);
        play.Put(B(1), "11.9", "20");
        // Backing straight off it still points at the enemy: 11.9 - 0.5 - 1 - 1.181 = 9.219 is as near as it may end.
        play.Refused(new RetreatModel(Seat.One, A(1), [P("9.3", "20")]), ReasonCode.RetreatEndsEngaged);
        Assert.True(TurnSequence.Decide(play.State, new RetreatModel(Seat.One, A(1), [P("9.1", "20")]), new FixedDice([1, 1, 1, 1, 1, 1])).IsAccepted);
    }

    [Fact]
    [Trait("Rule", "p. 26, U235: more than half the oval base inside holds an objective")]
    public void AnObjectiveIsHeldByMoreThanHalfTheBase()
    {
        var play = Play(Hound, MeleePlay.Brawler, new TerrainBlock("objective-1", F("16", "16", "20", "20"), TerrainProfile.Low));
        Lay(play, A(1), "16.1", "18", along: true);
        Assert.Equal(Seat.One, Board.Controller(play.State, "objective-1"));
        Lay(play, A(1), "15.9", "18", along: true);
        Assert.Null(Board.Controller(play.State, "objective-1"));
    }

    [Fact]
    [Trait("Rule", "U200, U235: an aura reaches to the edge of the base")]
    public void AnAuraReachesTheNose()
    {
        var play = Play(Hound, MeleePlay.Brawler with { Perks = Perks.Buzzing });
        Lay(play, A(1), "10", "20", along: true);
        play.Put(B(1), "19.5", "20"); // 8" from the nose is 9.681" from the centre, from the side 9.090"
        Assert.True(PerkRules.Buzzed(play.State, A(1)));
        Lay(play, A(1), "10", "20", along: false);
        Assert.False(PerkRules.Buzzed(play.State, A(1)));
    }

    [Fact]
    [Trait("Rule", "U235: a Flame Cannon's line catches any part of the base")]
    public void AFlameLineCatchesTheEndOfABaseAcrossIt()
    {
        var play = Play(Rifleman with { FlameWeapon = 1 }, Hound);
        play.Put(A(1), "6", "20").Put(A(2), "2", "34");
        Lay(play, B(1), "14", "21.1", along: false);
        Assert.Contains(B(1), Board.FlameHits(play.State, play.M(A(1)), P("14", "20"), 0));
        Lay(play, B(1), "14", "21.1", along: true);
        Assert.DoesNotContain(B(1), Board.FlameHits(play.State, play.M(A(1)), P("14", "20"), 0));
    }

    [Fact]
    [Trait("Rule", "U176, U235: a reinforcement comes in at the table's edge, pointing in, or along it")]
    public void AReinforcementPointsInFromTheEdge()
    {
        var field = Plain().Battlefield;
        ModelBody At(Point2 p) => ModelBody.Standing(field, "a", Hound, p);
        Assert.Equal(new Point2(Half, Length.Zero), Reinforcements.InwardFrom(field, At(new Point2(Hound.FarRadius, L("9")))));
        Assert.Equal(new Point2(Length.Zero, Half), Reinforcements.InwardFrom(field, At(new Point2(Hound.SideRadius, L("9")))));
        Assert.Null(Reinforcements.InwardFrom(field, At(P("3", "9"))));
    }

    // U218, U230: battlekit measures to the edge of the base too.
    [Fact]
    public void ChargesAndFlankingGoByTheEdgeOfTheBase()
    {
        var play = Play(Hound, MeleePlay.Brawler, Wall("ruin", "16", "16", "18", "20"));
        Lay(play, A(1), "14.8", "18", along: true);
        Assert.Contains(A(1), GearRules.BlownUp(play.State, "ruin", A(2)));
        Lay(play, A(1), "14.8", "18", along: false);
        Assert.DoesNotContain(A(1), GearRules.BlownUp(play.State, "ruin", A(2)));

        var flanking = new BoardPlay(1, _ => Hound with { Gear = Gear.Flanks }, scenario: Plain());
        flanking.Do(new StartMatch(), 6, 1);
        flanking.Do(new ChooseDeploymentZone(Seat.One, "west"), 5, 2);
        flanking.Refused(new PlaceModel(Seat.One, A(1), P("18", "2")), ReasonCode.PlacementIllegal);
        flanking.Do(new PlaceModel(Seat.One, A(1), new Point2(L("18"), Hound.FarRadius)));
        Assert.Equal(new Point2(Length.Zero, Half), flanking.M(A(1)).Facing);
    }

    // Set down by another rule, not walked: it keeps the way it pointed, or the nearest way that fits.
    [Fact]
    public void SetDownItKeepsTheWayItPointedUnlessSomethingIsInTheWay()
    {
        var play = Play(Hound, MeleePlay.Brawler);
        Lay(play, A(1), "10", "20", along: true);
        play.Put(A(2), "20", "10");
        MatchState SetAt(Point2 at) => Board.Turned(play.State, TurnRules.WithModel(play.State, play.M(A(1)) with { Position = at }));
        Assert.Equal(new Point2(Half, Length.Zero), SetAt(P("15", "10")).FindModel(A(1))!.Facing);
        var beside = SetAt(P("18.5", "10"));
        Assert.NotEqual(new Point2(Half, Length.Zero), beside.FindModel(A(1))!.Facing);
        Assert.False(Measure.Overlap(ModelBody.Of(beside, beside.FindModel(A(1))!), ModelBody.Of(beside, beside.FindModel(A(2))!)));
    }

    // U197: what stands on a bridge does not turn a base that has walked in under it.
    [Fact]
    public void UnderABridgeItPointsAsItWalked()
    {
        var field = Plain(Wall("wagon", "14.9", "16", "16", "20")).Battlefield with
        {
            Raised = [new("bank-1", F("12", "0", "24", "14"), L("5")), new("bank-2", F("12", "22", "24", "36"), L("5")), new("bridge", F("12", "14", "24", "22"), L("5"), bridge: true)],
        };
        var play = new BoardPlay(2, id => id == A(1) ? Hound : MeleePlay.Brawler, scenario: new Scenario(field, [])).ToActivation();
        play.Do(new ActivateModel(Seat.One, A(1)));
        Lay(play, A(1), "10", "18", along: false);
        play.Do(new MoveModel(Seat.One, A(1), [P("14.2", "18")]));
        Assert.True(play.M(A(1)).Under);
        Assert.Equal(new Point2(Half, Length.Zero), play.M(A(1)).Facing);
    }

    // A round base has no way it points, on the table or in the hash.
    [Fact]
    public void ARoundBaseIsAsItWas()
    {
        var play = Play(MeleePlay.Brawler, MeleePlay.Brawler);
        Assert.All(play.State.Models, m => Assert.Null(m.Facing));
        // Rules before U235 knew an oval base only by its short side: such a profile still plays as a round one.
        var old = MeleePlay.Brawler with { NarrowRadius = L("0.4") };
        play = Play(old, old);
        Assert.All(play.State.Models, m => Assert.Null(m.Facing));
        Assert.False(Body(play, A(1)).IsOval);
    }
}
