using Client.Core;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Events;
using Rules.Core.Scenarios;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// U198 in the client, on the High Hills map (hill-1 x 15.5 to 20.5, y 2 to 6; hill-2 y 8 to 12, both 3" and sheer).
public class JumpClientTests
{
    private static (MatchState State, Seat Seat) At(double x, double y)
    {
        var map = MapFiles.Load(Path.Combine(MapFiles.FolderNextTo(Content.MeleePath()), "high-hills.json"));
        var run = Runner.Run(1, Content.Load(Content.DefaultPath()), setupOf: models => ClaimNoMansLand.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
        var state = MatchState.None;
        foreach (var e in run.Log)
        {
            state = Reducer.Apply(state, e);
            if (state is { Phase: Phase.Activation, Pending: null, Actions: ActionsTaken.None, ActiveModel: { } id } && state.Models.All(m => m.Id == id || m.Position is not { } p || Math.Abs(p.X.Thousandths - 18000) > 6000))
            {
                return (state with { Models = [.. state.Models.Select(m => m.Id == id ? m with { Position = Previews.PointAt(x, y) } : m)] }, state.FindModel(id)!.Seat);
            }
        }
        throw new InvalidOperationException("No state to start from.");
    }

    [Fact]
    public void AClickOnTheNextHillJumpsAndTheServerAgrees()
    {
        var (state, seat) = At(18, 5.5);
        var interaction = new Interaction();
        interaction.Update(state, seat);
        Assert.True(interaction.Start(InteractionMode.Move));
        interaction.SetCursor(18, 8.5);
        var preview = interaction.Preview!;
        Assert.True(preview.Legal, preview.Refusal?.Text);
        Assert.Contains(Previews.JumpFact, preview.Facts);
        var decided = TurnSequence.Decide(state, preview.Command!, new SeededDice(3));
        Assert.True(decided.IsAccepted, decided.Rejection?.Text);
        Assert.True(Assert.IsType<SideClimbDeclared>(decided.Events[0]).Jump);
    }

    [Fact]
    public void AClickOnASheerHillFromTheGroundClimbsIt()
    {
        var (state, seat) = At(14, 4);
        var interaction = new Interaction();
        interaction.Update(state, seat);
        Assert.True(interaction.Start(InteractionMode.Move));
        interaction.SetCursor(16, 4);
        Assert.True(interaction.Preview!.Legal, interaction.Preview.Refusal?.Text);
        Assert.Contains(Previews.SideClimbFact, interaction.Preview.Facts);
        Assert.True(BoardScene.Of(state, null, ContentNames.None)!.Terrain.Single(t => t.Id == "hill-1") is { Sheer: true, Height: 3, Tower: false });
    }
}
