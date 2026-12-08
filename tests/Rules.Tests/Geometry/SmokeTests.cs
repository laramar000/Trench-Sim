using Rules.Core.Geometry;
using static Rules.Tests.Geometry.Geo;

namespace Rules.Tests.Geometry;

// Rules 1.1 (U133): Smoke blocks line of sight at any height, does nothing to movement and gives no cover.
public class SmokeTests
{
    private static TerrainBlock Smoke(string id, string x1, string y1, string x2, string y2) =>
        new(id, F(x1, y1, x2, y2), TerrainProfile.Low) { Smoke = true };

    private static TerrainBlock Tower(string id, string x1, string y1, string x2, string y2) =>
        new(id, F(x1, y1, x2, y2), TerrainProfile.Wall, TerrainKind.Open, SurfaceLevel.High, walkable: true)
        {
            Climb = new Climb(L("2"), [new Ladder($"{id}-w", new Point2(L(x1), Length.FromThousandths((L(y1).Thousandths + L(y2).Thousandths) / 2)))]),
        };

    [Fact]
    [Trait("Rule", "Rules 1.1 Smoke: blocks Line of Sight regardless of height")]
    public void SmokeBetweenTheModelsBlocksSight()
    {
        var field = Field("24", Smoke("smoke", "6", "8", "8", "16"));
        var r = HeightSight.Between(field, Body("a", "3", "12"), Body("t", "11", "12"));
        Assert.Equal(Visibility.None, r.Visibility);
        Assert.All(r.Rays, ray => Assert.Equal("smoke", ray.BlockedBy));
        Assert.False(HeightSight.SeesPoint(field, Body("a", "3", "12"), P("11", "12")));
        // The same piece without the flag is Low ground, which blocks nothing.
        var plain = Field("24", new TerrainBlock("smoke", F("6", "8", "8", "16"), TerrainProfile.Low));
        Assert.Equal(Visibility.Full, HeightSight.Between(plain, Body("a", "3", "12"), Body("t", "11", "12")).Visibility);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Smoke: blocks Line of Sight regardless of height")]
    public void SmokeBlocksSightFromATowerToo()
    {
        var field = Field("24", Tower("tower", "2", "10", "5", "13"), Smoke("smoke", "8", "8", "8.5", "16"));
        var high = new ModelBody("a", P("3.5", "11.5"), L("0.5"), L("2"));
        Assert.Equal(Visibility.None, HeightSight.Between(field, high, Body("t", "12", "11.5")).Visibility);
        Assert.Equal(Visibility.None, HeightSight.Between(field, Body("t", "12", "11.5"), high).Visibility);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Smoke: blocks Line of Sight; it is not a piece that gives cover (p. 38 needs 1/2\")")]
    public void SmokeHidingPartOfATargetGivesNoCover()
    {
        // The smoke covers the target's south side only: partly seen, and not in cover.
        var field = Field("24", Smoke("smoke", "8", "0", "8.5", "11.9"));
        var cover = Cover.Of(field, Body("a", "3", "12"), Body("t", "11", "12"));
        Assert.Equal(Visibility.Partial, cover.Sight.Visibility);
        Assert.False(cover.InCover);
        // Off to the side, it does nothing.
        Assert.Equal(Visibility.Full, HeightSight.Between(Field("24", Smoke("smoke", "8", "0", "8.5", "6")), Body("a", "3", "12"), Body("t", "11", "12")).Visibility);
    }

    [Fact]
    [Trait("Rule", "Rules 1.1 Smoke: does not affect movement")]
    public void ModelsMoveThroughSmokeAsOpenGround()
    {
        var field = Field("24", Smoke("smoke", "6", "8", "8", "16"));
        var mover = Body("m", "3", "12");
        var result = Movement.CheckPath(field, mover, [P("11", "12")], L("8"), []);
        Assert.True(result.IsLegal);
        Assert.True(Movement.CheckPath(field, mover, [P("7", "12")], L("4"), []).IsLegal);
    }

    [Fact]
    public void OnlyALowOpenGroundPieceThatIsNoTrenchCanBeSmoke()
    {
        Assert.Throws<ArgumentException>(() => new TerrainBlock("s", F("1", "1", "2", "2"), TerrainProfile.Cover) { Smoke = true });
        Assert.Throws<ArgumentException>(() => new TerrainBlock("s", F("1", "1", "2", "2"), TerrainProfile.Low, TerrainKind.Difficult) { Smoke = true });
        Assert.Throws<ArgumentException>(() => new TerrainBlock("s", F("1", "1", "2", "2"), TerrainProfile.Low) { Smoke = true, Depth = L("1") });
        Assert.Throws<ArgumentException>(() => new TerrainBlock("s", F("1", "1", "2", "2"), TerrainProfile.Low) { Depth = L("1"), Smoke = true });
        Assert.True(Smoke("s", "1", "1", "2", "2").IsWalkable);
    }
}
