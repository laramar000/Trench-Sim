using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;

namespace Rules.Tests.Match;

// Fighting in, from and round a trench network (U237 to U240), played through the rules: shooting, melee, charges, blasts,
// deployment and trench scoring.
public class TrenchNetworkPlayTests
{
    private static readonly ModelProfile Both = new(L("6"), L("0.5"), L("24"), hasMeleeWeapon: true);

    private static TerrainBlock Trench(string id, string depth, string x1, string y1, string x2, string y2) =>
        new(id, F(x1, y1, x2, y2), TerrainProfile.Low) { Depth = L(depth) };

    // A front line x 10 to 13, y 4 to 20, with a fire step on its east side (y 10 to 14) and a parapet; a passage back west
    // from its south end; and a trench in the west zone where a model can deploy.
    private static Scenario Network() => new(new Battlefield(L("36"), L("36"),
        [Trench("trench-1", "1.25", "10", "4", "13", "20"), Trench("step-1", "0.5", "13", "10", "15", "14"), Trench("comm-1", "1.25", "4", "4", "10", "6.5"),
         Trench("trench-2", "1.25", "0.5", "1", "3.5", "6"), new TerrainBlock("parapet-1", F("15", "9.5", "16", "14.5"), TerrainProfile.Low)],
        [new DeploymentZone("west", F("0", "0", "6", "36")), new DeploymentZone("east", F("30", "0", "36", "36"))]), []);

    private static BoardPlay Play(int perSide = 1, ModelProfile? attacker = null) =>
        new BoardPlay(perSide, id => id.Value[0] == 'A' ? attacker ?? Both : Both, scenario: Network(), scenarioId: GreatWar.ScenarioId).ToActivation();

    [Fact]
    public void AModelDeploysInATrenchAndStandsOnItsFloor()
    {
        // ToActivation sets A1 up at (2, 3), inside trench-2.
        var play = Play();
        var body = new ModelBody("A1", play.M(A(1)).Position!.Value, L("0.5"));
        Assert.Equal("trench-2", Trenches.Of(Network().Battlefield, body)!.Id);
    }

