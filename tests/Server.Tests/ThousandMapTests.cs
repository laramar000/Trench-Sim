using Rules.Core.Geometry;
using Sim;

namespace Server.Tests;

// Thousands of generated maps: each deployment zone can hold a base and a model can leave it, pieces do not overlap
// (and two Cover or Wall pieces do not touch, U94), and both sides can reach every Objective, so they can reach each other.
public class ThousandMapTests
{
    private const int Seeds = 1000;

    public static TheoryData<string, int> KindsAndVersions
    {
        get
        {
            var data = new TheoryData<string, int>();
            foreach (var kind in MapGenerator.Kinds)
            {
                data.Add(kind, MapGenerator.Version);
            }
            foreach (var kind in MapBattlefields.Kinds)
            {
                data.Add(kind, MapGenerator.LatestVersion);
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(KindsAndVersions))]
    public void AThousandMapsKeepUsableZonesNoWrongOverlapAndAWayBetweenTheSides(string kind, int version)
    {
        var maps = new MapDefinition[Seeds];
        Parallel.For(0, Seeds, seed => maps[seed] = MapGenerator.Generate(kind, seed, version));
        var radius = version == MapGenerator.Version ? MapGenerator.DesignBaseRadius : MapBattlefields.DesignBaseRadius;
        foreach (var map in maps)
        {
            var layout = MapLayout.Check(map.Battlefield, map.ObjectiveIds, radius, map.ArchetypeKind, map.RuinIds);
            Assert.DoesNotContain(layout, p => p.Kind is LayoutProblemKind.ZoneHasNoRoom or LayoutProblemKind.ZoneBlockedIn);
            Assert.DoesNotContain(layout, p => p.Kind == LayoutProblemKind.ObjectiveOutOfReach);
            Assert.Empty(layout);

            var terrain = map.Battlefield.Terrain;
            for (var i = 0; i < terrain.Length; i++)
            {
                for (var j = i + 1; j < terrain.Length; j++)
                {
                    Assert.False(
                        terrain[i].Footprint.Parts.Any(a => terrain[j].Footprint.Parts.Any(b => Overlap(a, b))),
                        $"{map.Id}: '{terrain[i].Id}' and '{terrain[j].Id}' overlap.");
                }
            }

            // The loader refuses overlapping pieces and touching Cover or Wall pieces (U94).
            var again = MapFiles.Parse(MapFiles.ToJson(map), map.Id);
            Assert.Equal(map.Battlefield.Terrain.Length, again.Battlefield.Terrain.Length);

            Assert.True(map.Battlefield.Zones.Length >= 2, map.Id);
            foreach (var zone in map.Battlefield.Zones)
            {
                Assert.True(HasSpot(map.Battlefield, zone.Area.Bounds, zone.ZoneId, radius), $"{map.Id}: no legal set-up spot in '{zone.ZoneId}'.");
            }

            // Each zone can leave and reach every Objective (MapLayout, U85), so a model from one side can walk to the other.
            Assert.True(map.ObjectiveIds.Length > 0 || SidesShareGround(map.Battlefield, radius), $"{map.Id}: the two sides cannot reach each other.");
        }
    }

    private static bool Overlap(Rect a, Rect b) =>
        a.Min.X < b.Max.X && b.Min.X < a.Max.X && a.Min.Y < b.Max.Y && b.Min.Y < a.Max.Y;

    private static bool HasSpot(Battlefield field, Rect zone, string zoneId, Length radius)
    {
        var step = Length.FromThousandths(500);
        for (var x = zone.Min.X + radius; x <= zone.Max.X - radius; x += step)
        {
            for (var y = zone.Min.Y + radius; y <= zone.Max.Y - radius; y += step)
            {
                if (Placement.Check(field, new ModelBody("m", new Point2(x, y), radius), [], zoneId).IsLegal)
                {
                    return true;
                }
            }
        }
        return false;
    }

    // Used when a scenario has no Objectives (Armoured Train): a base can walk from one zone to the other.
    private static bool SidesShareGround(Battlefield field, Length radius)
    {
        var step = Length.FromThousandths(500);
        var nx = (int)(field.Width.Thousandths / step.Thousandths) + 1;
        var ny = (int)(field.Height.Thousandths / step.Thousandths) + 1;
        Point2 At(int i, int j) => new(Length.FromThousandths(i * step.Thousandths), Length.FromThousandths(j * step.Thousandths));
        bool Free(int i, int j) => Placement.Check(field, new ModelBody("m", At(i, j), radius), []).IsLegal;
        bool InZone(int i, int j, Rect zone) => zone.Contains(At(i, j));

        var seen = new bool[nx, ny];
        var queue = new Queue<(int, int)>();
        var west = field.Zones[0].Area.Bounds;
        var east = field.Zones[1].Area.Bounds;
        for (var i = 0; i < nx; i++)
        {
            for (var j = 0; j < ny; j++)
            {
                if (InZone(i, j, west) && Free(i, j))
                {
                    seen[i, j] = true;
                    queue.Enqueue((i, j));
                }
            }
        }
        while (queue.Count > 0)
        {
            var (ci, cj) = queue.Dequeue();
            if (InZone(ci, cj, east))
            {
                return true;
            }
            foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var ni = ci + di;
                var nj = cj + dj;
                if (ni < 0 || nj < 0 || ni >= nx || nj >= ny || seen[ni, nj] || !Free(ni, nj))
                {
                    continue;
                }
                seen[ni, nj] = true;
                queue.Enqueue((ni, nj));
            }
        }
        return false;
    }
}
