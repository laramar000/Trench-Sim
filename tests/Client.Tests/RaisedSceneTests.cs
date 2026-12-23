using System.Text.Json;
using Client.Core;
using Match.Protocol;
using Rules.Core;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// U197: banks and bridges reach the client, are drawn at the rules' height, and survive a map file and the wire.
public class RaisedSceneTests
{
    private static MapDefinition Train => MapFiles.Load(Path.Combine(MapFiles.FolderNextTo(Content.MeleePath()), "armoured-train.json"));

    private static MatchCreated Created()
    {
        var map = Train;
        return new MatchCreated(Rules.Core.Scenarios.ArmouredTrain.Definition.Setup(map.ToScenario(), map.ArchetypeKind, Content.Load(Content.MeleePath()).SelectMany((w, s) => w.Models.Select((m, i) => new SetupModel(new ModelId($"{"ab"[s]}{i + 1}"), (Seat)s, m.Profile)))));
    }

    [Fact]
    public void TheTrainsBanksAndBridgeAreInTheScene()
    {
        var scene = BoardScene.Of(Reducer.Apply(MatchState.None, Created()), null, ContentNames.None)!;
        Assert.True(scene.Terrain.Single(t => t.Bridge) is { Raised: true, NorthSouth: true, Height: 5 });
        Assert.Equal(["north", "south"], scene.Terrain.Where(t => t is { Raised: true, Bridge: false }).SelectMany(t => t.FlatSides));
        Assert.Contains(scene.Terrain, t => t.Tower);
        Assert.All(scene.Terrain.Where(t => t.Tower), t => Assert.Equal(5, t.Base));
    }

    [Fact]
    public void RaisedGroundSurvivesTheMapFileAndTheWire()
    {
        var file = Train;
        Assert.Equal(3, file.ToScenario().Battlefield.Raised.Length);
        Assert.Equal(file.ToScenario().Battlefield.Raised.Select(r => (r.Id, r.Height, r.Bridge)), MapFiles.Parse(MapFiles.ToJson(file)).ToScenario().Battlefield.Raised.Select(r => (r.Id, r.Height, r.Bridge)));
        GameEvent created = Created();
        var back = JsonSerializer.Deserialize<GameEvent>(JsonSerializer.Serialize(created, Wire.Options), Wire.Options)!;
        Assert.Equal(StateHash.Compute(Reducer.Apply(MatchState.None, created)), StateHash.Compute(Reducer.Apply(MatchState.None, back)));
    }
}
