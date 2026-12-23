using Client.Core;
using Sim;

namespace Client.Tests;

// Trench-maps stage S7: the client's map list names exactly the server's preset maps, each for the scenario it is made
// for, and a create-match name offers only the presets that fit it.
public class MapChoiceTests
{
    // U171: a roster match goes on the chosen map, or the chosen scenario's own map, which picks its scenario.
    [Theory]
    [InlineData("melee", null, null)]
    [InlineData("melee-towers", null, "claim-no-mans-land-towers")]
    [InlineData("ranged-2v2-trench-warfare", null, "trench-warfare")]
    [InlineData("melee-fields-of-glory", null, "fields-of-glory")]
    [InlineData("ranged-great-war", null, "great-war")]
    [InlineData("ranged-great-war", "crossfire", "crossfire")]
    [InlineData("melee-supply-raid", null, "supply-raid")]
    [InlineData("ranged-2v2-relic-hunt", null, "relic-hunt")]
    [InlineData("melee-hunt-for-heroes", null, "hunt-for-heroes")]
    [InlineData("ranged-dont-breathe", null, "dont-breathe")]
    public void ARosterMatchGoesOnTheChosenScenariosMap(string scenario, string? chosen, string? map)
    {
        Assert.Equal(map, MapChoices.RosterMap(scenario, chosen));
        if (map is not null)
        {
            Assert.True(File.Exists(Path.Combine(Repository.Root, "content", MapFiles.Folder, map + ".json")));
        }
    }

    [Fact]
    public void TheListMatchesTheServersPresetMaps()
    {
        var maps = MapFiles.LoadFolder(Path.Combine(Repository.Root, "content", MapFiles.Folder));
        var own = new[] { ScenarioSetups.PlainMap, ScenarioSetups.TowersMap, ScenarioSetups.TrenchWarfareMap, ScenarioSetups.FieldsOfGloryMap, ScenarioSetups.GreatWarMap, ScenarioSetups.HighGroundMap, ScenarioSetups.SupplyRaidMap, ScenarioSetups.RelicHuntMap, ScenarioSetups.HuntForHeroesMap, ScenarioSetups.DontBreatheMap, ScenarioSetups.FromBelowMap, ScenarioSetups.ArmouredTrainMap, ScenarioSetups.DragonHuntMap };
        var presets = MapChoices.All.Where(m => !m.Id.StartsWith(MapChoices.GeneratedPrefix, StringComparison.Ordinal) && !m.Id.StartsWith(MapChoices.PlacePrefix, StringComparison.Ordinal)).ToList();
        Assert.Equal(maps.Keys.Except(own).Order(), presets.Select(m => m.Id).Order());
        // Stage S9: one random map per scenario, a request the server's generator answers with a map for that scenario.
        var random = MapChoices.All.Except(presets).Where(m => !m.Id.StartsWith(MapChoices.PlacePrefix, StringComparison.Ordinal)).ToList();
        // U199: a map whose terrain the players place.
        var placed = Assert.Single(MapChoices.All, m => m.Id.StartsWith(MapChoices.PlacePrefix, StringComparison.Ordinal));
        Assert.NotEmpty(ScenarioSetups.MapById(maps, placed.Id)!.ToScenario().Kit);
        Assert.Equal([MapChoices.ClaimNoMansLand, MapChoices.TrenchWarfare], random.Select(m => m.ScenarioId));
        Assert.All(random, m =>
        {
            Assert.True(MapGenerator.IsRequest(m.Id, out var kind), m.Id);
            Assert.True(MapGenerator.Generate(kind, 3).IsFor(m.ScenarioId), m.Id);
        });
        Assert.All(presets, m =>
        {
            Assert.True(maps[m.Id].IsFor(m.ScenarioId), m.Id);
            Assert.Equal(maps[m.Id].Name, m.Name);
        });
    }

    [Fact]
    public void ANameOffersThePresetsOfItsScenario()
    {
        Assert.Equal(["ruined-village", "shell-holes", "crossfire", "high-hills", "place-crossfire", "generated-claim-no-mans-land"], MapChoices.For("melee-2v2-towers").Select(m => m.Id));
        Assert.Equal(["dust", "broken-line", "generated-trench-warfare"], MapChoices.For("ranged-trench-warfare").Select(m => m.Id));
        // U169, U171, U174, U176: Fields of Glory, Great War, The High Ground and Supply Raid have only their own maps so far
        // (no other presets, no random map).
        Assert.All(ContentNames.Choices.Where(c => !c.EndsWith(ContentNames.FieldsOfGlorySuffix, StringComparison.Ordinal) && !c.EndsWith(ContentNames.GreatWarSuffix, StringComparison.Ordinal)
            && !c.EndsWith(ContentNames.HighGroundSuffix, StringComparison.Ordinal) && !c.EndsWith(ContentNames.SupplyRaidSuffix, StringComparison.Ordinal)
            && !c.EndsWith(ContentNames.RelicHuntSuffix, StringComparison.Ordinal) && !c.EndsWith(ContentNames.HuntForHeroesSuffix, StringComparison.Ordinal)
            && !c.EndsWith(ContentNames.DontBreatheSuffix, StringComparison.Ordinal) && !c.EndsWith(ContentNames.FromBelowSuffix, StringComparison.Ordinal) && !c.EndsWith(ContentNames.ArmouredTrainSuffix, StringComparison.Ordinal) && !c.EndsWith(ContentNames.DragonHuntSuffix, StringComparison.Ordinal)),
            c => Assert.NotEmpty(MapChoices.For(c)));
        Assert.Empty(MapChoices.For("melee-fields-of-glory"));
        Assert.Empty(MapChoices.For("ranged-great-war"));
        Assert.Empty(MapChoices.For("melee-high-ground"));
        Assert.Empty(MapChoices.For("ranged-supply-raid"));
        Assert.Empty(MapChoices.For("melee-relic-hunt"));
        Assert.Empty(MapChoices.For("ranged-hunt-for-heroes"));
        Assert.Empty(MapChoices.For("melee-dont-breathe"));
    }
}
