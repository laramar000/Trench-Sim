using System.Collections.Concurrent;
using Match.Protocol;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Sim;

namespace Server.Tests;

// The trench networks of the random battlefields (generator version 3, MapTrenches): joined up, wide enough, the same for
// both sides, and varied, over hundreds of seeds of every scenario.
public class TrenchNetworkTests
{
    private const int Seeds = 300;

    // The 60 mm base, in thousandths.
    private const long Big = 1181;

    // Half an inch, the generator's grid, and the quarter inch the middle of a 2 1/2" passage stands on.
    private const long Half = 500, Quarter = 250;

    public static TheoryData<string> Kinds => [.. MapBattlefields.Kinds];

    private static bool Defended(string kind) => kind is TrenchWarfare.ScenarioId or DontBreathe.ScenarioId;

    private static string StyleOf(MapDefinition map) => map.Name[..map.Name.LastIndexOf(' ')];

    private static bool Dug(MapDefinition map) => MapBattlefields.DugStyles.Contains(StyleOf(map));

    // Made once for all the tests here.
    private static readonly ConcurrentDictionary<string, Lazy<MapDefinition[]>> Made = new();

    private static MapDefinition[] Make(string kind) => Made.GetOrAdd(kind, k => new(() =>
    {
        var maps = new MapDefinition[Seeds];
        Parallel.For(0, Seeds, seed => maps[seed] = MapGenerator.Generate(k, 1000 + seed));
        return maps;
    })).Value;

    private static bool Is(TerrainBlock t, string prefix) => t.Id.StartsWith(prefix, StringComparison.Ordinal);

    // The trenches by half inch, with the fallen-in ground that parts a passage.
    private static bool[,] Cells(Battlefield field)
    {
        var cells = new bool[field.Width.Thousandths / Half, field.Height.Thousandths / Half];
        foreach (var p in field.Terrain.Where(t => t.IsTrench || Is(t, "collapse-")).SelectMany(t => t.Footprint.Parts))
        {
            for (var x = p.Min.X.Thousandths / Half; x < p.Max.X.Thousandths / Half; x++)
            {
                for (var y = p.Min.Y.Thousandths / Half; y < p.Max.Y.Thousandths / Half; y++)
                {
                    cells[x, y] = true;
                }
            }
        }
        return cells;
    }

    // Each true cell's group, 1 up; cells side by side are one group.
    private static (int[,] Of, int Count) Groups(bool[,] cells)
    {
        var (w, h) = (cells.GetLength(0), cells.GetLength(1));
        var of = new int[w, h];
        var count = 0;
        var queue = new Queue<(int X, int Y)>();
        for (var x = 0; x < w; x++)
        {
            for (var y = 0; y < h; y++)
            {
                if (!cells[x, y] || of[x, y] > 0)
                {
                    continue;
                }
                of[x, y] = ++count;
                queue.Enqueue((x, y));
                while (queue.TryDequeue(out var at))
                {
                    foreach (var (nx, ny) in new[] { (at.X + 1, at.Y), (at.X - 1, at.Y), (at.X, at.Y + 1), (at.X, at.Y - 1) })
                    {
                        if (nx >= 0 && ny >= 0 && nx < w && ny < h && cells[nx, ny] && of[nx, ny] == 0)
                        {
                            of[nx, ny] = count;
                            queue.Enqueue((nx, ny));
                        }
                    }
                }
            }
        }
        return (of, count);
    }

