using System.Net.WebSockets;
using Match.Cli;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Rules.Core;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Server.Tests;

// The server without a network (web pivot): the ordinary client session over in-memory sockets, against the real Lobby.
public sealed class InPageServerTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private static InPageServer Start(int seed = 1, TimeSpan? rejoinWindow = null) =>
        new(outbox => new Lobby(Scenarios.All, () => new SeededDice(seed), outbox, rejoinWindow: rejoinWindow ?? TimeSpan.Zero));

    [Theory]
    [InlineData("ranged", 1)]
    [InlineData("melee", 366)]
    public async Task TwoSessionsPlayAWholeMatchOverTheLoopbackAndAgreeOnEveryHash(string scenario, int seed)
    {
        using var timeout = new CancellationTokenSource(Patience);
        var server = Start(seed);
        await using var one = ClientSession.Attach(server.Connect());
        var welcome = Assert.IsType<Welcome>(await one.CreateAsync(scenario, timeout.Token));
        await using var two = ClientSession.Attach(server.Connect());
        Assert.IsType<Welcome>(await two.JoinAsync(welcome.Code, timeout.Token));
        Assert.Equal(Seat.One, one.Seat);
        Assert.Equal(Seat.Two, two.Seat);

        await Task.WhenAll(BotPlayer.PlayAsync(one, seed, timeout.Token), BotPlayer.PlayAsync(two, seed + 1, timeout.Token));

        var log = server.Lobby.LogOf(welcome.Code)!;
        Assert.Equal(Phase.Ended, one.Mirror.State.Phase);
        Assert.IsType<MatchEnded>(log[^1].Event);
        await one.WaitForAsync(c => c.Mirror.Events == log.Count, timeout.Token);
        await two.WaitForAsync(c => c.Mirror.Events == log.Count, timeout.Token);
        foreach (var client in new[] { one, two })
        {
            Assert.Null(client.Failure);
            Assert.Equal(log.Select(e => e.Hash), client.Hashes);
        }
    }

    [Fact]
    public async Task ABadMessageIsRefusedAndTheConnectionStaysUsable()
    {
        using var timeout = new CancellationTokenSource(Patience);
        var server = Start();
        await using var client = ClientSession.Attach(server.Connect());
        await client.SendRawAsync("not json"u8.ToArray(), cancellationToken: timeout.Token);
        Assert.Equal(nameof(ProtocolError.Malformed), Assert.IsType<Rejected>(await client.NextAnswerAsync(timeout.Token)).Code);
        Assert.IsType<Welcome>(await client.CreateAsync("ranged", timeout.Token));
    }

    [Fact]
    public async Task AClosedSessionLeavesTheServerAndTheMatchPausesForItsSeat()
    {
        using var timeout = new CancellationTokenSource(Patience);
        var server = Start(rejoinWindow: TimeSpan.FromMinutes(5));
        await using var one = ClientSession.Attach(server.Connect());
        var welcome = Assert.IsType<Welcome>(await one.CreateAsync("ranged", timeout.Token));
        await using var two = ClientSession.Attach(server.Connect());
        Assert.IsType<Welcome>(await two.JoinAsync(welcome.Code, timeout.Token));
        Assert.Equal(2, server.Connections);

        await two.CloseAsync(timeout.Token);

        Assert.Equal(1, server.Connections);
        Assert.Null(server.Lobby.ConnectionOf(welcome.Code, Seat.Two));
        await one.WaitForAsync(c => c.IsPaused, timeout.Token);
    }

    [Fact]
    public async Task ThreeBadTokensArriveAsAPolicyClose()
    {
        using var timeout = new CancellationTokenSource(Patience);
        var server = Start(rejoinWindow: TimeSpan.FromMinutes(5));
        await using var one = ClientSession.Attach(server.Connect());
        var welcome = Assert.IsType<Welcome>(await one.CreateAsync("ranged", timeout.Token));
        await using var two = ClientSession.Attach(server.Connect());
        Assert.IsType<Welcome>(await two.JoinAsync(welcome.Code, timeout.Token));
        await two.CloseAsync(timeout.Token);

        await using var attacker = ClientSession.Attach(server.Connect());
        for (var i = 0; i < Lobby.MaxTokenFailures; i++)
        {
            var forged = RecordFormat.Base64Url(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            Assert.Equal(nameof(ProtocolError.InvalidToken), Assert.IsType<Rejected>(await attacker.RejoinAsync(welcome.Code, forged, timeout.Token)).Code);
        }

        await attacker.Completion.WaitAsync(timeout.Token);
        Assert.True(attacker.IsClosed);
        Assert.Equal(WebSocketCloseStatus.PolicyViolation, attacker.CloseStatus);
    }

    private sealed class ThrowingRecorder : IMatchRecorder
    {
        public void MatchStarted(OpenMatch match) => throw new InvalidOperationException("recorder failed");

        public void MatchClosed(MatchRecordBody record)
        {
        }
    }

    [Fact]
    public async Task AFailureInsideTheServerBreaksOnlyThatConnectionLikeANetworkWould()
    {
        using var timeout = new CancellationTokenSource(Patience);
        var server = new InPageServer(outbox => new Lobby(Scenarios.All, () => new SeededDice(1), outbox, recorder: new ThrowingRecorder()));
        await using var one = ClientSession.Attach(server.Connect());
        var welcome = Assert.IsType<Welcome>(await one.CreateAsync("ranged", timeout.Token));
        await using var two = ClientSession.Attach(server.Connect());

        await Assert.ThrowsAsync<WebSocketException>(() => two.JoinAsync(welcome.Code, timeout.Token));

        await two.Completion.WaitAsync(timeout.Token);
        Assert.True(two.IsClosed);
        Assert.Equal(1, server.Connections);
    }
}
