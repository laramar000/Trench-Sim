using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Sim;

// The scenarios a server offers: Claim No Man's Land, on a map from content/maps, with the practice warbands from the
// content files. The first warband in a file takes Seat One (models a1, a2, ...), the second Seat Two (b1, b2, ...).
public static class ScenarioSetups
{
    // Smaller sides for quick tests: "ranged-1v1" ... "melee-3v3" take the first N models of each warband, in file
    // order. They are separate scenario names, so the normal "ranged" and "melee" matches are exactly as before, and a
    // record says which one was played.
    public static readonly int[] TestSizes = [1, 2, 3];

    public static IReadOnlyDictionary<string, MatchSetup> FromFolder(string folder)
    {
        var maps = Maps(folder);
        var all = new Dictionary<string, MatchSetup>(StringComparer.Ordinal);
        foreach (var (name, file) in new[] { ("ranged", WarbandFiles[0]), ("melee", WarbandFiles[1]) })
        {
            var path = Path.Combine(folder, file);
            all[name] = Setup(path, maps[PlainMap]);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}"] = Setup(path, maps[PlainMap], size);
            }
            all[name + TowersSuffix] = Setup(path, maps[TowersMap]);
            // The small test rosters on the tower layout too ("ranged-1v1-towers"): the Test Center plays on towers by default.
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{TowersSuffix}"] = Setup(path, maps[TowersMap], size);
            }
            // Trench-maps stage S6: Scenario IV on its map ("ranged-trench-warfare", "melee-2v2-trench-warfare").
            all[name + TrenchWarfareSuffix] = Setup(path, maps[TrenchWarfareMap], definition: TrenchWarfare.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{TrenchWarfareSuffix}"] = Setup(path, maps[TrenchWarfareMap], size, TrenchWarfare.Definition);
            }
            // U169: Scenario IX on its map ("ranged-fields-of-glory", "melee-2v2-fields-of-glory").
            all[name + FieldsOfGlorySuffix] = Setup(path, maps[FieldsOfGloryMap], definition: FieldsOfGlory.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{FieldsOfGlorySuffix}"] = Setup(path, maps[FieldsOfGloryMap], size, FieldsOfGlory.Definition);
            }
            // U171: Scenario XII on its map ("ranged-great-war", "melee-2v2-great-war").
            all[name + GreatWarSuffix] = Setup(path, maps[GreatWarMap], definition: GreatWar.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{GreatWarSuffix}"] = Setup(path, maps[GreatWarMap], size, GreatWar.Definition);
            }
            // U176: Scenario VII on its map ("ranged-supply-raid", "melee-2v2-supply-raid").
            all[name + SupplyRaidSuffix] = Setup(path, maps[SupplyRaidMap], definition: SupplyRaid.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{SupplyRaidSuffix}"] = Setup(path, maps[SupplyRaidMap], size, SupplyRaid.Definition);
            }
            // U194: Scenario VI on its map ("ranged-dragon-hunt", "melee-2v2-dragon-hunt").
            all[name + DragonHuntSuffix] = Setup(path, maps[DragonHuntMap], definition: DragonHunt.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{DragonHuntSuffix}"] = Setup(path, maps[DragonHuntMap], size, DragonHunt.Definition);
            }
            // U193: Scenario V on its map ("ranged-armoured-train", "melee-2v2-armoured-train").
            all[name + ArmouredTrainSuffix] = Setup(path, maps[ArmouredTrainMap], definition: ArmouredTrain.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{ArmouredTrainSuffix}"] = Setup(path, maps[ArmouredTrainMap], size, ArmouredTrain.Definition);
            }
            // U192: Scenario VIII on its map ("ranged-from-below", "melee-2v2-from-below").
            all[name + FromBelowSuffix] = Setup(path, maps[FromBelowMap], definition: FromBelow.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{FromBelowSuffix}"] = Setup(path, maps[FromBelowMap], size, FromBelow.Definition);
            }
            // U177: Scenario III on its map ("ranged-relic-hunt", "melee-2v2-relic-hunt").
            all[name + RelicHuntSuffix] = Setup(path, maps[RelicHuntMap], definition: RelicHunt.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{RelicHuntSuffix}"] = Setup(path, maps[RelicHuntMap], size, RelicHunt.Definition);
            }
            // U178: Scenario II on its map ("ranged-hunt-for-heroes", "melee-2v2-hunt-for-heroes").
            all[name + HuntForHeroesSuffix] = Setup(path, maps[HuntForHeroesMap], definition: HuntForHeroes.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{HuntForHeroesSuffix}"] = Setup(path, maps[HuntForHeroesMap], size, HuntForHeroes.Definition);
            }
            // U179: Scenario X on its map ("ranged-dont-breathe", "melee-2v2-dont-breathe").
            all[name + DontBreatheSuffix] = Setup(path, maps[DontBreatheMap], definition: DontBreathe.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{DontBreatheSuffix}"] = Setup(path, maps[DontBreatheMap], size, DontBreathe.Definition);
            }
            // U174: Scenario XI on its map ("ranged-high-ground", "melee-2v2-high-ground").
            all[name + HighGroundSuffix] = Setup(path, maps[HighGroundMap], definition: HighGround.Definition);
            foreach (var size in TestSizes)
            {
                all[$"{name}-{size}v{size}{HighGroundSuffix}"] = Setup(path, maps[HighGroundMap], size, HighGround.Definition);
            }
        }
        return all;
    }

    // Towers proposal, stage T3: "ranged-towers" and "melee-towers" are the same matches on the layout with two
    // climbable towers (ClaimNoMansLand.CreateWithTowers). Separate names, so every other scenario is exactly as before.
    public const string TowersSuffix = "-towers";

    // The scenario name for a content scenario and a side size; null size is the normal roster.
    public static string Name(string scenario, int? size) => size is { } n ? $"{scenario}-{n}v{n}" : scenario;

    public static MatchSetup Setup(string contentPath, int? size = null, bool towers = false) =>
        Setup(contentPath, MapFiles.Load(Path.Combine(MapFiles.FolderNextTo(contentPath), (towers ? TowersMap : PlainMap) + ".json")), size);

    public static MatchSetup Setup(string contentPath, MapDefinition map, int? size = null, ScenarioDefinition? definition = null) =>
        Setup(Content.Load(contentPath), map, size, definition);

    // Roster stage 5c: the two warbands of a content text (Roster.MatchReady.ContentJson) on a map, as a server builds
    // a match from the rosters the players sent.
    // U171: the scenario is the one the map is made for (Claim No Man's Land first), so a roster match plays the
    // scenario of the map chosen for it.
    public static MatchSetup FromContentText(string json, MapDefinition map) => Setup(Content.Parse(json), map, null, DefinitionFor(map));

    // U171: the scenario a map is made for: Claim No Man's Land when it is one of its maps, otherwise the first this
    // build plays; null for none.
    public static ScenarioDefinition? DefinitionFor(MapDefinition map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return map.IsFor(ClaimNoMansLand.ScenarioId) ? ClaimNoMansLand.Definition : Definitions.Values.FirstOrDefault(d => map.IsFor(d.Id));
    }

    // U171: a roster match on another map plays that map's scenario with the same models and rules profile.
    public static MatchSetup OnMapWithItsScenario(MatchSetup setup, MapDefinition map)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(map);
        if (map.IsFor(setup.ScenarioId))
        {
            return OnMap(setup, map);
        }
        var definition = DefinitionFor(map) ?? throw new MapFormatException($"Map '{map.Id}' is not made for a scenario this build plays.");
        return OnMap(definition, map, setup.Models, setup.Profile);
    }

    private static MatchSetup Setup(IReadOnlyList<Warband> warbands, MapDefinition map, int? size, ScenarioDefinition? definition)
    {
        var take = size ?? int.MaxValue;
        var models = warbands[0].Models.Take(take).Select((m, i) => new SetupModel(new ModelId($"a{i + 1}"), Seat.One, m.Profile))
            .Concat(warbands[1].Models.Take(take).Select((m, i) => new SetupModel(new ModelId($"b{i + 1}"), Seat.Two, m.Profile)));
        return OnMap(definition ?? ClaimNoMansLand.Definition, map, models, RulesProfile.Default);
    }

    // Trench-maps stage S5: the scenarios this build plays, by id.
    public static readonly IReadOnlyDictionary<string, ScenarioDefinition> Definitions =
        new Dictionary<string, ScenarioDefinition>(StringComparer.Ordinal)
        {
            [ClaimNoMansLand.ScenarioId] = ClaimNoMansLand.Definition,
            [TrenchWarfare.ScenarioId] = TrenchWarfare.Definition,
            [FieldsOfGlory.ScenarioId] = FieldsOfGlory.Definition,
            [GreatWar.ScenarioId] = GreatWar.Definition,
            [HighGround.ScenarioId] = HighGround.Definition,
            [SupplyRaid.ScenarioId] = SupplyRaid.Definition,
            [RelicHunt.ScenarioId] = RelicHunt.Definition,
            [FromBelow.ScenarioId] = FromBelow.Definition,
            [ArmouredTrain.ScenarioId] = ArmouredTrain.Definition,
            [DragonHunt.ScenarioId] = DragonHunt.Definition,
            [HuntForHeroes.ScenarioId] = HuntForHeroes.Definition,
            [DontBreathe.ScenarioId] = DontBreathe.Definition,
        };

    // The same match on another map: the setup's scenario, models and rules profile, with the map's battlefield.
    // Refused (MapFormatException) when the map is not made for the scenario or does not fit what it needs.
    public static MatchSetup OnMap(MatchSetup setup, MapDefinition map)
    {
        ArgumentNullException.ThrowIfNull(setup);
        var definition = Definitions.GetValueOrDefault(setup.ScenarioId)
            ?? throw new MapFormatException($"Scenario '{setup.ScenarioId}' has no definition in this build.");
        return OnMap(definition, map, setup.Models, setup.Profile);
    }

    private static MatchSetup OnMap(ScenarioDefinition definition, MapDefinition map, IEnumerable<SetupModel> models, RulesProfile profile)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (!map.IsFor(definition.Id))
        {
            throw new MapFormatException($"Map '{map.Id}' is not made for {definition.Id}.");
        }
        var unmet = definition.Unmet(map.ToScenario(), map.ArchetypeKind);
        if (!unmet.IsEmpty)
        {
            throw new MapFormatException($"Map '{map.Id}' does not fit {definition.Id}: {string.Join(" ", unmet)}");
        }
        return definition.Setup(map.ToScenario(), map.ArchetypeKind, models, profile);
    }

    // Trench-maps stage S5: the maps a server offers, from content/maps next to the warband files, each checked
    // against the set-up rules (stage S4) for the largest base in the content. A map that breaks them stops the load.
    public static IReadOnlyDictionary<string, MapDefinition> Maps(string contentFolder)
    {
        var maps = MapFiles.LoadFolder(Path.Combine(contentFolder, MapFiles.Folder));
        var largest = LargestBase(contentFolder);
        foreach (var map in maps.Values)
        {
            var problems = map.Problems(largest);
            if (!problems.IsEmpty)
            {
                throw new MapFormatException($"Map '{map.Id}' breaks the set-up rules: {string.Join("; ", problems)}");
            }
        }
        return maps;
    }

    public const string PlacePrefix = "place-";

    // Trench-maps stage S8: a map by id, from the content maps or, for a generated id, made from its seed; null if neither.
    public static MapDefinition? MapById(IReadOnlyDictionary<string, MapDefinition> maps, string id)
    {
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(id);
        // "place-<map>" (U199): that map with its loose pieces for the players to place.
        if (id.StartsWith(PlacePrefix, StringComparison.Ordinal))
        {
            return (maps.GetValueOrDefault(id[PlacePrefix.Length..]) ?? MapGenerator.FromId(id[PlacePrefix.Length..])) is { } map ? map with { Id = id, PlayersPlace = true } : null;
        }
        return maps.GetValueOrDefault(id) ?? MapGenerator.FromId(id);
    }

    // The largest base radius of any model in the content's warband files.
    public static Length LargestBase(string contentFolder) =>
        WarbandFiles.Select(f => Path.Combine(contentFolder, f)).Where(File.Exists)
            .SelectMany(Content.Load).SelectMany(w => w.Models).Select(m => m.Profile.BaseRadius)
            .DefaultIfEmpty(Length.HalfInch).Max();

    public static readonly ImmutableArray<string> WarbandFiles = ["test-warbands.json", "melee-warbands.json"];

    // Trench and maps plan, stage S1: the layouts come from the map files in content/maps. They are the same layouts as
    // ClaimNoMansLand.Create and CreateWithTowers, which stay in Rules.Core as the reference the map tests compare with.
    public const string PlainMap = "claim-no-mans-land";
    public const string TowersMap = "claim-no-mans-land-towers";

    // Trench-maps stage S6.
    public const string TrenchWarfareSuffix = "-trench-warfare";
    public const string TrenchWarfareMap = "trench-warfare";

    // U169.
    public const string FieldsOfGlorySuffix = "-fields-of-glory";
    public const string FieldsOfGloryMap = "fields-of-glory";
    public const string GreatWarSuffix = "-great-war";
    public const string GreatWarMap = "great-war";
    public const string HighGroundSuffix = "-high-ground";
    public const string HighGroundMap = "high-ground";
    public const string SupplyRaidSuffix = "-supply-raid";
    public const string SupplyRaidMap = "supply-raid";
    public const string RelicHuntSuffix = "-relic-hunt";
    public const string RelicHuntMap = "relic-hunt";
    public const string FromBelowSuffix = "-from-below";
    public const string FromBelowMap = "from-below";
    public const string ArmouredTrainSuffix = "-armoured-train";
    public const string ArmouredTrainMap = "armoured-train";
    public const string DragonHuntSuffix = "-dragon-hunt";
    public const string DragonHuntMap = "dragon-hunt";
    public const string HuntForHeroesSuffix = "-hunt-for-heroes";
    public const string HuntForHeroesMap = "hunt-for-heroes";
    public const string DontBreatheSuffix = "-dont-breathe";
    public const string DontBreatheMap = "dont-breathe";
}
