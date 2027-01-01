using System.Text;
using Match.Cli;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Rules.Core.State;

namespace Server.Tests;

// A match hosted in a player's page (docs/web.md): the guest is not trusted, and the host can come back after a reload.
public sealed class PeerPageServerTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("trench-peer-");
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromMinutes(1));

    public void Dispose()
    {
        _timeout.Dispose();
        _dir.Delete(recursive: true);
    }

    private CancellationToken Token => _timeout.Token;

    private PeerPageServer NewServer(string folder = "live", TimeProvider? time = null) => new(Scenarios.All, Path.Combine(_dir.FullName, folder), time: time);

    private async Task<(PeerPageServer Server, ClientSession Host, Welcome Welcome)> Hosted()
    {
        var server = NewServer();
        var host = ClientSession.Attach(server.ConnectHost());
        return (server, host, Assert.IsType<Welcome>(await host.CreateAsync("melee", Token)));
    }

    private static string Json(ClientMessage message) => Encoding.UTF8.GetString(Codec.Encode(message));

    private static bool Join(PeerPageServer server, int seed = 7)
    {
        server.OpenGuest();
        return server.UseDice(seed) && server.GuestReceive(Json(new JoinMatch(server.Code)));
    }

    // The newest seat token the guest was sent.
    private static string TokenIn(string lines) => lines.Split('\n')
        .Select(l => Codec.ParseServer(Encoding.UTF8.GetBytes(l), out _)).OfType<Welcome>().Last().SeatToken!;

    [Fact]
    public async Task TheCodeIsLongEnoughToHideTheIntroductionAndIsTheMatchsOwn()
    {
        var (server, host, welcome) = await Hosted();
        await using var _ = host;
        Assert.Equal(PeerPageServer.CodeLength, welcome.Code.Length);
        Assert.Equal(server.Code, welcome.Code);
    }

    [Fact]
    public async Task AGuestThatJoinsBeforeTheDiceAreAgreedIsDroppedAndTheMatchKeepsWaiting()
    {
        var (server, host, _) = await Hosted();
        await using var __ = host;
        server.OpenGuest();
        Assert.False(server.GuestReceive(Json(new JoinMatch(server.Code))));
        Assert.True(server.IsWaiting);
        Assert.False(server.GuestReceive(Json(new JoinMatch(server.Code))));

        Assert.True(Join(server));
        Assert.True(server.GuestIsSeated);
        Assert.Equal(MatchStatus.Playing, server.Lobby.StatusOf(server.Code));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"v\":2,\"type\":\"CreateMatch\",\"scenario\":\"melee\"}")]
    [InlineData("{\"peer\":1,\"t\":\"reveal\"}")]
    [InlineData(null)] // too long
    public async Task AGuestThatSendsAnythingElseIsDroppedAndTheNextOneCanJoin(string? sent)
    {
        var (server, host, _) = await Hosted();
        await using var __ = host;
        server.OpenGuest();
        Assert.True(server.UseDice(1));
        Assert.False(server.GuestReceive(sent ?? new string(' ', ProtocolLimits.MaxClientMessageBytes + 1)));
        Assert.True(server.IsWaiting);
        Assert.Equal("", server.DrainGuest());
        Assert.True(Join(server));
    }

    [Fact]
    public async Task ARealCreateMatchNeverReachesTheLobby()
    {
        var (server, host, _) = await Hosted();
        await using var __ = host;
        server.OpenGuest();
        Assert.True(server.UseDice(1));
        Assert.False(server.GuestReceive(Json(new CreateMatch("melee"))));
        Assert.Equal(1, server.Lobby.MatchCount);
    }

    [Fact]
    public async Task DiceAreTakenOnceFromEachGuestAndNeverOnceTheMatchHasBegun()
    {
        var (server, host, _) = await Hosted();
        await using var __ = host;
        Assert.False(server.UseDice(5)); // nobody to agree them with
        server.OpenGuest();
        Assert.True(server.UseDice(5));
        Assert.False(server.UseDice(6));

        Assert.True(Join(server, seed: 7)); // a new guest agrees its own
        Assert.False(server.UseDice(8));
        server.DropGuest();
        server.OpenGuest();
        Assert.False(server.UseDice(9));
        Assert.Equal(7, server.Snapshot("")!.Seed);
    }

    [Fact]
    public async Task AGuestThatIsGonePausesTheMatchAndOnlyItsTokenTakesTheSeatBack()
    {
        var (server, host, _) = await Hosted();
        await using var __ = host;
        Assert.True(Join(server));
        var token = TokenIn(server.DrainGuest());

        server.OpenGuest(); // a new connection: the old one's seat is not its seat
        Assert.Equal(MatchStatus.Paused, server.Lobby.StatusOf(server.Code));
        Assert.False(server.GuestIsSeated);
        server.GuestReceive(Json(new JoinMatch(server.Code)));
        server.GuestReceive(Json(new Rejoin(server.Code, new string('A', ProtocolLimits.SeatTokenLength), 0, null)));
        Assert.False(server.GuestIsSeated);

        server.OpenGuest();
        Assert.True(server.GuestReceive(Json(new Rejoin(server.Code, token, 0, null))));
        Assert.True(server.GuestIsSeated);
        Assert.Equal(MatchStatus.Playing, server.Lobby.StatusOf(server.Code));
    }

    [Fact]
    public async Task TheOtherSeatCanRestoreTheMatchAndTheOldHostTakesTheGuestSeat()
    {
        var (server, host, welcome) = await Hosted();
        Assert.True(Join(server));
        var guestToken = TokenIn(server.DrainGuest());
        var hostToken = host.SeatToken!;
        var kept = server.Snapshot("")!;

        var back = NewServer("takeover");
        Assert.Null(back.Restore(welcome.MatchId, kept.Journal!, kept.Seed, kept.Rolls));
        Assert.Equal(server.Lobby.LogOf(server.Code)!.Select(e => e.Hash), back.Lobby.LogOf(back.Code)!.Select(e => e.Hash));

        await using var guestAsHost = ClientSession.Attach(back.ConnectHost());
        Assert.IsType<Welcome>(await guestAsHost.RejoinAsync(back.Code, guestToken, Token));
        back.OpenGuest();
        Assert.True(back.GuestReceive(Json(new Rejoin(back.Code, hostToken, 0, null))));
        Assert.True(back.GuestIsSeated);
        Assert.Equal(MatchStatus.Playing, back.Lobby.StatusOf(back.Code));
        var now = back.Snapshot("")!;
        Assert.Equal((kept.Seed, kept.Rolls), (now.Seed, now.Rolls));
        Assert.Equal(server.Lobby.LogOf(server.Code)!.Select(e => e.Hash), back.Lobby.LogOf(back.Code)!.Select(e => e.Hash));
        await host.DisposeAsync();
    }

    [Fact]
    public async Task AReloadedHostGoesOnWithTheMatchAndItsDice()
    {
        var (server, host, welcome) = await Hosted();
        Assert.Null(server.Snapshot(""));
        Assert.True(Join(server));
        var guestToken = TokenIn(server.DrainGuest());
        var kept = server.Snapshot("")!;
        Assert.Null(server.Snapshot(kept.Mark)!.Journal); // nothing new: nothing to write again

        var back = NewServer("after");
        Assert.Null(back.Restore(welcome.MatchId, kept.Journal!, kept.Seed, kept.Rolls));
        Assert.Equal(server.Code, back.Code);
        Assert.Equal(server.Lobby.LogOf(server.Code)!.Select(e => e.Hash), back.Lobby.LogOf(back.Code)!.Select(e => e.Hash));

        await using var hostAgain = ClientSession.Attach(back.ConnectHost());
        Assert.IsType<Welcome>(await hostAgain.RejoinAsync(back.Code, host.SeatToken!, Token));
        back.OpenGuest();
        Assert.True(back.GuestReceive(Json(new Rejoin(back.Code, guestToken, 0, null))));
        Assert.Equal(MatchStatus.Playing, back.Lobby.StatusOf(back.Code));
        var now = back.Snapshot("")!;
        Assert.Equal((kept.Seed, kept.Rolls), (now.Seed, now.Rolls));
        await host.DisposeAsync();
    }

    [Fact]
    public async Task APausedMatchWaitsForHoursNotMinutes()
    {
        var time = new ManualTime(DateTimeOffset.UnixEpoch);
        var server = NewServer(time: time);
        await using var host = ClientSession.Attach(server.ConnectHost());
        Assert.IsType<Welcome>(await host.CreateAsync("melee", Token));
        Assert.True(Join(server));
        var token = TokenIn(server.DrainGuest());
        server.DropGuest();
        time.Advance(TimeSpan.FromHours(12));
        server.Tick();
        Assert.NotNull(server.Snapshot("")); // still worth keeping

        server.OpenGuest();
        Assert.True(server.GuestReceive(Json(new Rejoin(server.Code, token, 0, null))));
        Assert.Equal(MatchStatus.Playing, server.Lobby.StatusOf(server.Code));
    }

    [Fact]
    public async Task APlayerHostedMatchHasNoPauseCap()
    {
        var time = new ManualTime(DateTimeOffset.UnixEpoch);
        var server = NewServer(time: time);
        await using var host = ClientSession.Attach(server.ConnectHost());
        Assert.IsType<Welcome>(await host.CreateAsync("melee", Token));
        Assert.True(Join(server));
        server.DropGuest();
        Assert.Equal(time.GetUtcNow() + PeerPageServer.RejoinWindow, server.Lobby.DeadlineOf(server.Code, Seat.Two));
    }

    [Fact]
    public void AKeptMatchThatIsDamagedOrNamedForAnotherIsRefused()
    {
        Assert.NotNull(NewServer().Restore(MatchIds.New(), "junk"u8.ToArray(), 1, 0));
        Assert.Throws<ArgumentException>(() => NewServer().Restore("../elsewhere", [], 1, 0));
    }

    [Fact]
    public void SkippingRollsRestoresTheSameSequence()
    {
        var first = new CountingSeededDice(42);
        for (var i = 0; i < 7; i++)
        {
            first.RollD6();
        }
        var restored = new CountingSeededDice(42, skip: 7);
        Assert.Equal(first.RollD6(), restored.RollD6());
        Assert.Equal(8, restored.Rolls);
    }
}
