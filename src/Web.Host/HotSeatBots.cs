using Client.Core;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Rules.Core.Commands;
using Rules.Core.State;
using Sim;

// A hot-seat match through the client's own HotSeat and MatchController, over an in-page server, with the bot
// choosing every command. No process, no thread of its own, no network.
internal static class HotSeatBots
{
    public static async Task<string> PlayAsync(InPageServer server, string scenario, int seed)
    {
        MatchController Controller() => new(new MatchControllerOptions
        {
            Endpoint = new Uri("inpage://local"),
            Connect = (_, mirror, _) => Task.FromResult(ClientSession.Attach(server.Connect(), mirror)),
            LogLines = 100_000,
        });

        await using var hot = await HotSeat.StartAsync(Controller, scenario, null, CancellationToken.None);
        var code = await WaitFor(() => hot.One.Snapshot().Code);
        var bot = new Bot(new Random(seed));
        for (var round = 0; round < 5000 && hot.One.Session!.Mirror.State.Phase != Phase.Ended; round++)
        {
            await Settle(server, code, hot);
            foreach (var command in bot.Propose(hot.One.Session!.Mirror.State).ToList())
            {
                var seat = CommandSeats.Of(command) ?? Seat.One;
                hot.Switch(seat);
                var controller = seat == Seat.One ? hot.One : hot.Two;
                if ((await controller.SendAsync(command, "bot", CancellationToken.None)).Kind != FeedbackKind.Accepted)
                {
                    break;
                }
                await Settle(server, code, hot);
            }
        }
        await Settle(server, code, hot);
        var mirror = hot.One.Session!.Mirror;
        return $"{mirror.Events}\t{mirror.Hash}\t{mirror.State.Phase}";
    }

    private static async Task Settle(InPageServer server, string code, HotSeat hot)
    {
        var count = server.Lobby.LogOf(code)!.Count;
        foreach (var session in new[] { hot.One.Session!, hot.Two.Session! })
        {
            try
            {
                await session.WaitForAsync(c => c.Mirror.Events == count || c.IsClosed, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (TimeoutException)
            {
                throw new InvalidOperationException($"A seat stopped at event {session.Mirror.Events} of {count}.");
            }
            if (session.Mirror.Events != count)
            {
                throw new InvalidOperationException($"A seat's connection ended at event {session.Mirror.Events} of {count}: {session.Failure ?? "no failure recorded"}.");
            }
        }
    }

    private static async Task<string> WaitFor(Func<string?> value)
    {
        while (true)
        {
            if (value() is { } found)
            {
                return found;
            }
            await Task.Delay(5);
        }
    }
}