    [Fact]
    public void ShootingFromTheStepAndBack()
    {
        var play = Play().Put(A(1), "14", "12").Put(B(1), "24", "12");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var shot = play.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1).Events.OfType<RangedAttackDeclared>().Single();
        Assert.False(shot.InCover);
        var reply = Play().Put(A(1), "24", "12").Put(B(1), "14", "12");
        reply.Do(new ActivateModel(Seat.One, A(1)));
        var back = reply.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1, 1).Events.OfType<RangedAttackDeclared>().Single();
        Assert.Equal((true, "step-1"), (back.InCover, back.CoverTerrainId));
    }

    [Fact]
    public void FromTheFloorItCannotShootOutNorBeShotAtFromAfar()
    {
        var play = Play().Put(A(1), "11.5", "17").Put(B(1), "28", "17");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new Shoot(Seat.One, A(1), B(1)), ReasonCode.NoLineOfSight);
        var other = Play().Put(A(1), "28", "17").Put(B(1), "11.5", "17");
        other.Do(new ActivateModel(Seat.One, A(1)));
        other.Refused(new Shoot(Seat.One, A(1), B(1)), ReasonCode.NoLineOfSight);
        // Along the trench the whole model shows, without cover.
        var along = Play().Put(A(1), "11.5", "17").Put(B(1), "11.5", "8");
        along.Do(new ActivateModel(Seat.One, A(1)));
        Assert.False(along.Do(new Shoot(Seat.One, A(1), B(1)), 1, 1).Events.OfType<RangedAttackDeclared>().Single().InCover);
    }

    // Inside the trench, at the mouth of the passage, from floor to step, and across the edge from the ground above.
    [Theory]
    [InlineData("11.5", "16", "11.5", "17.5")]
    [InlineData("9", "5.25", "10.6", "5.25")]
    [InlineData("12", "12", "13.6", "12")]
    [InlineData("9.4", "16", "11", "16")]
    [InlineData("11", "16", "9.4", "16")]
    public void ModelsFightInsideAtTheEntranceAndAcrossTheEdge(string ax, string ay, string bx, string by)
    {
        var play = Play().Put(A(1), ax, ay).Put(B(1), bx, by);
        play.Do(new ActivateModel(Seat.One, A(1)));
        var fight = play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1).Events.OfType<MeleeAttackDeclared>().Single();
        Assert.Null(fight.DefendedObstacleId);
    }

    [Fact]
    public void AModelChargesIntoATrenchAtNoExtraCost()
    {
        var play = Play().Put(A(1), "6", "16").Put(B(1), "11.5", "16");
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Null(TurnSequence.Check(play.State, new ChargeModel(Seat.One, A(1), B(1))));
    }

    [Fact]
    public void ABlastInATrenchReachesWhatSeesItAndACornerShelters()
    {
        // The target stands at the south end of the front line; one friend beside it, one up on the edge, one round the
        // corner in the passage and as near.
        var bomber = Both with { RangedWeaponBlast = 3 };
        var play = Play(4, bomber).Put(A(1), "11.5", "15").Put(A(2), "30", "30").Put(A(3), "30", "32").Put(A(4), "30", "34")
            .Put(B(1), "10.5", "8").Put(B(2), "11.5", "10").Put(B(3), "9.2", "8.5").Put(B(4), "8.9", "5.25");
        play.Do(new ActivateModel(Seat.One, A(1)));
        var hit = play.Do(new Shoot(Seat.One, A(1), B(1)), 4, 4, 1, 1, 1, 1, 1, 1).Events.OfType<BlastHit>().Single().Hit;
        Assert.Equal([B(1), B(2), B(3)], hit.ToArray());
        // B4 is within 3" on the table: only the corner keeps it safe.
        Assert.True(Blast.Reaches(P("10.5", "8"), L("-1.25"), Body("b", "8.9", "5.25"), L("-1.25"), L("3")));
    }

    [Fact]
    public void ABlastPointInATrenchMustBeSeen()
    {
        var play = Play(1, Both with { RangedWeaponBlast = 3 }).Put(A(1), "24", "17").Put(B(1), "30", "30");
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(new ShootPoint(Seat.One, A(1), P("11.5", "17")), ReasonCode.NoLineOfSight);
        Assert.True(HeightSight.SeesPoint(Network().Battlefield, Body("a", "11.5", "19"), P("11.5", "12")));
    }

    [Fact]
    public void AGrenadeGoesInOverTheEdgeFromCloseByOnly()
    {
        var thrower = Both with { Grenade = new Weapon(L("8")) };
        // 1" from the edge the target against the far wall is seen whole; 7" back it is hidden.
        var near = Play(1, thrower).Put(A(1), "8.4", "16").Put(B(1), "12.4", "16");
        near.Do(new ActivateModel(Seat.One, A(1)));
        Assert.False(near.Do(new Shoot(Seat.One, A(1), B(1)) { Weapon = ModelProfile.GrenadeWeapon }, 1, 1).Events.OfType<RangedAttackDeclared>().Single().InCover);
        var back = Play(1, thrower).Put(A(1), "2.6", "16").Put(B(1), "10.6", "16");
        back.Do(new ActivateModel(Seat.One, A(1)));
        back.Refused(new Shoot(Seat.One, A(1), B(1)) { Weapon = ModelProfile.GrenadeWeapon }, ReasonCode.NoLineOfSight);
    }

    // A power that needs Line of Sight follows the trench's sight; one with a range only reaches down into it (U82).
    [Theory]
    [InlineData("28", "17", "11.5", "17", false)]
    [InlineData("28", "12", "14", "12", true)]
    [InlineData("11.5", "18", "11.5", "8", true)]
    public void PowersFollowTheSameSight(string ax, string ay, string bx, string by, bool seen)
    {
        var play = Play().Put(A(1), ax, ay).Put(B(1), bx, by);
        Assert.Equal(seen, RiteRules.Refusal(play.State, play.M(A(1)), SelfActionKind.GoeticGaze, B(1)) is null);
        var beside = Play().Put(A(1), "20", "17").Put(B(1), "11.5", "17");
        Assert.Null(RiteRules.Refusal(beside.State, beside.M(A(1)), SelfActionKind.AwaySerpents, B(1)));
    }

    [Fact]
    public void AModelOnTheStepHoldsItsSectionInTrenchWarfare()
    {
        var play = BoardPlay.TrenchWarfare(1, null, new TerrainBlock("step-1", F("30", "16", "31.5", "20"), TerrainProfile.Low) { Depth = L("0.5") });
        play.State = play.State with { Attacker = Seat.One };
        play.Put(A(1), "2", "3").Put(B(1), "30.75", "18");
        var scored = Board.TrenchResults(play.State).Single(r => r.Defenders + r.Attackers > 0);
        Assert.Equal(("trench-m", 1, 0), (scored.TrenchId, scored.Defenders, scored.Attackers));
    }
}
