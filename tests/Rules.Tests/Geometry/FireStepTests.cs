using Rules.Core.Geometry;
using static Rules.Tests.Geometry.Geo;

namespace Rules.Tests.Geometry;

// Trench networks (U237 to U240): fire steps, low parapets, corners, collapsed passages and big bases in the 1 1/4" deep
// trenches of the version 3 random battlefields, through the rules' own sight, cover and movement.
public class FireStepTests
{
    private static TerrainBlock Trench(string id, string depth, params Rect[] parts) =>
        new(id, parts.Length == 1 ? Footprint.Of(parts[0]) : Footprint.Join(parts), TerrainProfile.Low) { Depth = L(depth) };

    private static TerrainBlock Parapet(string id, string x1, string y1, string x2, string y2) => new(id, F(x1, y1, x2, y2), TerrainProfile.Low);

    // A trench 3" wide along x = 10 .. 13, y = 4 .. 20, 1 1/4" deep. On its east side a fire step 2" deep, y = 10 .. 14, with
    // a parapet in front, and a parapet along the trench itself south of the step.
    private static Battlefield Line(params TerrainBlock[] more) =>
        Field("48", [Trench("trench-1", "1.25", R("10", "4", "13", "20")), Trench("step-1", "0.5", R("13", "10", "15", "14")),
            Parapet("parapet-1", "15", "9.5", "16", "14.5"), Parapet("parapet-2", "13", "4", "14", "10"), .. more]);

    private static readonly ModelBody OnStep = Body("s", "14", "12");
    private static readonly ModelBody OnFloor = Body("f", "11.5", "7");

    private static Length Height(Battlefield field, ModelBody body) => SightHeights.StandingHeight(field, body, Elevation.Of(field, body));

    [Fact]
    public void AStepStandsHigherThanTheFloorAndBelongsToItsSection()
    {
        var field = Line();
        Assert.Equal(L("1.25"), field.TrenchDepth);
        Assert.Equal(["step-1"], field.Terrain.Where(field.IsFireStep).Select(t => t.Id));
        Assert.Equal(L("-0.5"), Height(field, OnStep));
        Assert.Equal(L("-1.25"), Height(field, OnFloor));
        Assert.Equal("step-1", Trenches.Of(field, OnStep)!.Id);
        Assert.Equal("trench-1", Trenches.SectionOf(field, OnStep)!.Id);
        Assert.Equal("trench-1", Trenches.SectionOf(field, OnFloor)!.Id);
        Assert.Null(Trenches.SectionOf(field, Body("g", "30", "12")));
        // Half over the step's edge toward the floor: the piece under the centre decides.
        Assert.Equal(L("-1.25"), Height(field, Body("a", "12.9", "12")));
        Assert.Equal(L("-0.5"), Height(field, Body("a", "13.1", "12")));
    }

    [Fact]
    public void AStepOpensOffADeeperTrenchOnly()
    {
        // On its own, or touching only at a corner.
        Assert.Throws<ArgumentException>(() => Field("24", [Trench("a", "1", R("0", "0", "4", "3")), Trench("b", "0.5", R("10", "0", "14", "3"))]));
        Assert.Throws<ArgumentException>(() => Field("24", [Trench("a", "1", R("0", "0", "4", "3")), Trench("b", "0.5", R("4", "3", "8", "6"))]));
        // No third floor, and a map whose trenches are all 1/2" deep has no steps.
        Assert.Throws<ArgumentException>(() => Field("24", [Trench("a", "1", R("0", "0", "4", "3")), Trench("b", "0.75", R("4", "0", "8", "3"))]));
        var shallow = Field("24", [Trench("a", "0.5", R("0", "0", "4", "3"))]);
        Assert.DoesNotContain(shallow.Terrain, shallow.IsFireStep);
    }

    [Fact]
    public void FromTheFloorNothingFarIsSeenAndNothingFarSeesIt()
    {
        var field = Line();
        var far = Body("e", "35", "7");
        Assert.Equal(Visibility.None, HeightSight.Between(field, OnFloor, far).Visibility);
        Assert.Equal(Visibility.None, HeightSight.Between(field, far, OnFloor).Visibility);
        Assert.False(Cover.Of(field, far, OnFloor).InCover);
    }

    [Fact]
    public void AModelOnTheStepShootsOutAndIsExposedInCover()
    {
        var field = Line();
        var far = Body("e", "35", "12");
        Assert.NotEqual(Visibility.None, HeightSight.Between(field, OnStep, far).Visibility);
        var back = Cover.Of(field, far, OnStep);
        Assert.Equal(Visibility.Partial, back.Sight.Visibility);
        Assert.True(back.InCover);
        Assert.Equal("step-1", back.TerrainId);
        // From the trench behind it there is nothing between: the whole model shows.
        Assert.False(Cover.Of(field, Body("b", "11.5", "12"), OnStep).InCover);
        Assert.Equal(Visibility.Full, HeightSight.Between(field, Body("b", "11.5", "12"), OnStep).Visibility);
    }

