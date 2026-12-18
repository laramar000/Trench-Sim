using Client.Core;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Rules.Core.Commands;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Hot-seat with no network and no server process (the browser build): the client's own HotSeat and MatchController,
// unchanged, over the in-page server's sockets.
public sealed class InPageHotSeatTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(90);

    private static MatchController Controller(InPageServer server) => new(new MatchControllerOptions
    {
        Endpoint = new Uri("inpage://local"),
        Connect = (_, mirror, _) => Task.FromResult(ClientSession.Attach(server.Connect(), mirror)),
        StaleWait = TimeSpan.FromSeconds(5),
        LogLines = 100_000,
    });

    private static async Task Until(MatchController controller, Func<ScreenState, bool> condition, CancellationToken token)
    {
        while (true)
        {
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Handler() => changed.TrySetResult();
            controller.Changed += Handler;
            try
            {
                if (condition(controller.Snapshot()))
                {
                    return;
                }
                await changed.Task.WaitAsync(token);
            }
            finally
            {
                controller.Changed -= Handler;
            }
        }
    }

    [Fact]
    public async Task TheClientsOwnHotSeatPlaysAMatchOverTheLoopbackWithNoServerProcess()
    {
        using var timeout = new CancellationTokenSource(Patience);
        var token = timeout.Token;
        var recorder = new LocalRecorder();
        var server = new InPageServer(outbox => new Lobby(ScenarioCatalog.FromContent(), () => new SeededDice(3), outbox, recorder: recorder));
        await using var hot = await HotSeat.StartAsync(() => Controller(server), "melee", null, token);
        Assert.Null(hot.Server);
        await Until(hot.One, s => s.Seat == Seat.One && s.Code is not null, token);
        await Until(hot.Two, s => s.Seat == Seat.Two, token);

        var code = hot.One.Snapshot().Code!;
        var bot = new Bot(new Random(3));
        var sent = 0;
        for (var round = 0; round < 3000 && hot.One.Session!.Mirror.State.Phase != Phase.Ended; round++)
        {
            var count = server.Lobby.LogOf(code)!.Count;
            await hot.One.Session!.WaitForAsync(c => c.Mirror.Events == count, token);
            await hot.Two.Session!.WaitForAsync(c => c.Mirror.Events == count, token);
            foreach (var command in bot.Propose(hot.One.Session.Mirror.State).ToList())
            {
                var seat = CommandSeats.Of(command) ?? Seat.One;
                hot.Switch(seat);
                var controller = seat == Seat.One ? hot.One : hot.Two;
                await Until(controller, s => s.InputLocked is null, token);
                if ((await controller.SendAsync(command, "bot", token)).Kind != FeedbackKind.Accepted)
                {
                    break;
                }
                sent++;
                await controller.Session!.WaitForAsync(c => c.Mirror.Events == server.Lobby.LogOf(code)!.Count, token);
            }
        }

        Assert.Equal(Phase.Ended, hot.One.Session!.Mirror.State.Phase);
        Assert.True(sent > 20, $"sent {sent}");
        var log = server.Lobby.LogOf(code)!;
        foreach (var seat in new[] { hot.One, hot.Two })
        {
            await seat.Session!.WaitForAsync(c => c.Mirror.Events == log.Count, token);
            Assert.Null(seat.Session.Failure);
            Assert.Equal(log[^1].Hash, seat.Session.Mirror.Hash);
        }
        var closed = Assert.Single(recorder.Take(), item => item.Kind == LocalRecordItemKind.Closed);
        Assert.Equal(LocalReplayKind.Completed, LocalRecord.Replay(closed.Bytes).Kind);
    }
}
