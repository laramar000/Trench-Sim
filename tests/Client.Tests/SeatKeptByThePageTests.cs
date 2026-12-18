using Client.Core;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// The browser page keeps its seat in its own storage (MatchControllerOptions.SaveSeat/ForgetSavedSeat), not in a folder:
// the seat is saved before the server drops the old token, rejoins with it, and is forgotten when the match is gone.
public sealed class SeatKeptByThePageTests
{
    private sealed class Page
    {
        public readonly List<SavedSeat> Saved = [];
        public readonly List<(string MatchId, Seat Seat)> Forgotten = [];
    }

    private static MatchController Controller(InPageServer server, Page page) => new(new MatchControllerOptions
    {
        Endpoint = new Uri("inpage://local"),
        Connect = (_, mirror, _) => Task.FromResult(ClientSession.Attach(server.Connect(), mirror)),
        SaveSeat = seat => { page.Saved.Add(seat); return true; },
        ForgetSavedSeat = (matchId, seat) => page.Forgotten.Add((matchId, seat)),
    });

    private static async Task<bool> Eventually(Func<bool> condition)
    {
        for (var wait = 0; wait < 400 && !condition(); wait++)
        {
            await Task.Delay(25);
        }
        return condition();
    }

    [Fact]
    public async Task ASeatIsSavedByThePageAndTakenBackWithTheSavedToken()
    {
        var server = new InPageServer(outbox => new Lobby(ScenarioCatalog.FromContent(), () => new SeededDice(3), outbox));
        var page = new Page();
        await using var host = Controller(server, page);
        var created = Assert.IsType<Welcome>(await host.CreateAsync("melee", null, CancellationToken.None));
        Assert.True(await Eventually(() => page.Saved.Count == 1));
        var seat = page.Saved[0];
        Assert.Equal(created.Code, seat.Code);
        Assert.Equal(created.MatchId, seat.MatchId);
        Assert.Equal(Seat.One, seat.Seat);

        // The page is closed and opened again: a new controller takes the seat back with the saved token.
        var page2 = new Page();
        await using var again = Controller(server, page2);
        var answer = await again.RejoinSavedAsync(seat, CancellationToken.None);
        var welcome = Assert.IsType<Welcome>(answer);
        Assert.Equal(created.Code, welcome.Code);
        Assert.Equal(Seat.One, welcome.Seat);
        Assert.True(await Eventually(() => page2.Saved.Count == 1));
        Assert.NotEqual(seat.Token, page2.Saved[0].Token);
    }

    [Fact]
    public async Task AMatchTheServerDoesNotHaveIsRefusedAndForgotten()
    {
        var server = new InPageServer(outbox => new Lobby(ScenarioCatalog.FromContent(), () => new SeededDice(3), outbox));
        var page = new Page();
        await using var controller = Controller(server, page);
        var gone = new SavedSeat("inpage://local", "ZZZZZZ", "00000000000000000000000000000000", Seat.Two, new string('a', 43));
        var answer = await controller.RejoinSavedAsync(gone, CancellationToken.None);
        Assert.IsType<Rejected>(answer);
        Assert.Single(page.Forgotten);
        Assert.Equal(Seat.Two, page.Forgotten[0].Seat);
    }
}
