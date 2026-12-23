using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Sim;

namespace Rules.Tests.Match;

// The players place the terrain in turns before the match (U199).
public class PlayerTerrainTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "content");

    private static MatchSetup Setup(string map = "place-crossfire") =>
        ScenarioSetups.OnMap(ScenarioSetups.FromFolder(Folder)["ranged"], ScenarioSetups.MapById(ScenarioSetups.Maps(Folder), map)!);

    private static MatchState Begin(MatchSetup setup)
    {
        var made = Reducer.Apply(MatchState.None, new MatchCreated(setup));
        return TurnSequence.Decide(made, new StartMatch(), new SeededDice(1)).State!;
    }

    private static Point2 At(int x, int y) => new(Length.FromInches(x), Length.FromInches(y));

    [Fact]
    public void ThePiecesArePlacedAlternatelyThenTheMatchGoesOnToItsZones()
    {
        var setup = Setup();
        Assert.Equal(["rough-1", "rough-2", "wall-1", "wall-2", "wall-3", "wall-4"], setup.Scenario!.Kit.Select(t => t.Id));
        Assert.Equal(5, setup.Scenario.Battlefield.Terrain.Length);
        var state = Begin(setup);
        Assert.Equal(Phase.PreGame, state.Phase);
        var turns = new List<Seat>();
        while (state.TerrainRound is { } round)
        {
            Assert.Equal(new PendingDecision(DecisionKind.PlaceTerrain, round.Next), state.Pending);
            turns.Add(round.Next);
            var command = TurnSequence.LegalCommands(state).OfType<PlaceTerrain>().First();
            Assert.Equal(ReasonCode.NotYourTurn, TurnSequence.Check(state, command with { Seat = round.Next.Opponent() })!.Code);
            state = TurnSequence.Decide(state, command, new SeededDice(1)).State!;
        }
        Assert.Equal(6, turns.Count);
        Assert.All(turns.Zip(turns.Skip(1)), t => Assert.NotEqual(t.First, t.Second));
        Assert.Equal(DecisionKind.ChooseDeploymentZone, state.Pending!.Kind);
        // The rules' own spots put the map back as it was drawn.
        Assert.Equal(StateHash.Compute(Reducer.Apply(MatchState.None, new MatchCreated(Setup("crossfire")))), StateHash.Compute(Reducer.Apply(MatchState.None, new MatchCreated(state.Setup!))));
    }

    [Fact]
    public void APlayerWhoStopsIsPassedOverAndTheLastToStopLeavesTheRestOff()
    {
        var state = Begin(Setup());
        var first = state.TerrainRound!.Value.Next;
        state = TurnSequence.Decide(state, new FinishTerrain(first), new SeededDice(1)).State!;
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal((first.Opponent(), true), state.TerrainRound);
            state = TurnSequence.Decide(state, TurnSequence.LegalCommands(state).OfType<PlaceTerrain>().First(), new SeededDice(1)).State!;
        }
        state = TurnSequence.Decide(state, new FinishTerrain(first.Opponent()), new SeededDice(1)).State!;
        Assert.Null(state.TerrainRound);
        Assert.Empty(state.Setup!.Scenario!.Kit);
        Assert.Equal(7, state.Setup.Scenario.Battlefield.Terrain.Length);
        Assert.Equal(Phase.Deployment, state.Phase);
    }

    [Fact]
    public void APieceTurnsAndMayNotOverlapOrLeaveTheTableOrShutAnObjectiveIn()
    {
        var setup = Setup();
        // wall-1 is 6" by 1".
        Assert.Null(PlayerTerrain.Refusal(setup, "wall-1", At(8, 15), true));
        var placed = PlayerTerrain.Placed(setup.Scenario!, "wall-1", At(8, 15), true);
        var bounds = placed.Battlefield.Terrain.First(t => t.Id == "wall-1").Footprint.Bounds;
        Assert.Equal((At(8, 15), At(9, 21)), (bounds.Min, bounds.Max));
        Assert.DoesNotContain(placed.Kit, t => t.Id == "wall-1");
        Assert.NotNull(PlayerTerrain.Refusal(setup, "wall-1", At(10, 5), false));
        Assert.NotNull(PlayerTerrain.Refusal(setup, "wall-1", At(31, 5), false));
        Assert.Null(PlayerTerrain.Refusal(setup, "wall-1", At(30, 5), false));
        Assert.NotNull(PlayerTerrain.Refusal(setup, "obj-1", At(8, 15), false));

        // A long wall all the way across the table would shut the two sides apart.
        var field = setup.Scenario!.Battlefield;
        var wide = new TerrainBlock("long-wall", Footprint.Of(new Rect(At(0, 0), At(1, 36))), TerrainProfile.Wall);
        var shut = new MatchSetup(setup.RulesVersion, setup.ScenarioId, setup.TurnLimit, setup.Profile, setup.ZoneIds, setup.Models,
            new Scenario(field, setup.Scenario.ObjectiveIds) { Kit = [wide] });
        Assert.NotNull(PlayerTerrain.Refusal(shut, "long-wall", At(8, 0), false));
        Assert.Null(PlayerTerrain.Refusal(shut, "long-wall", At(8, 0), false, reach: false));
    }

    [Fact]
    public void BotMatchesOnTerrainTheyPlacedEnd()
    {
        var setup = Setup();
        var warbands = Content.Load(Path.Combine(Folder, "test-warbands.json"));
        for (var seed = 1; seed <= 6; seed++)
        {
            var result = Runner.Run(seed, warbands, setupOf: models =>
                new MatchSetup(setup.RulesVersion, setup.ScenarioId, setup.TurnLimit, setup.Profile, setup.ZoneIds, models, setup.Scenario));
            Assert.True(result.Terminal, result.Describe());
            Assert.Contains(result.Log, e => e is TerrainPlaced);
        }
    }
}
