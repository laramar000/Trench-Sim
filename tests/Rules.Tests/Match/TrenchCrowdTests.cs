using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using static Rules.Tests.Geometry.Geo;
using static Rules.Tests.Match.BoardPlay;
using static Rules.Tests.Match.MeleePlay;

namespace Rules.Tests.Match;

// Many models in one narrow trench (2 1/2" and 3" wide, U80), played with real commands: friends are passed (U10), enemies
// are not, and the way round is always up over the side.
public class TrenchCrowdTests
{
    // Radii of 25, 32, 40 and 60 mm bases, in both widths.
    public static TheoryData<string, string> Bases
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var width in new[] { "2.5", "3" })
            {
                foreach (var radius in new[] { "0.492", "0.629", "0.787", "1.181" })
                {
                    data.Add(width, radius);
                }
            }
            return data;
        }
    }

    // One trench from the north edge to the south, x 14 up; Mid is its middle line.
    private static Scenario Trench(string width) => new(new Battlefield(L("36"), L("36"),
        [new TerrainBlock("trench-1", Footprint.Of(new Rect(new Point2(L("14"), L("0")), new Point2(L("14") + L(width), L("36")))), TerrainProfile.Low) { Depth = L("1.25") }],
        [new DeploymentZone("west", F("0", "0", "6", "36")), new DeploymentZone("east", F("30", "0", "36", "36"))]), []);

    private static Length Mid(string width) => L("14") + Length.FromThousandths(L(width).Thousandths / 2);

    private static Point2 In(string width, long y) => new(Mid(width), Length.FromThousandths(y));

    private static ModelProfile Of(string radius, string movement = "6", int blast = 0) =>
        new(L(movement), L(radius), L("24"), hasMeleeWeapon: true) { RangedWeaponBlast = blast };

    // Everyone waits off to a side until a test puts them in the trench.
    private static BoardPlay Play(string width, string radius, int perSide = 2, string movement = "6", int blast = 0)
    {
        var play = new BoardPlay(perSide, _ => Of(radius, movement, blast), scenario: Trench(width), scenarioId: GreatWar.ScenarioId);
        Deploy(play);
        return play;
    }

    // Down the middle of each zone, 5 1/2" apart.
    private static void Deploy(BoardPlay play)
    {
        play.Do(new StartMatch(), 6, 1);
        play.Do(new ChooseDeploymentZone(Seat.One, ClaimNoMansLand.West), 5, 2);
        while (TurnRules.NextDeployer(play.State) is { } seat && play.State.Phase == Phase.Deployment)
        {
            var next = play.State.Models.First(m => m.Seat == seat && !m.Deployed);
            var y = Length.FromThousandths(3000 + 5500 * (int.Parse(next.Id.Value[1..]) - 1));
            play.Do(new PlaceModel(seat, next.Id, new Point2(L(seat == Seat.One ? "3" : "33"), y)), play.State.Models.Count(m => !m.Deployed) == 1 ? [6, 1] : []);
        }
        play.Do(new ChooseFirstActivation(play.State.Pending!.Seat, Seat.One));
    }

    private static void Set(BoardPlay play, ModelId id, Point2 at) =>
        play.State = play.State with { Models = [.. play.State.Models.Select(m => m.Id == id ? m with { Position = at } : m)] };

    private static MoveModel Go(int model, params Point2[] path) => new(Seat.One, A(model), [.. path]);

    private static Point2 East(Point2 p, long by) => new(p.X + Length.FromThousandths(by), p.Y);

    private static void Apart(BoardPlay play)
    {
        var on = play.State.Models.Where(m => m.Position is not null).ToList();
        Assert.All(on, a => Assert.All(on.Where(b => b.Id != a.Id), b => Assert.False(Measure.Overlap(BodyOf(play, a.Id), BodyOf(play, b.Id)))));
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void ASectionFillsBaseToBaseAndNoFurther(string width, string radius)
    {
        // Four models walk up the trench, one activation each, past those already there, and stop base to base.
        var (play, size) = (Play(width, radius, 5), 2 * L(radius).Thousandths);
        for (var i = 1; i <= 4; i++)
        {
            var slot = 20000 - (i - 1) * size;
            Set(play, A(i), In(width, slot - 5000));
            play.Do(new ActivateModel(Seat.One, A(i)));
            if (i > 1)
            {
                var full = play.Refused(Go(i, In(width, slot + 10)), ReasonCode.MoveIllegal);
                Assert.Contains("cannot finish its move overlapping", full.Text, StringComparison.Ordinal);
            }
            play.Do(Go(i, In(width, slot)));
            play.Do(new EndActivation(Seat.One));
            play.Do(new ActivateModel(Seat.Two, B(i)));
            play.Do(new EndActivation(Seat.Two));
        }
        Apart(play);
        Assert.All(Enumerable.Range(1, 4), i => Assert.NotNull(Trenches.Of(Trench(width).Battlefield, BodyOf(play, A(i)))));
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void AFriendIsPassedAtNoCostButNotStoodOn(string width, string radius)
    {
        var play = Play(width, radius);
        Set(play, A(2), In(width, 13000));
        Set(play, A(1), In(width, 10500));
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(Go(1, In(width, 13500)), ReasonCode.MoveIllegal);
        Assert.Equal(L("5"), play.Do(Go(1, In(width, 15500))).Events.OfType<ModelMoved>().Single().Cost);
        Apart(play);
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void AnEnemyStopsThePassageAndTheWayRoundIsOverTheSide(string width, string radius)
    {
        var play = Play(width, radius, movement: "18");
        var (from, to) = (In(width, 8000), In(width, 16000));
        Set(play, B(1), In(width, 12000));
        Set(play, A(1), from);
        play.Do(new ActivateModel(Seat.One, A(1)));
        // Straight through; pressed against one side; and up to its base.
        Assert.Contains("through an enemy model's base", play.Refused(Go(1, to), ReasonCode.MoveIllegal).Text, StringComparison.Ordinal);
        var edge = L(width).Thousandths / 2;
        Assert.Contains("enemy", play.Refused(Go(1, East(from, edge), East(to, edge), to), ReasonCode.MoveIllegal).Text, StringComparison.Ordinal);
        Assert.Contains("only move within 1\" of an enemy by charging", play.Refused(Go(1, In(width, 12000 - 2 * L(radius).Thousandths - 900)), ReasonCode.MoveIllegal).Text, StringComparison.Ordinal);
        // Up, round and down again: the distance walked and no more.
        var clear = 2 * L(radius).Thousandths + 1010;
        Assert.Equal(Length.FromThousandths(8000 + 2 * clear), play.Do(Go(1, East(from, clear), East(to, clear), to)).Events.OfType<ModelMoved>().Single().Cost);
        Assert.Equal(to, play.M(A(1)).Position);
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void AModelShutInByEnemiesAtBothEndsRetreatsOverTheSide(string width, string radius)
    {
        var play = Play(width, radius);
        var (at, size) = (In(width, 12000), 2 * L(radius).Thousandths);
        Set(play, A(1), at);
        Set(play, B(1), In(width, 12000 - size));
        Set(play, B(2), In(width, 12000 + size));
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.Contains("(or retreat)", play.Refused(Go(1, East(at, 4000)), ReasonCode.MoveIllegal).Text, StringComparison.Ordinal);
        play.Do(new RetreatModel(Seat.One, A(1), [East(at, 4000)]));
        play.Do(new DeclineFreeFights(Seat.Two));
        Assert.Equal(East(at, 4000), play.M(A(1)).Position);
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void AModelPackedInByFriendsBetweenEnemiesClimbsOut(string width, string radius)
    {
        var play = Play(width, radius, 3);
        var (at, size) = (In(width, 14000), 2 * L(radius).Thousandths);
        Set(play, A(1), at);
        Set(play, A(2), In(width, 14000 - size));
        Set(play, A(3), In(width, 14000 + size));
        // Just over 1" from the model in the middle, even on the smallest base.
        Set(play, B(1), In(width, 13900 - 2 * size));
        Set(play, B(2), In(width, 14100 + 2 * size));
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Refused(Go(1, In(width, 14000 + size)), ReasonCode.MoveIllegal);
        play.Do(Go(1, East(at, 4000)));
        Assert.Null(Trenches.Of(Trench(width).Battlefield, BodyOf(play, A(1))));
        Apart(play);
    }

    // Whoever stands where in a crowded trench, everyone in it has a legal Move, or a legal Retreat if it is engaged.
    [Theory]
    [InlineData("2.5")]
    [InlineData("3")]
    public void NobodyInACrowdedTrenchIsEverTrapped(string width)
    {
        string[] radii = ["0.492", "0.629", "0.787", "1.181"];
        var engaged = 0;
        for (var seed = 0; seed < 60; seed++)
        {
            var rng = new Random(seed);
            var play = new BoardPlay(5, id => Of(radii[(id.Value[1] + seed + (id.Value[0] == 'A' ? 0 : 1)) % 4]), scenario: Trench(width), scenarioId: GreatWar.ScenarioId);
        Deploy(play);
            var y = 5000L;
            foreach (var id in play.State.Models.Select(m => m.Id).OrderBy(_ => rng.Next()))
            {
                var r = play.Setup.ProfileOf(id)!.BaseRadius.Thousandths;
                y += r;
                Set(play, id, In(width, y));
                y += r + (rng.Next(3) == 0 ? rng.Next(1500) : 0);
            }
            Apart(play);
            foreach (var model in play.State.Models.Where(m => m.Seat == Seat.One))
            {
                var ready = TurnSequence.Decide(play.State, new ActivateModel(Seat.One, model.Id), new FixedDice());
                Assert.True(ready.IsAccepted, ready.Rejection?.Text);
                var close = play.State.Models.Any(m => m.Seat == Seat.Two && Within(play, model.Id, m.Id, "1"));
                engaged += close ? 1 : 0;
                Assert.Contains(new long[] { -5900, -4500, 4500, 5900 }, by =>
                {
                    var to = East(model.Position!.Value, by);
                    Command way = close ? new RetreatModel(Seat.One, model.Id, [to]) : new MoveModel(Seat.One, model.Id, [to]);
                    return TurnSequence.Check(ready.State!, way) is null;
                });
            }
        }
        Assert.InRange(engaged, 30, 299);
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void AChargeGoesPastAFriendToTheEnemyBehindIt(string width, string radius)
    {
        // The friend stands base to base with the enemy in the passage; the charger comes from behind it.
        var play = Play(width, radius);
        var size = 2 * L(radius).Thousandths;
        Set(play, B(1), In(width, 14000));
        Set(play, A(2), In(width, 14000 - size));
        Set(play, A(1), In(width, 14000 - 2 * size - 500));
        play.Do(new ActivateModel(Seat.One, A(1)));
        var moved = play.Do(new ChargeModel(Seat.One, A(1), B(1)), 6).Events.OfType<ChargeMoved>().Single();
        Assert.True(moved.Reached);
        Apart(play);
        Assert.True(Within(play, A(1), B(1), "1"));
        Assert.Null(play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1).Events.OfType<MeleeAttackDeclared>().Single().DefendedObstacleId);
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void AnEnemyInTheWayIsTheOneToCharge(string width, string radius)
    {
        var play = Play(width, radius);
        var size = 2 * L(radius).Thousandths;
        Set(play, B(1), In(width, 13000));
        Set(play, B(2), In(width, 13000 + size));
        Set(play, A(1), In(width, 13000 - size - 3000));
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.True(play.Do(new ChargeModel(Seat.One, A(1), B(1)), 1).Events.OfType<ChargeMoved>().Single().Reached);
        Apart(play);
        if (play.State.Pending is { Kind: DecisionKind.CarryOnCharge })
        {
            play.Do(new StopCharge(Seat.One)); // it could go on, over the side, to the second (p. 37)
        }
        // The second is behind the first, out of reach, but for the smallest base: 25 mm is less than 1".
        Assert.Equal(size >= 1000, TurnSequence.Check(play.State, new FightModel(Seat.One, A(1), B(2))) is { Code: ReasonCode.TargetNotInMelee });
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
    }

    // With a friend at each end of the enemy, the last one comes over the side.
    [Theory]
    [MemberData(nameof(Bases))]
    public void AChargeComesOverTheSideWhenBothEndsAreTaken(string width, string radius)
    {
        var play = Play(width, radius, 3);
        var size = 2 * L(radius).Thousandths;
        Set(play, B(1), In(width, 14000));
        Set(play, A(2), In(width, 14000 - size));
        Set(play, A(3), In(width, 14000 + size));
        Set(play, A(1), In(width, 14000 - 2 * size - 500));
        play.Do(new ActivateModel(Seat.One, A(1)));
        Assert.True(play.Do(new ChargeModel(Seat.One, A(1), B(1)), 6).Events.OfType<ChargeMoved>().Single().Reached);
        Apart(play);
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
    }

    // The last of a queue of enemies cannot be reached through the others: the charge is turned on the first (U129, U242),
    // whatever their ids, as it is on open ground.
    [Theory]
    [MemberData(nameof(Bases))]
    public void AChargeAtTheBackOfAQueueIsTurnedOnTheFront(string width, string radius)
    {
        var play = Play(width, radius, 3);
        var size = 2 * L(radius).Thousandths;
        Set(play, B(3), In(width, 13000));
        Set(play, B(2), In(width, 13000 + size));
        Set(play, B(1), In(width, 13000 + 2 * size));
        Set(play, A(1), In(width, 13000 - size - 1100));
        play.Do(new ActivateModel(Seat.One, A(1)));
        foreach (var behind in new[] { B(1), B(2) })
        {
            var result = TurnSequence.Decide(play.State, new ChargeModel(Seat.One, A(1), behind), new FixedDice(1));
            Assert.True(result.IsAccepted, result.Rejection?.Text);
            var declared = result.Events.OfType<ChargeDeclared>().Single();
            Assert.Equal((B(3), behind), (declared.Target, declared.RedirectedFrom!.Value));
            Assert.True(result.Events.OfType<ChargeMoved>().Single().Reached);
        }
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void TwoFightOneInThePassageFromBothEnds(string width, string radius)
    {
        var play = Play(width, radius);
        var size = 2 * L(radius).Thousandths;
        Set(play, B(1), In(width, 14000));
        Set(play, A(1), In(width, 14000 - size));
        Set(play, A(2), In(width, 14000 + size));
        play.Do(new ActivateModel(Seat.One, A(1)));
        play.Do(new FightModel(Seat.One, A(1), B(1)), 1, 1);
        play.Do(new EndActivation(Seat.One));
        play.Do(new ActivateModel(Seat.Two, B(1)));
        play.Do(new FightModel(Seat.Two, B(1), A(2)), 1, 1);
        play.Do(new EndActivation(Seat.Two));
        play.Do(new ActivateModel(Seat.One, A(2)));
        play.Do(new FightModel(Seat.One, A(2), B(1)), 1, 1);
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void ABlastOnAPackedSectionCatchesAllInReachAndNoOthers(string width, string radius)
    {
        var play = Play(width, radius, 6, blast: 3);
        var size = 2 * L(radius).Thousandths;
        for (var i = 1; i <= 6; i++)
        {
            Set(play, B(i), In(width, 14000 + (i - 1) * size));
        }
        Set(play, A(1), In(width, 9000));
        play.Do(new ActivateModel(Seat.One, A(1)));
        // From the target's base centre to the nearest edge of each base behind it, 3" at most.
        var caught = Enumerable.Range(1, 6).Where(i => (i - 1) * size - size / 2 <= 3000).Select(B).ToList();
        Assert.InRange(caught.Count, 2, 4);
        var dice = new[] { 4, 4 }.Concat(caught.SelectMany(_ => new[] { 1, 1 })).ToArray();
        var events = play.Do(new Shoot(Seat.One, A(1), B(1)), dice).Events;
        Assert.Equal(caught, events.OfType<BlastHit>().Single().Hit.ToArray());
        Assert.Equal(caught, events.OfType<InjuryRolled>().Select(e => e.Target).OrderBy(t => t.Value).ToArray());
    }
}
