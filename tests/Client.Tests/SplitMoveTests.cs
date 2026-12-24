using Client.Core;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// U236: splitting a move into legs on the table. Off, a click moves at once as ever; on, each click fixes a leg, the last
// can be taken back, and Confirm sends the legs fixed and nothing else.
public class SplitMoveTests
{
    private static readonly PreviewKind[] Paths = [PreviewKind.Move, PreviewKind.Dash];

    private static IEnumerable<MatchState> Open(PreviewKind kind) => PreviewAgreementTests.States.Value.Where(s => s.Phase == Phase.Activation && s.Pending is null
        && s.ActiveModel is { } a && s.FindModel(a)?.Position is not null && Previews.ActionOpen(s, s.FindModel(a)!.Seat, a, kind) is null);

    private static (Interaction On, List<Command> Sent) Choosing(MatchState state, InteractionMode mode)
    {
        var sent = new List<Command>();
        var on = new Interaction { Send = (c, _) => { sent.Add(c); return Task.FromResult(new Feedback(FeedbackKind.Accepted, "Done.")); } };
        on.Update(state, state.FindModel(state.ActiveModel!.Value)!.Seat);
        Assert.True(on.Start(mode));
        return (on, sent);
    }

    private static double Far(TablePoint a, TablePoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    // Round terrain the straight way is refused for, by clicks alone; the server takes the command.
    [Theory]
    [InlineData(InteractionMode.Move)]
    [InlineData(InteractionMode.Dash)]
    public async Task ClicksGoRoundWhatAStraightMoveCannotCross(InteractionMode mode)
    {
        foreach (var state in Open(mode == InteractionMode.Move ? Paths[0] : Paths[1]).Where((_, i) => i % 5 == 0))
        {
            var (on, sent) = Choosing(state, mode);
            var straight = on.ReachArea().ToHashSet();
            Assert.True(on.ToggleLegs());
            foreach (var corner in straight.Where((_, i) => i % 9 == 0))
            {
                Assert.Equal(ClickResult.Waypoint, on.ClickAt(corner.X, corner.Y));
                var beyond = on.ReachArea().Where(p => !straight.Contains(p) && Far(p, corner) > 1).Cast<TablePoint?>().FirstOrDefault(p =>
                    Previews.Path(state, state.FindModel(state.ActiveModel!.Value)!.Seat, PreviewKind.Move, state.ActiveModel.Value, [Previews.PointAt(p!.Value.X, p.Value.Y)]).Refusal is { } no
                    && no.Text.Contains("terrain", StringComparison.Ordinal));
                if (beyond is { } end)
                {
                    var before = on.LegsEnd()!.Value.Left;
                    Assert.Equal(ClickResult.Waypoint, on.ClickAt(end.X, end.Y));
                    Assert.True(on.LegsEnd()!.Value.Left < before);
                    Assert.Empty(sent);
                    await on.ConfirmAsync();
                    var path = sent.Single() switch { MoveModel m => m.Path, DashModel d => d.Path, var c => throw new InvalidOperationException(c.ToString()) };
                    Assert.Equal([Previews.PointAt(corner.X, corner.Y), Previews.PointAt(end.X, end.Y)], path.ToArray());
                    Assert.True(TurnSequence.Decide(state, sent[0], new SeededDice(1)).IsAccepted);
                    return;
                }
                Assert.True(on.RemovePoint());
            }
        }
        Assert.Fail("no state in the sample has terrain in the way");
    }

    private static (Interaction On, List<Command> Sent, TablePoint Start, TablePoint First, TablePoint Second) Split()
    {
        foreach (var state in Open(PreviewKind.Move))
        {
            var (on, sent) = Choosing(state, InteractionMode.Move);
            var start = on.Cursor;
            foreach (var first in on.ReachArea().Where(p => Far(p, start) is > 1.4 and < 2.2))
            {
                Assert.True(on.ToggleLegs());
                Assert.Equal(ClickResult.Waypoint, on.ClickAt(first.X, first.Y));
                if (on.ReachArea().Where(p => Far(p, first) is > 1 and < 2).Cast<TablePoint?>().FirstOrDefault() is { } second)
                {
                    on.Cancel();
                    on.Start(InteractionMode.Move);
                    return (on, sent, start, first, second);
                }
                on.Cancel();
                on.Start(InteractionMode.Move);
            }
        }
        throw new InvalidOperationException("no state with room");
    }

    private static BarItem Item(Interaction on, BarKind kind) => on.Bar(null).Items.Single(i => i.Kind == kind);

    [Fact]
    public async Task ConfirmSendsTheLegsFixedNotWhereThePointerIs()
    {
        var (on, sent, _, first, second) = Split();
        Assert.False(Item(on, BarKind.Legs).On);
        Assert.True(on.ToggleLegs());
        Assert.True(Item(on, BarKind.Legs).On);
        on.SetCursor(first.X, first.Y);
        Assert.False(Item(on, BarKind.Confirm).Enabled);   // nothing fixed yet, only pointed at
        await on.ConfirmAsync();
        Assert.Empty(sent);

        Assert.Equal(ClickResult.Waypoint, on.ClickAt(first.X, first.Y));
        on.SetCursor(second.X, second.Y);                  // on the way to the button
        Assert.Equal(2, on.PathPoints().Count);
        Assert.True(Item(on, BarKind.Confirm).Enabled);
        await on.ConfirmAsync();
        Assert.Equal([Previews.PointAt(first.X, first.Y)], Assert.IsType<MoveModel>(Assert.Single(sent)).Path.ToArray());
    }

    [Fact]
    public async Task UndoTakesBackTheLastLegAndAClickOnTheLastCornerSends()
    {
        var (on, sent, start, first, second) = Split();
        on.ToggleLegs();
        on.ClickAt(first.X, first.Y);
        var left = on.LegsEnd()!.Value.Left;
        on.ClickAt(second.X, second.Y);
        Assert.True(on.RemovePoint());
        Assert.Equal(first, on.Cursor);
        Assert.Equal(left, on.LegsEnd()!.Value.Left);
        Assert.True(on.RemovePoint());
        Assert.Equal(start, on.Cursor);
        Assert.Null(on.Preview);
        Assert.Null(on.LegsEnd());
        Assert.DoesNotContain(on.Bar(null).Items, i => i.Kind == BarKind.Undo);

        on.ClickAt(first.X, first.Y);
        on.ClickAt(second.X, second.Y);
        Assert.Equal(ClickResult.Send, on.ClickAt(second.X + 0.1, second.Y));
        await on.ConfirmAsync();
        Assert.Equal(2, Assert.IsType<MoveModel>(Assert.Single(sent)).Path.Length);
    }

    [Fact]
    public void ALegItCannotGoIsNotFixedAndTheOthersStay()
    {
        var (on, _, start, first, _) = Split();
        on.ToggleLegs();
        on.ClickAt(first.X, first.Y);
        Assert.Equal(ClickResult.Refused, on.ClickAt(start.X < 18 ? 35 : 1, start.Y < 18 ? 35 : 1));
        Assert.StartsWith("Not sent: ", on.Notice);
        Assert.Equal([first], on.Waypoints);
        Assert.True(Item(on, BarKind.Confirm).Enabled);
    }

    [Fact]
    public void APlainClickStillMovesAtOnceAndSplittingEndsWithTheAction()
    {
        var (on, _, _, first, second) = Split();
        Assert.Equal(ClickResult.Send, on.ClickAt(first.X, first.Y));
        on.ToggleLegs();
        on.ClickAt(first.X, first.Y);
        on.ToggleLegs();   // off again: the next click is the last leg, and goes
        Assert.Equal(ClickResult.Send, on.ClickAt(second.X, second.Y));
        Assert.Equal(2, Assert.IsType<MoveModel>(on.Preview!.Command).Path.Length);
        on.ToggleLegs();
        on.Cancel();
        Assert.False(on.ToggleLegs());
        on.Start(InteractionMode.Move);
        Assert.False(on.InLegs);
        Assert.Empty(on.Waypoints);
    }
}
