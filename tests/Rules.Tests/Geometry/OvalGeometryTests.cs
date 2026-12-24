using Rules.Core;
using Rules.Core.Geometry;
using static Rules.Tests.Geometry.Geo;

namespace Rules.Tests.Geometry;

// U220: an oval base is a capsule, everything within half its short side of a straight spine. The exact answers are held
// against plain floating-point ones over many random scenes (scenes within a thousandth or two of the line are skipped).
[Trait("Rule", "U220: every distance to and from an oval base is to its edge")]
public class OvalGeometryTests
{
    internal static readonly Length Cap = L("0.59"), Half = L("0.591"), Even = L("0.827");

    internal static ModelBody Oval(string id, Point2 at, double degrees) => new(id, at, Even)
    {
        Narrow = Cap, HalfSpine = Half,
        Spine = new Point2(T(Half.Thousandths * Math.Cos(degrees * Math.PI / 180)), T(Half.Thousandths * Math.Sin(degrees * Math.PI / 180))),
    };

    private static Length T(double thousandths) => Length.FromThousandths((long)Math.Round(thousandths));

    private static ModelBody Any(Random random, string id, Point2 near, int spread)
    {
        var at = new Point2(near.X + T(random.Next(-spread, spread)), near.Y + T(random.Next(-spread, spread)));
        return random.Next(3) == 0 ? new ModelBody(id, at, L("0.5")) : Oval(id, at, random.Next(360));
    }

