using System.Security.Cryptography;
using System.Text;
using Match.Protocol;
using Match.Server;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Sim;

namespace Server.Tests;

// Random battlefields, generator version 2 (MapBattlefields): one for every scenario, from a seed.
public class RandomBattlefieldTests
{
    private const int Seeds = 200;

    public static TheoryData<string> Kinds => [.. MapBattlefields.Kinds];

    private static string ScenarioOf(string kind) => kind == MapBattlefields.ClaimWithTowers ? ClaimNoMansLand.ScenarioId : kind;

    private static string StyleOf(MapDefinition map) => map.Name[..map.Name.LastIndexOf(' ')];

    [Fact]
    public void EveryScenarioThisBuildPlaysHasARandomBattlefield() =>
        Assert.Equal(ScenarioSetups.Definitions.Keys.Order(StringComparer.Ordinal), MapBattlefields.Kinds.Select(ScenarioOf).Distinct().Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Kinds))]
    public void TwoHundredSeedsKeepTheSetUpRulesFitTheScenarioAndMatchOnBothSides(string kind)
    {
        var maps = new MapDefinition[Seeds];
        Parallel.For(0, Seeds, seed => maps[seed] = MapGenerator.Generate(kind, seed));
        var definition = ScenarioSetups.Definitions[ScenarioOf(kind)];
        foreach (var map in maps)
        {
            // MapLayout.Check walks a base of the design radius to every Objective.
            Assert.Empty(MapLayout.Check(map.Battlefield, map.ObjectiveIds, MapBattlefields.DesignBaseRadius, map.ArchetypeKind, map.RuinIds));
            Assert.Empty(definition.Unmet(map.ToScenario(), map.ArchetypeKind));
            Assert.True(map.IsFor(definition.Id));
            Assert.DoesNotContain(map.Battlefield.Terrain, t => t.Kind.HasFlag(TerrainKind.Dangerous));
            // Written to a map file and read back through the loader's own checks, it is the same map.
            Assert.Equal(RecordFormat.MapHash(map.ToScenario()), RecordFormat.MapHash(MapFiles.Parse(MapFiles.ToJson(map), map.Id).ToScenario()));
            BothSidesFaceTheSameGround(map);
            if (kind == MapBattlefields.ClaimWithTowers)
            {
                Assert.Contains(map.Battlefield.Terrain, t => t.IsTower);
            }
        }
        // Different seeds, different ground, in most of the styles.
        Assert.Equal(Seeds, maps.Select(m => RecordFormat.MapHash(m.ToScenario())).Distinct().Count());
        Assert.True(maps.Select(StyleOf).Distinct().Count() >= 5, string.Join(", ", maps.Select(StyleOf).Distinct()));
        Assert.All(maps, m => Assert.Contains(StyleOf(m), MapBattlefields.Styles));
        // Every class of terrain turns up (the Dragon's ground has no towers and no trenches).
        var all = maps.SelectMany(m => m.Battlefield.Terrain).ToList();
        Assert.Contains(all, t => t.Profile == TerrainProfile.Wall && !t.IsTower);
        Assert.Contains(all, t => t.Profile == TerrainProfile.Cover);
        Assert.Contains(all, t => t.IsDifficult);
        Assert.Contains(all, t => t.Smoke);
        Assert.Equal(kind != DragonHunt.ScenarioId, all.Any(t => t.IsTower));
        Assert.Equal(kind != DragonHunt.ScenarioId, all.Any(t => t.IsTrench));
    }

    // Between the zones every rectangle has its twin: turned half round the middle, or mirrored across it.
    private static void BothSidesFaceTheSameGround(MapDefinition map)
    {
        var field = map.Battlefield;
        var (west, east) = (field.Zone(ClaimNoMansLand.West)!.Area.Bounds, field.Zone(ClaimNoMansLand.East)!.Area.Bounds);
        var (x1, x2, h) = (west.Max.X.Thousandths, east.Min.X.Thousandths, field.Height.Thousandths);
        var boxes = field.Terrain.SelectMany(t => t.Footprint.Parts.Select(p =>
                (t.Profile, t.Kind, t.Smoke, Tall: t.Climb?.Height.Thousandths ?? 0, X1: p.Min.X.Thousandths, Y1: p.Min.Y.Thousandths, X2: p.Max.X.Thousandths, Y2: p.Max.Y.Thousandths)))
            .Where(b => b.X1 >= x1 && b.X2 <= x2).ToHashSet();
        Assert.True(boxes.All(b => boxes.Contains(b with { X1 = x1 + x2 - b.X2, X2 = x1 + x2 - b.X1, Y1 = h - b.Y2, Y2 = h - b.Y1 }))
            || boxes.All(b => boxes.Contains(b with { X1 = x1 + x2 - b.X2, X2 = x1 + x2 - b.X1 })), map.Id);
    }

    // Pinned: a change that moves any map must come with a new MapGenerator.LatestVersion (old ids must keep their maps).
    [Fact]
    public void TheMapsArePinned()
    {
        var ids = MapBattlefields.Kinds.SelectMany(k => new[] { $"generated-{k}-v2-1", $"generated-{k}-v2-48213" });
        var hashes = string.Join("\n", ids.Select(id => id + " " + RecordFormat.MapHash(MapGenerator.FromId(id)!.ToScenario())));
        var made = RecordFormat.Base64Url(SHA256.HashData(Encoding.UTF8.GetBytes(hashes)));
        Assert.True(made == Pinned, made);
    }

    private const string Pinned = "dD3FZgMw9iWU9WMGpMO4M6_yajlQ2Xt52YA8US1x_rI";

    [Theory]
    [MemberData(nameof(Kinds))]
    public void BotMatchesOnRandomBattlefieldsEnd(string kind)
    {
        // Seed 17 of Dragon Hunt: the Dragon takes a side's last model, which ends the match.
        var definition = ScenarioSetups.Definitions[ScenarioOf(kind)];
        var failures = new List<string>();
        Parallel.ForEach(new[] { (Content.DefaultPath(), 5), (Content.MeleePath(), 6), (Content.MeleePath(), 17) }, match =>
        {
            var (path, seed) = match;
            var map = MapGenerator.Generate(kind, seed);
            var result = Runner.Run(seed, Content.Load(path), setupOf: models => definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
            if (!result.Terminal)
            {
                lock (failures)
                {
                    failures.Add(map.Id + " " + result.Describe());
                }
            }
        });
        Assert.Empty(failures);
    }

    // The page asks for one map by its id: the match is on it, the record names it, and the unsigned local record replays.
    [Theory]
    [InlineData("ranged-1v1-towers", "claim-no-mans-land-towers")]
    [InlineData("melee-2v2-dont-breathe", "dont-breathe")]
    [InlineData("ranged-2v2-hunt-for-heroes", "hunt-for-heroes")]
    public void AMatchOnAChosenRandomBattlefieldIsRecordedAndReplays(string scenario, string kind)
    {
        var id = MapGenerator.IdOf(kind, 48213);
        var recorder = new CapturingRecorder();
        var harness = new Harness(recorder: recorder);
        var one = harness.Connect();
        one.Send(new CreateMatch(scenario) { Map = id });
        var two = harness.Connect();
        two.Send(new JoinMatch(one.Welcome!.Code));
        var made = RecordFormat.MapHash(MapGenerator.FromId(id)!.ToScenario());
        Assert.Equal(made, RecordFormat.MapHash(one.Mirror.State.Setup!.Scenario!));
        Assert.Equal(made, RecordFormat.MapHash(two.Mirror.State.Setup!.Scenario!));
        Play.ToEnd(one, two, 1);
        var record = Assert.Single(recorder.Closed);
        Assert.Equal(id, record.Map);
        Assert.Equal(made, record.MapHash);
        Assert.Equal(LocalReplayKind.Completed, LocalRecord.Replay(LocalRecord.Make(record)).Kind);
    }
}