    [Fact]
    public void AParapetHidesTheTrenchFromItsOwnSideOnly()
    {
        // 6" out from the parapet the model against the front wall is out of sight; from the same distance at the back,
        // where there is no parapet, its head shows over the open edge.
        var field = Line();
        var inside = Body("t", "11.5", "7");
        var bare = Field("48", [.. field.Terrain.Where(t => t.Id != "parapet-2")]);
        var front = Body("e", "17", "7");
        Assert.Equal(Visibility.Partial, HeightSight.Between(bare, front, inside).Visibility);
        Assert.Equal(Visibility.None, HeightSight.Between(field, front, inside).Visibility);
        Assert.Equal(Visibility.Partial, HeightSight.Between(field, Body("e", "6", "7"), inside).Visibility);
    }

    [Fact]
    public void ACornerBlocksSightAndAlongAStraightRunThereIsNone()
    {
        var bend = Field("48", [Trench("trench-1", "1.25", R("4", "4", "6.5", "16")), Trench("comm-1", "1.25", R("6.5", "4", "18", "6.5"))]);
        var up = Body("a", "5.25", "15");
        var along = Body("b", "17", "5.25");
        Assert.Equal(Visibility.None, HeightSight.Between(bend, up, along).Visibility);
        Assert.Equal(Visibility.None, HeightSight.Between(bend, along, up).Visibility);
        // From the corner itself both arms are open.
        var corner = Body("c", "5.25", "5.25");
        Assert.Equal(Visibility.Full, HeightSight.Between(bend, corner, up).Visibility);
        Assert.Equal(Visibility.Full, HeightSight.Between(bend, corner, along).Visibility);
    }

    [Fact]
    public void FromATowerTheFloorIsSeenAndIsThreeInchesBelowTheStepIsNot()
    {
        var tower = new TerrainBlock("tower", F("4", "10", "7", "13"), TerrainProfile.Wall, surface: SurfaceLevel.High, walkable: true)
        {
            Climb = new Climb(L("2"), [new Ladder("tower-w", P("4", "11.5"))]),
        };
        var field = Line(tower);
        var high = new ModelBody("a", P("6.4", "11.5"), L("0.5"), L("2"));
        var low = Body("t", "11.5", "11.5");
        Assert.NotEqual(Visibility.None, HeightSight.Between(field, high, low).Visibility);
        Assert.True(SightHeights.IsElevated(field, high, low));
        Assert.False(SightHeights.IsElevated(field, high, Body("u", "14", "11.5")));
    }

    // Radii of 32, 50 and 60 mm bases.
    [Theory]
    [InlineData("0.629")]
    [InlineData("0.984")]
    [InlineData("1.181")]
    public void EveryBaseWalksTheTrenchClimbsOutAndStepsRoundWhoeverBlocksIt(string radius)
    {
        var field = Field("48", [Trench("trench-1", "1.25", R("4", "4", "6.5", "16")), Trench("comm-1", "1.25", R("6.5", "4", "18", "6.5")), Trench("step-1", "0.5", R("6.5", "9", "8.5", "13"))]);
        var mover = Body("m", "5.25", "14.5", radius);
        // Along both arms, onto the step and out over the edge: the distance, no more.
        Assert.Equal(L("20"), Movement.CheckPath(field, mover, [P("5.25", "5.25"), P("16", "5.25")], L("20"), []).Cost);
        Assert.Equal(L("14.5"), Movement.CheckPath(field, Body("m", "5.25", "11", radius), [P("19.75", "11")], L("14.5"), []).Cost);
        // An enemy fills the passage: no way through, but up and round it, out of its reach.
        var blocker = Enemy(Body("e", "5.25", "9", radius));
        Assert.False(Movement.CheckPath(field, mover, [P("5.25", "5.25")], L("30"), [blocker]).IsLegal);
        var round = Movement.CheckPath(field, mover, [P("10", "14.5"), P("10", "5.25"), P("5.25", "5.25")], L("30"), [blocker]);
        Assert.True(round.IsLegal, round.Text);
    }

    [Fact]
    public void ACollapsedPassageIsDifficultGround()
    {
        var field = Field("48", [Trench("comm-1", "1.25", R("4", "4", "10", "6.5")), Trench("comm-2", "1.25", R("12", "4", "18", "6.5")), Rough("collapse-1", "10", "4", "12", "6.5")]);
        var plain = Field("48", [Trench("comm-1", "1.25", R("4", "4", "18", "6.5"))]);
        var mover = Body("m", "8", "5.25");
        var over = Movement.CheckPath(field, mover, [P("14", "5.25")], L("20"), []);
        Assert.True(over.IsLegal, over.Text);
        Assert.Equal(L("6"), Movement.CheckPath(plain, mover, [P("14", "5.25")], L("20"), []).Cost);
        Assert.True(over.Cost > L("6"));
        // On the rubble a model stands at ground level, out of the trench.
        Assert.Null(Trenches.Of(field, Body("r", "11", "5.25")));
    }
}