    // Where a 60 mm base's centre can stand, by quarter inch, with the square round the base wholly in the trenches.
    private static bool[,] Stands(bool[,] cells)
    {
        var (w, h) = (cells.GetLength(0), cells.GetLength(1));
        var stands = new bool[2 * w + 1, 2 * h + 1];
        for (var x = 0; x <= 2 * w; x++)
        {
            for (var y = 0; y <= 2 * h; y++)
            {
                long x1 = x * Quarter - Big, x2 = x * Quarter + Big, y1 = y * Quarter - Big, y2 = y * Quarter + Big;
                var fits = x1 >= 0 && y1 >= 0 && x2 <= w * Half && y2 <= h * Half;
                for (var cx = x1 / Half; fits && cx * Half < x2; cx++)
                {
                    for (var cy = y1 / Half; fits && cy * Half < y2; cy++)
                    {
                        fits = cells[cx, cy];
                    }
                }
                stands[x, y] = fits;
            }
        }
        return stands;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryNetworkIsJoinedUpAndTheBiggestBaseWalksAllOfIt(string kind)
    {
        foreach (var map in Make(kind).Where(Dug))
        {
            var field = map.Battlefield;
            var (x1, x2) = (field.Zone(ClaimNoMansLand.West)!.Area.Bounds.Max.X.Thousandths, field.Zone(ClaimNoMansLand.East)!.Area.Bounds.Min.X.Thousandths);
            var (cells, floors) = (Cells(field), field.Terrain.Where(t => t.IsTrench && !field.IsFireStep(t)).ToList());
            var (of, _) = Groups(cells);
            int GroupOf(TerrainBlock t) => of[t.Footprint.Parts[0].Min.X.Thousandths / Half, t.Footprint.Parts[0].Min.Y.Thousandths / Half];

            // One network on each side, or one through the middle that both sides reach. The defender's own sections in its
            // zone are the scenario's, and are linked to it where there is room.
            var between = floors.Where(t => t.Footprint.Parts.Any(p => p.Max.X.Thousandths > x1 && p.Min.X.Thousandths < x2)).ToList();
            Assert.True(between.Select(GroupOf).Distinct().Count() <= 2, map.Id);
            if (!Defended(kind))
            {
                Assert.All(floors, t => Assert.Contains(GroupOf(t), between.Select(GroupOf)));
            }
            if (StyleOf(map) is MapBattlefields.Crossroads or MapBattlefields.Strongpoint)
            {
                Assert.Single(between.Select(GroupOf).Distinct());
            }

            // The base gets from any section to every other of its network along the trench.
            var (walk, _) = Groups(Stands(cells));
            foreach (var network in floors.Where(t => !Is(t, "bay-")).GroupBy(GroupOf))
            {
                var ways = network.Select(t => t.Footprint.Parts.SelectMany(p => Standing(walk, p)).Distinct().ToList()).ToList();
                Assert.All(ways, w => Assert.NotEmpty(w));
                Assert.True(ways.SelectMany(w => w).Distinct().Count() == 1, map.Id);
            }
        }

        static IEnumerable<int> Standing(int[,] walk, Rect p)
        {
            for (var x = p.Min.X.Thousandths / Quarter; x <= p.Max.X.Thousandths / Quarter; x++)
            {
                for (var y = p.Min.Y.Thousandths / Quarter; y <= p.Max.Y.Thousandths / Quarter; y++)
                {
                    if (walk[x, y] > 0)
                    {
                        yield return walk[x, y];
                    }
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void BothSidesHaveTheSameTrenchesOnTheTableAndTheirDepthsAreTheRulesOwn(string kind)
    {
        foreach (var map in Make(kind))
        {
            var field = map.Battlefield;
            var trenches = field.Terrain.Where(t => t.IsTrench).ToList();
            Assert.All(trenches, t => Assert.Equal(field.IsFireStep(t) ? TerrainBlock.MinTrenchDepth : MapBattlefields.DugDepth, t.Depth));
            Assert.All(field.Terrain, t => Assert.All(t.Footprint.Parts, p => Assert.True(p.Min.X >= Length.Zero && p.Min.Y >= Length.Zero && p.Max.X <= field.Width && p.Max.Y <= field.Height)));
            // Off the table's one-sided scenarios, the whole table's trenches are the same turned round or mirrored.
            if (!Defended(kind))
            {
                var cells = Cells(field);
                var (w, h) = (cells.GetLength(0), cells.GetLength(1));
                var at = Enumerable.Range(0, w).SelectMany(x => Enumerable.Range(0, h).Where(y => cells[x, y]).Select(y => (x, y))).ToList();
                Assert.True(at.All(c => cells[w - 1 - c.x, h - 1 - c.y]) || at.All(c => cells[w - 1 - c.x, c.y]), map.Id);
            }
            // Only the defender's own sections count for Trench Warfare (8" or longer, U88).
            if (kind == TrenchWarfare.ScenarioId)
            {
                Assert.Equal(3, trenches.Count(t => Long(t) >= 8000));
            }
        }

        static long Long(TerrainBlock t) => Math.Max((t.Footprint.Bounds.Max.X - t.Footprint.Bounds.Min.X).Thousandths, (t.Footprint.Bounds.Max.Y - t.Footprint.Bounds.Min.Y).Thousandths);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void TheNetworksVaryAndSomeMapsHaveNone(string kind)
    {
        var maps = Make(kind);
        var dug = maps.Where(Dug).ToList();
        if (kind == DragonHunt.ScenarioId)
        {
            Assert.Empty(dug);
            Assert.DoesNotContain(maps, m => m.Battlefield.Terrain.Any(t => t.IsTrench));
            return;
        }
        if (kind == FieldsOfGlory.ScenarioId)
        {
            Assert.Equal(Seeds, dug.Count); // its archetype is Trench Lines
        }
        else
        {
            Assert.InRange(dug.Count, Seeds / 2, Seeds * 4 / 5);
            Assert.All(maps.Except(dug), m => Assert.Equal(Defended(kind), m.Battlefield.Terrain.Any(t => t.IsTrench)));
        }
        // The Gun Batteries of Hunt for Heroes leave room for two of the five.
        Assert.True(dug.Select(StyleOf).Distinct().Count() >= (kind == HuntForHeroes.ScenarioId ? 2 : 3), string.Join(", ", dug.Select(StyleOf).Distinct()));
        // No two networks alike.
        var shapes = dug.Select(m => string.Join("|", m.Battlefield.Terrain.Where(t => t.IsTrench).SelectMany(t => t.Footprint.Parts).Select(p => $"{p.Min.X},{p.Min.Y},{p.Max.X},{p.Max.Y}").Order(StringComparer.Ordinal))).ToList();
        Assert.Equal(dug.Count, shapes.Distinct().Count());
        // Lines, passages, pockets and fire steps, long and short networks; parapets, and fallen-in passages where there are
        // long ones, if the archetype lets a piece stand by a trench.
        string[] beside = kind == FieldsOfGlory.ScenarioId ? [] : Defended(kind) ? ["parapet-"] : ["parapet-", "collapse-"];
        foreach (var part in new[] { "trench-", "comm-", "bay-", "step-" }.Concat(beside))
        {
            Assert.InRange(dug.Count(m => m.Battlefield.Terrain.Any(t => Is(t, part))), 3, dug.Count);
        }
        var sizes = dug.Select(m => m.Battlefield.Terrain.Count(t => t.IsTrench)).ToList();
        Assert.True(sizes.Max() >= 2 * sizes.Min(), $"{sizes.Min()} to {sizes.Max()}");
    }

    [Fact]
    public void TheSameIdMakesTheSameMap()
    {
        foreach (var kind in MapBattlefields.Kinds)
        {
            var id = MapGenerator.IdOf(kind, 77);
            Assert.Equal($"generated-{kind}-v3-77", id);
            Assert.Equal(RecordFormat.MapHash(MapGenerator.FromId(id)!.ToScenario()), RecordFormat.MapHash(MapGenerator.Generate(kind, 77).ToScenario()));
        }
    }

    // Fields of Glory: the trench runs from one edge of the table to the opposite edge (Trench Lines, p. 67).
    [Fact]
    public void FieldsOfGloryIsCrossedFromEdgeToEdge()
    {
        foreach (var map in Make(FieldsOfGlory.ScenarioId))
        {
            var cells = Cells(map.Battlefield);
            var (of, count) = Groups(cells);
            var (w, h) = (cells.GetLength(0), cells.GetLength(1));
            Assert.Contains(Enumerable.Range(1, count), g =>
                (Enumerable.Range(0, h).Any(y => of[0, y] == g) && Enumerable.Range(0, h).Any(y => of[w - 1, y] == g))
                || (Enumerable.Range(0, w).Any(x => of[x, 0] == g) && Enumerable.Range(0, w).Any(x => of[x, h - 1] == g)));
        }
    }

    // The computer opponent plays dug maps to the end, on both sides, and mans the fire steps now and then.
    [Fact]
    public void TheComputerPlaysOnTrenchNetworksAndUsesTheirFireSteps()
    {
        var (inTrench, onStep) = (0, 0);
        Parallel.ForEach(new[] { (GreatWar.ScenarioId, 0), (GreatWar.ScenarioId, 6), (TrenchWarfare.ScenarioId, 0), (FieldsOfGlory.ScenarioId, 3), (FromBelow.ScenarioId, 1), (SupplyRaid.ScenarioId, 1) }, game =>
        {
            var definition = ScenarioSetups.Definitions[game.Item1];
            var map = MapGenerator.Generate(game.Item1, game.Item2);
            Assert.True(Dug(map), map.Name);
            var field = map.Battlefield;
            var bots = new[] { new SmartBot(Seat.One, 3), new SmartBot(Seat.Two, 4) };
            var result = Runner.Run(5, Content.Load(Content.DefaultPath()), setupOf: models => definition.Setup(map.ToScenario(), map.ArchetypeKind, models), player: s =>
            {
                foreach (var body in s.Models.Where(m => m.Position is not null).Select(m => new ModelBody(m.Id.Value, m.Position!.Value, s.Setup!.ProfileOf(m.Id)!.BaseRadius)))
                {
                    if (Trenches.Of(field, body) is { } trench)
                    {
                        Interlocked.Increment(ref inTrench);
                        Interlocked.Add(ref onStep, field.IsFireStep(trench) ? 1 : 0);
                    }
                }
                return SmartBot.Turn(s) is { } seat ? bots[seat == Seat.One ? 0 : 1].Propose(Duel.Seen(s, seat)) : null;
            });
            Assert.True(result.Terminal, map.Id + " " + result.Describe());
        });
        Assert.True(inTrench > 0 && onStep > 0, $"{inTrench} in a trench, {onStep} on a fire step");
    }
}