    private static double ToSegment(double px, double py, Point2 a, Point2 b)
    {
        double ax = a.X.Thousandths, ay = a.Y.Thousandths, dx = b.X.Thousandths - ax, dy = b.Y.Thousandths - ay;
        var t = dx == 0 && dy == 0 ? 0 : Math.Clamp(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy), 0, 1);
        return Math.Sqrt((px - ax - t * dx) * (px - ax - t * dx) + (py - ay - t * dy) * (py - ay - t * dy));
    }

    // The distance between two spines, walked in small steps along one of them.
    private static double Apart(ModelBody a, ModelBody b)
    {
        var best = double.MaxValue;
        for (var i = 0; i <= 2000; i++)
        {
            var t = i / 2000d;
            best = Math.Min(best, ToSegment(a.Back.X.Thousandths + t * (a.Front.X - a.Back.X).Thousandths, a.Back.Y.Thousandths + t * (a.Front.Y - a.Back.Y).Thousandths, b.Back, b.Front));
        }
        return best;
    }

    [Fact]
    public void DistancesBetweenBasesAreBetweenTheirNearestEdges()
    {
        var random = new Random(1);
        var near = 0;
        for (var i = 0; i < 3000; i++)
        {
            var a = Any(random, "a", P("12", "12"), 1);
            var b = Any(random, "b", P("12", "12"), 4000);
            var gap = Apart(a, b) - a.Cap.Thousandths - b.Cap.Thousandths;
            if (Math.Abs(gap) > 2)
            {
                Assert.Equal(gap < 0, Measure.Overlap(a, b));
                Assert.InRange(Measure.Gap(a, b).Thousandths, Math.Max(0, gap) - 2, Math.Max(0, gap) + 2);
            }
            if (Math.Abs(gap - 1000) > 2)
            {
                Assert.Equal(gap < 1000, Measure.IsWithin(a, b, Length.Inch));
                Assert.Equal(gap < 1000, Measure.IsWithin(b, a, Length.Inch));
                near += gap < 1000 ? 1 : 0;
            }
        }
        Assert.InRange(near, 500, 2500);
    }

    [Fact]
    public void ABaseMeetsTerrainWithItsWholeOutline()
    {
        var random = new Random(2);
        var piece = F("11", "11.5", "13", "12.5");
        int over = 0, inside = 0;
        for (var i = 0; i < 3000; i++)
        {
            var body = Oval("a", new Point2(L("12") + T(random.Next(-3000, 3000)), L("12") + T(random.Next(-3000, 3000))), random.Next(360));
            var gap = double.MaxValue;
            for (var k = 0; k <= 1000; k++)
            {
                double x = body.Back.X.Thousandths + k / 1000d * (body.Front.X - body.Back.X).Thousandths, y = body.Back.Y.Thousandths + k / 1000d * (body.Front.Y - body.Back.Y).Thousandths;
                double dx = Math.Max(Math.Max(11000 - x, x - 13000), 0), dy = Math.Max(Math.Max(11500 - y, y - 12500), 0);
                gap = Math.Min(gap, Math.Sqrt(dx * dx + dy * dy));
            }
            if (Math.Abs(gap - Cap.Thousandths) > 2)
            {
                Assert.Equal(gap < Cap.Thousandths, piece.Overlaps(body));
                over += gap < Cap.Thousandths ? 1 : 0;
            }
            var (minX, minY, maxX, maxY) = body.Box;
            var within = minX >= L("10") && maxX <= L("14") && minY >= L("10") && maxY <= L("14");
            Assert.Equal(within, F("10", "10", "14", "14").Inside(body));
            inside += within ? 1 : 0;
        }
        Assert.InRange(over, 300, 2700);
        Assert.InRange(inside, 300, 2700);
    }

    // "More than half" at a corner: against a count of small squares.
    [Fact]
    public void MoreThanHalfOfABaseIsMoreThanHalfOfItsArea()
    {
        var random = new Random(3);
        var corner = F("10", "10", "20", "20");
        int yes = 0, no = 0;
        for (var i = 0; i < 400; i++)
        {
            var body = Oval("a", new Point2(L("10") + T(random.Next(-900, 1300)), L("10") + T(random.Next(-900, 1300))), random.Next(360));
            var (minX, minY, maxX, maxY) = body.Box;
            int all = 0, over = 0;
            for (double x = minX.Thousandths + 7; x < maxX.Thousandths; x += 14)
            {
                for (double y = minY.Thousandths + 7; y < maxY.Thousandths; y += 14)
                {
                    if (ToSegment(x, y, body.Back, body.Front) <= Cap.Thousandths)
                    {
                        all++;
                        over += x >= 10000 && y >= 10000 ? 1 : 0;
                    }
                }
            }
            var share = over / (double)all;
            if (Math.Abs(share - 0.5) < 0.004)
            {
                continue;
            }
            Assert.Equal(share > 0.5, corner.MoreThanHalfInside(body) == AreaDecision.MoreThanHalf);
            _ = share > 0.5 ? yes++ : no++;
        }
        Assert.True(yes > 50 && no > 50, $"{yes} {no}");
    }

    // The same question asked of a base turned end for end, and mirrored, has the same answer.
    [Fact]
    public void BothEndsAreTheSame()
    {
        var random = new Random(4);
        for (var i = 0; i < 500; i++)
        {
            var degrees = random.Next(360);
            var a = Oval("a", P("12", "12"), degrees);
            var turned = a with { Spine = new Point2(Length.Zero - a.Spine!.Value.X, Length.Zero - a.Spine.Value.Y) };
            var b = Any(random, "b", P("12", "12"), 4000);
            Assert.Equal(Measure.Gap(a, b), Measure.Gap(turned, b));
            Assert.Equal(Measure.IsWithin(a, b, Length.Inch), Measure.IsWithin(turned, b, Length.Inch));
            var corner = F("11.7", "11.8", "20", "20");
            Assert.Equal(corner.MoreThanHalfInside(a), corner.MoreThanHalfInside(turned));
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(90, false)]
    [Trait("Rule", "p. 63: BLAST reaches a base any part of which is within it")]
    public void ABlastReachesTheNearestPartOfTheBase(double degrees, bool caught) =>
        Assert.Equal(caught, Blast.Reaches(P("8", "12"), Length.Zero, Oval("a", P("12", "12"), degrees), Length.Zero, L("3")));

    // A wall hides all of a base that points at the firer; the ends of one that lies across show on both sides.
    [Theory]
    [InlineData(0, false)]
    [InlineData(90, true)]
    public void ABaseAcrossTheLineShowsRoundAWallThatHidesOneAlongIt(double degrees, bool seen)
    {
        var field = Field("24", Wall("w", "14", "9.4", "14.5", "10.6"));
        var firer = Body("b", "4", "10", "0.2");
        var target = Oval("a", P("16.2", "10"), degrees);
        Assert.Equal(seen, HeightSight.Between(field, firer, target).Visibility != Visibility.None);
    }

    // Openings: the short side counts, so an oval base goes where the round base of the same area cannot.
    [Fact]
    [Trait("Rule", "U136, U220: an opening is measured against the shorter side; the whole base is clear at the end")]
    public void AnOvalBaseGoesThroughANarrowOpening()
    {
        var field = Field("24", Wall("n", "10", "12.35", "10.5", "16"), Wall("s", "10", "8", "10.5", "11.65"));
        var oval = Oval("a", P("7", "12"), 0);
        Assert.True(Movement.CheckPath(field, oval, [P("13", "12")], L("6"), []).IsLegal);
        Assert.False(Movement.CheckPath(field, new ModelBody("a", P("7", "12"), Even), [P("13", "12")], L("6"), []).IsLegal);
        // Stopping in the opening, the base would lie on the walls whichever way it points.
        Assert.False(Movement.CheckPath(field, oval, [P("10.2", "12")], L("6"), []).IsLegal);
    }

    [Fact]
    public void ABasePointsAlongTheLastLegOfItsMove()
    {
        var oval = Oval("a", P("7", "12"), 0);
        var result = Movement.CheckPath(Field(), oval, [P("9", "12"), P("9", "15")], L("6"), []);
        Assert.Equal(new Point2(Length.Zero, Half), result.Facing);
        var slant = Movement.CheckPath(Field(), oval, [P("9", "14")], L("6"), []).Facing!.Value;
        Assert.Equal(slant.X, slant.Y);
        Assert.InRange(slant.X.Thousandths, 417, 419);
    }

    // It never turns onto another base: it keeps the way it pointed, or takes the nearest way that fits.
    [Fact]
    public void ABaseNeverTurnsOntoAnother()
    {
        var friend = Friend(Body("f", "10.3", "12"));
        var across = Movement.CheckPath(Field(), Oval("a", P("7", "12"), 90), [P("9", "12")], L("6"), [friend]);
        Assert.True(across.IsLegal);
        Assert.Equal(new Point2(Length.Zero, Half), across.Facing);
        var along = Movement.CheckPath(Field(), Oval("a", P("7", "12"), 0), [P("9", "12")], L("6"), [friend]);
        Assert.True(along.IsLegal);
        Assert.False(Measure.Overlap(Oval("a", P("9", "12"), 0) with { Spine = along.Facing }, friend.Body));
        // Too near for even the short side.
        Assert.False(Movement.CheckPath(Field(), Oval("a", P("7", "12"), 0), [P("9.3", "12")], L("6"), [friend]).IsLegal);
    }

    // It passes an enemy on its narrow side, more than 1" off, where the round base of the same area would come within 1".
    [Fact]
    public void ItPassesAnEnemyByItsNarrowSide()
    {
        var enemy = Enemy(Body("e", "10", "14.12"));
        Assert.True(Movement.CheckPath(Field(), Oval("a", P("7", "12"), 0), [P("13", "12")], L("6"), [enemy]).IsLegal);
        Assert.False(Movement.CheckPath(Field(), new ModelBody("a", P("7", "12"), Even), [P("13", "12")], L("6"), [enemy]).IsLegal);
        // And stopping beside it with its nose toward it is stopping within 1".
        Assert.False(Movement.CheckPath(Field(), Oval("a", P("10", "9"), 0), [P("10", "12")], L("6"), [enemy]).IsLegal);
    }

    // Mines: 3" from the marker's edge to the base's edge.
    [Fact]
    [Trait("Rule", "U220: a mine is set off by the base's nearest edge")]
    public void ANoseSetsOffAMineBeforeASideDoes()
    {
        // The marker ahead: the nose is within 3" of it once the centre is 3 + 0.5 + 1.181" away.
        Assert.Single(Mines.Stops(Field(), Oval("a", P("4", "12"), 0), [P("7.4", "12")], [new MineMarker("mine-1", P("12", "12"))], []));
        Assert.Empty(Mines.Stops(Field(), Oval("a", P("4", "12"), 0), [P("7.3", "12")], [new MineMarker("mine-1", P("12", "12"))], []));
        // The marker beside the path: the narrow side passes it 3.01" away.
        Assert.Empty(Mines.Stops(Field(), Oval("a", P("4", "12"), 0), [P("20", "12")], [new MineMarker("mine-1", P("12", "16.1"))], []));
        Assert.Single(Mines.Stops(Field(), Oval("a", P("4", "12"), 0), [P("20", "12")], [new MineMarker("mine-1", P("12", "16.08"))], []));
    }
}
