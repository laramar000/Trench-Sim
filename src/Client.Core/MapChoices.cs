namespace Client.Core;

// Trench-maps stage S7: the preset maps a player can pick when creating a match, besides the map the scenario name
// comes with. The server holds the maps (content/maps) and checks the pick (CreateMatch.Map, stage S5); this list only
// offers them, and a test checks it matches the server's maps. Stage S9 adds a random map; since generator version 2
// (Sim/MapBattlefields) every scenario has one, and the "-towers" matches have their own with climbable towers.
public sealed record MapChoice(string Id, string Name, string ScenarioId);

public static class MapChoices
{
    public const string ClaimNoMansLand = "claim-no-mans-land";
    public const string TrenchWarfare = "trench-warfare";
    public const string FieldsOfGlory = "fields-of-glory";
    public const string GreatWar = "the-great-war";
    public const string HighGround = "the-high-ground";
    public const string SupplyRaid = "supply-raid";
    public const string RelicHunt = "relic-hunt";
    public const string FromBelow = "from-below";
    public const string ArmouredTrain = "armoured-train";
    public const string DragonHunt = "dragon-hunt";
    public const string HuntForHeroes = "hunt-for-heroes";
    public const string DontBreathe = "dont-breathe";

    // Claim No Man's Land on a random map that always has towers.
    public const string ClaimWithTowers = ClaimNoMansLand + "-towers";

    private static readonly string[] RandomKinds =
    [
        ClaimNoMansLand, ClaimWithTowers, TrenchWarfare, FieldsOfGlory, GreatWar, HighGround, SupplyRaid, RelicHunt, FromBelow, ArmouredTrain, DragonHunt, HuntForHeroes, DontBreathe,
    ];

    public static IReadOnlyList<MapChoice> All { get; } =
    [
        new("ruined-village", "Ruined Village", ClaimNoMansLand),
        new("shell-holes", "Shell Holes", ClaimNoMansLand),
        new("crossfire", "Crossfire", ClaimNoMansLand),
        new("high-hills", "High Hills", ClaimNoMansLand),
        new("dust", "Dust", TrenchWarfare),
        new("broken-line", "Broken Line", TrenchWarfare),
        new(PlacePrefix + "crossfire", "Place the terrain in turns", ClaimNoMansLand),
        // Trench-maps stage S9: the server makes a new map for each match; the record names the one it made.
        .. RandomKinds.Select(k => new MapChoice(GeneratedPrefix + k, RandomName, k == ClaimWithTowers ? ClaimNoMansLand : k)),
    ];

    // U199: the map with its loose pieces for the players to place.
    public const string PlacePrefix = "place-";
    public const string GeneratedPrefix = "generated-";
    public const string RandomName = "Random map (a new one each match)";

    // The scenario a create-match name plays ("melee-2v2-trench-warfare" is Trench Warfare).
    public static string ScenarioIdOf(string scenario) =>
        scenario.EndsWith(ContentNames.TrenchWarfareSuffix, StringComparison.Ordinal) ? TrenchWarfare
        : scenario.EndsWith(ContentNames.FieldsOfGlorySuffix, StringComparison.Ordinal) ? FieldsOfGlory
        : scenario.EndsWith(ContentNames.GreatWarSuffix, StringComparison.Ordinal) ? GreatWar
        : scenario.EndsWith(ContentNames.HighGroundSuffix, StringComparison.Ordinal) ? HighGround
        : scenario.EndsWith(ContentNames.SupplyRaidSuffix, StringComparison.Ordinal) ? SupplyRaid
        : scenario.EndsWith(ContentNames.RelicHuntSuffix, StringComparison.Ordinal) ? RelicHunt
        : scenario.EndsWith(ContentNames.DragonHuntSuffix, StringComparison.Ordinal) ? DragonHunt
        : scenario.EndsWith(ContentNames.ArmouredTrainSuffix, StringComparison.Ordinal) ? ArmouredTrain
        : scenario.EndsWith(ContentNames.FromBelowSuffix, StringComparison.Ordinal) ? FromBelow
        : scenario.EndsWith(ContentNames.HuntForHeroesSuffix, StringComparison.Ordinal) ? HuntForHeroes
        : scenario.EndsWith(ContentNames.DontBreatheSuffix, StringComparison.Ordinal) ? DontBreathe
        : ClaimNoMansLand;

    // The kind of random map a create-match name plays on: its scenario's, or the one with towers for a "-towers" name.
    public static string RandomKindOf(string scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        return scenario.EndsWith(ContentNames.TowersSuffix, StringComparison.Ordinal) ? ClaimWithTowers : ScenarioIdOf(scenario);
    }

    public static bool IsRandom(string mapId)
    {
        ArgumentNullException.ThrowIfNull(mapId);
        return mapId.StartsWith(GeneratedPrefix, StringComparison.Ordinal);
    }

    // The presets that fit the scenario of a create-match name, and its random map, in list order.
    public static IReadOnlyList<MapChoice> For(string scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var id = ScenarioIdOf(scenario);
        var random = GeneratedPrefix + RandomKindOf(scenario);
        return [.. All.Where(m => m.ScenarioId == id && (!IsRandom(m.Id) || m.Id == random))];
    }

    public const string DefaultLabel = "The scenario's own map";

    // U171: the map a roster match is created on, which also picks its scenario on the server: the map chosen, or else
    // the own map of the scenario chosen in the list (null: the plain Claim No Man's Land map).
    public static string? RosterMap(string scenario, string? chosen)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        return chosen
            ?? (scenario.EndsWith(ContentNames.TowersSuffix, StringComparison.Ordinal) ? "claim-no-mans-land-towers"
            : scenario.EndsWith(ContentNames.TrenchWarfareSuffix, StringComparison.Ordinal) ? "trench-warfare"
            : scenario.EndsWith(ContentNames.FieldsOfGlorySuffix, StringComparison.Ordinal) ? "fields-of-glory"
            : scenario.EndsWith(ContentNames.GreatWarSuffix, StringComparison.Ordinal) ? "great-war"
            : scenario.EndsWith(ContentNames.HighGroundSuffix, StringComparison.Ordinal) ? "high-ground"
            : scenario.EndsWith(ContentNames.SupplyRaidSuffix, StringComparison.Ordinal) ? "supply-raid"
            : scenario.EndsWith(ContentNames.RelicHuntSuffix, StringComparison.Ordinal) ? "relic-hunt"
            : scenario.EndsWith(ContentNames.DragonHuntSuffix, StringComparison.Ordinal) ? "dragon-hunt"
            : scenario.EndsWith(ContentNames.ArmouredTrainSuffix, StringComparison.Ordinal) ? "armoured-train"
            : scenario.EndsWith(ContentNames.FromBelowSuffix, StringComparison.Ordinal) ? "from-below"
            : scenario.EndsWith(ContentNames.HuntForHeroesSuffix, StringComparison.Ordinal) ? "hunt-for-heroes"
            : scenario.EndsWith(ContentNames.DontBreatheSuffix, StringComparison.Ordinal) ? "dont-breathe"
            : null);
    }
}
