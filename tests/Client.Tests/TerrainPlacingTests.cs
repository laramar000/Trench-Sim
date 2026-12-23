using Client.Core;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// The players place the terrain on the screen (U199).
public class TerrainPlacingTests
{
    [Fact]
    public void APieceIsHeldTurnedShownAndPlacedWithAClick()
    {
        var folder = Path.Combine(Repository.Root, "content");
        var setup = ScenarioSetups.OnMap(ScenarioSetups.FromFolder(folder)["ranged"], ScenarioSetups.MapById(ScenarioSetups.Maps(folder), "place-crossfire")!);
        var state = TurnSequence.Decide(Reducer.Apply(MatchState.None, new MatchCreated(setup)), new StartMatch(), new SeededDice(1)).State!;
        var seat = state.Pending!.Seat;
        var interaction = new Interaction();
        interaction.Update(state, seat.Opponent());
        Assert.Null(interaction.Terrain);
        interaction.Update(state, seat);
        var placing = interaction.Terrain!;
        Assert.Equal(["Rough ground 1 × 4", "Wall 6 × 1", "Wall 4 × 1"], placing.Kinds.Select(k => k.Name));

        placing.Hold("wall-1");
        placing.Turn();
        placing.Hover(12, 6);
        Assert.NotNull(placing.Ghost!.Value.Refusal);
        Assert.Null(placing.Click(12, 6));
        Assert.NotEmpty(placing.Note);
        placing.Hover(8.6, 18);
        Assert.Null(placing.Ghost!.Value.Refusal);
        Assert.Equal((8.0, 15.0, 9.0, 21.0), (placing.Ghost.Value.Area.X0, placing.Ghost.Value.Area.Y0, placing.Ghost.Value.Area.X1, placing.Ghost.Value.Area.Y1));
        var decided = TurnSequence.Decide(state, placing.Click(8.6, 18)!, new SeededDice(1));
        Assert.True(decided.IsAccepted, decided.Rejection?.Text);
        Assert.Contains(BoardScene.Of(decided.State!, null, ContentNames.None)!.Terrain, t => t.Id == "wall-1");

        interaction.Update(decided.State!, seat);
        Assert.Null(interaction.Terrain);
        // The choices are made on the table, not from a list.
        Assert.DoesNotContain(ActionHints.For(state, seat, ContentNames.None), h => h.Command is PlaceTerrain or FinishTerrain);
    }
}
