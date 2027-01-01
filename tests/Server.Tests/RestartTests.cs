using System.Net.WebSockets;
using System.Text;
using Match.Cli;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Roster;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Server.Tests;

// Matches in play survive a restart of the server: over real WebSockets, stopped cleanly or as a crash leaves the data
// folder (a copy of it taken while the server runs, whole or with its last line cut short). Killing and stopping the real
// binary is in ReconnectNetworkTests.
public sealed class RestartTests : IAsyncLifetime
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromMinutes(3));
    private readonly List<ClientSession> _clients = [];
    private readonly List<MatchServer> _servers = [];
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("trench-restart-");
    private int _copies;

    private CancellationToken Token => _timeout.Token;
    private ManualTime Time { get; } = new();
    private string Data => Path.Combine(_dir.FullName, "server");

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }
        foreach (var server in _servers)
        {
            await server.DisposeAsync();
        }
        _timeout.Dispose();
        _dir.Delete(recursive: true);
    }

    private async Task<MatchServer> Start(string? data = null, int seed = 1, TimeSpan? window = null, IWriteFaults? faults = null)
    {
        var server = await MatchServer.StartAsync(new MatchServerOptions
        {
            NewDice = () => new SeededDice(seed),
            ShutdownGrace = TimeSpan.FromSeconds(3),
            RejoinWindow = window ?? Window,
            Time = Time,
            TickInterval = TimeSpan.FromMilliseconds(20),
            DataDirectory = data ?? Data,
            WriteFaults = faults,
        }, Token);
        _servers.Add(server);
        return server;
    }

    private async Task Stop(MatchServer server)
    {
        _servers.Remove(server);
        await server.DisposeAsync();
    }

    private async Task<ClientSession> Connect(MatchServer server, MatchMirror? mirror = null, bool saves = true)
    {
        var client = await ClientSession.ConnectAsync(server.Endpoint, Token, mirror: mirror);
        client.SaveToken = _ => saves;
        _clients.Add(client);
        return client;
    }

    private async Task<(ClientSession One, ClientSession Two, Welcome Welcome)> Pair(MatchServer server, string scenario = "ranged", bool saves = true)
    {
        var one = await Connect(server, saves: saves);
        var welcome = Assert.IsType<Welcome>(await one.CreateAsync(scenario, Token));
        var two = await Connect(server, saves: saves);
        Assert.IsType<Welcome>(await two.JoinAsync(welcome.Code, Token));
        await Settle(server, welcome.Code, one, two);
        return (one, two, welcome);
    }

    private async Task Settle(MatchServer server, string code, params ClientSession[] clients)
    {
        var count = server.Lobby.LogOf(code)!.Count;
        foreach (var client in clients)
        {
            await client.WaitForAsync(c => c.Mirror.Events >= count, Token);
        }
    }

    // Both bots play until the match has this many events; then the caller acts while they are still playing.
    private async Task<Task> PlayPast(int events, ClientSession one, ClientSession two)
    {
        var playing = Task.WhenAll(PlayQuietly(one, 3), PlayQuietly(two, 4));
        await one.WaitForAsync(c => c.Mirror.Events >= events, Token);
        return playing;
    }

    private async Task PlayQuietly(ClientSession session, int seed)
    {
        try
        {
            await BotPlayer.PlayAsync(session, seed, Token);
        }
        catch (Exception e) when (e is WebSocketException or InvalidOperationException or System.Threading.Channels.ChannelClosedException or IOException
            || (e is OperationCanceledException && !Token.IsCancellationRequested))
        {
            // The server stopped under the bot: that is the test.
        }
    }

    private async Task<Welcome> Rejoin(ClientSession session, string code, string token)
    {
        var back = Assert.IsType<Welcome>(await session.RejoinAsync(code, token, Token));
        await session.WaitForAsync(c => c.Synchronized, Token);
        Assert.Null(session.Failure);
        return back;
    }

    // The data folder as it is on disk this moment: what a killed server leaves.
    private string CrashImage()
    {
        var copy = Path.Combine(_dir.FullName, $"crash-{++_copies}");
        Copy(Data, copy);
        return copy;
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(to, File.GetUnixFileMode(from));
        }
        foreach (var file in Directory.EnumerateFiles(from).Where(f => Path.GetFileName(f) != "server.lock"))
        {
            try
            {
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            }
            catch (Exception e) when (e is FileNotFoundException || (e is IOException && IsTemp(file)))
            {
                // A temporary file the running server renamed, or still holds open, between the listing and the copy.
            }
        }
        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }

    private static bool IsTemp(string path)
    {
        var name = Path.GetFileName(path);
        return name.StartsWith('.') && name.EndsWith(".tmp", StringComparison.Ordinal);
    }

    // Pair returns once both clients have the events. The seats line is written when each client confirms its token,
    // which can land after that. The journal is not ready to damage until that line is there.
    private async Task WaitForSavedSeats(string matchId)
    {
        var path = Journal(Data, matchId);
        while (!File.Exists(path) || File.ReadAllLines(path).Length <= 3)
        {
            await Task.Delay(10, Token);
        }
    }

    private static string Journal(string data, string matchId) => Path.Combine(data, "matches", "live", matchId + ".jsonl");

    private static string Record(string data, string matchId) => Path.Combine(data, "matches", matchId + ".json");

    private static RecordVerdict VerdictOf(MatchServer server, string matchId) =>
        RecordVerifier.VerifyFile(server.Records!.Store.RecordPath(matchId), [server.SigningKey!.Trusted]);

    private static void AssertNothingOpen(string data)
    {
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(data, "matches", "live")));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(data, "matches", "open")));
    }

    private static string Encoded(EventPublished e) => Encoding.UTF8.GetString(Codec.Encode(e));

    private static ProtocolError CodeOf(ServerMessage? answer) => Enum.Parse<ProtocolError>(Assert.IsType<Rejected>(answer).Code);

    // Stopped in the middle of play and started again, twice: nobody is told the match ended, both players come back with
    // their copies and tokens, the log goes on from where it was, and the record of the whole match verifies.
    [Theory]
    [InlineData("ranged")]
    [InlineData("melee")]
    [InlineData("ranged-trench-warfare")]
    [InlineData("melee-hunt-for-heroes")]
    [InlineData("ranged-dont-breathe")]
    public async Task AMatchGoesOnAfterTheServerIsStoppedAndStarted(string scenario)
    {
        var server = await Start(seed: 3);
        var (one, two, welcome) = await Pair(server, scenario);
        foreach (var events in new[] { 25, 45 })
        {
            var playing = await PlayPast(events, one, two);
            await server.StopAsync();
            await playing;
            await Task.WhenAll(one.Completion, two.Completion).WaitAsync(Token);
            var before = server.Lobby.LogOf(welcome.Code)!;
            foreach (var client in new[] { one, two })
            {
                Assert.Null(client.Aborted);
                Assert.Contains(client.Notices, n => n.Kind == NoticeKind.ServerShutdown);
                Assert.Equal(WebSocketCloseStatus.EndpointUnavailable, client.CloseStatus);
                Assert.Equal(ReconnectDecision.Reconnect, Reconnector.Decide(client));
            }
            await Stop(server);
            Assert.False(File.Exists(Record(Data, welcome.MatchId)));

            server = await Start(seed: 100 + events);
            Assert.Equal([welcome.MatchId], server.Recovery!.Restored);
            Assert.Equal(MatchStatus.Paused, server.Lobby.StatusOf(welcome.Code));
            Assert.Equal(before.Select(Encoded), server.Lobby.LogOf(welcome.Code)!.Select(Encoded));

            var known = one.Mirror.Events;
            var oneBack = await Connect(server, one.Mirror);
            var first = await Rejoin(oneBack, welcome.Code, one.SeatToken!);
            Assert.Equal((Seat.One, known, MatchStatus.Paused), (first.Seat, first.ReplayFrom, first.Status));
            await oneBack.WaitForAsync(c => c.IsPaused, Token);
            // A new process, without a copy of the match.
            var twoBack = await Connect(server);
            var second = await Rejoin(twoBack, welcome.Code, two.SeatToken!);
            Assert.Equal((Seat.Two, 0, MatchStatus.Playing), (second.Seat, second.ReplayFrom, second.Status));
            await oneBack.WaitForAsync(c => !c.IsPaused, Token);
            (one, two) = (oneBack, twoBack);
        }

        await Task.WhenAll(PlayQuietly(one, 5), PlayQuietly(two, 6));
        await one.WaitForAsync(c => c.Mirror.State.Phase == Phase.Ended, Token);
        await two.WaitForAsync(c => c.Mirror.State.Phase == Phase.Ended, Token);
        Assert.Equal(one.Mirror.Hash, two.Mirror.Hash);
        Assert.True(await server.Records!.DrainAsync(TimeSpan.FromSeconds(30)));
        var verdict = VerdictOf(server, welcome.MatchId);
        Assert.Equal(VerdictKind.Completed, verdict.Kind);
        Assert.Equal(one.Mirror.Hash, verdict.FinalHash);
        Assert.Equal(welcome.Code, verdict.Body!.Code);
        AssertNothingOpen(Data);
    }

    // A command is applied at most once across a restart, accepted or refused by the rules: a resend gets the same answer.
    [Fact]
    public async Task AResendAfterARestartGetsTheAnswerItAlreadyHad()
    {
        var server = await Start();
        var (one, two, welcome) = await Pair(server);
        await one.SubmitAsync(new ActivateModel(Seat.One, new ModelId("zz9")), Token);
        var refused = one.LastSubmit!;
        SubmitCommand? accepted = null;
        var playing = await PlayPast(20, one, two);
        await one.WaitForAsync(c => c.LastSubmit is not null, Token);
        await server.StopAsync();
        await playing;
        accepted = one.LastSubmit!;
        var before = server.Lobby.LogOf(welcome.Code)!.Count;
        await Stop(server);

        server = await Start();
        var back = await Connect(server, one.Mirror);
        var hello = await Rejoin(back, welcome.Code, one.SeatToken!);
        await Rejoin(await Connect(server, two.Mirror), welcome.Code, two.SeatToken!);
        await back.WaitForAsync(c => !c.IsPaused, Token);
        Assert.True(Assert.IsType<Rejected>(await back.ResendAsync(refused, Token)) is { Duplicate: true, Kind: RejectionKind.Rules });
        if (hello.NextSeq > accepted.Seq)
        {
            Assert.True(await back.ResendAsync(accepted, Token) is Accepted { Duplicate: true } or Rejected { Duplicate: true });
            Assert.Equal(before, server.Lobby.LogOf(welcome.Code)!.Count);
        }
        else
        {
            // The server was already stopping when it was sent: it never ran.
            Assert.Equal(accepted.Seq, hello.NextSeq);
        }
    }

    // Seat tokens keep their rules across a restart, and only their hashes are on disk, in files only the owner can read.
    [Fact]
    public async Task TokensSurviveAsHashesOnly()
    {
        var server = await Start();
        var (one, two, welcome) = await Pair(server);
        var stale = two.SeatToken!;
        two.Abort();
        await one.WaitForAsync(c => c.IsPaused, Token);
        var again = await Connect(server, two.Mirror);
        await Rejoin(again, welcome.Code, stale);
        // A round trip, so the TokenSaved has arrived and the first token is no longer valid.
        await again.SubmitAsync(new ActivateModel(Seat.Two, new ModelId("zz9")), Token);
        // Seat One is sent a newer token it never confirms: both of its tokens stay valid.
        var older = one.SeatToken!;
        var unconfirmed = await Connect(server, saves: false);
        await Rejoin(unconfirmed, welcome.Code, older);

        var data = CrashImage();
        var text = string.Concat(Directory.EnumerateFiles(data, "*", SearchOption.AllDirectories).Select(File.ReadAllText));
        foreach (var token in new[] { stale, again.SeatToken!, older, unconfirmed.SeatToken! })
        {
            Assert.DoesNotContain(token, text, StringComparison.Ordinal);
        }
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Journal(Data, welcome.MatchId)));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(Path.Combine(Data, "matches", "live")));
        }

        var restarted = await Start(data);
        var forger = await Connect(restarted);
        Assert.Equal(ProtocolError.InvalidToken, CodeOf(await forger.RejoinAsync(welcome.Code, stale, Token)));
        Assert.Equal(ProtocolError.InvalidToken, CodeOf(await forger.RejoinAsync(welcome.Code, RecordFormat.Base64Url(new byte[32]), Token)));
        Assert.Equal(ProtocolError.MatchFull, CodeOf(await forger.JoinAsync(welcome.Code, Token)));
        Assert.Equal(Seat.Two, (await Rejoin(await Connect(restarted), welcome.Code, again.SeatToken!)).Seat);
        Assert.Equal(Seat.One, (await Rejoin(await Connect(restarted, saves: false), welcome.Code, older)).Seat);
        Assert.Equal(Seat.One, (await Rejoin(await Connect(restarted), welcome.Code, unconfirmed.SeatToken!)).Seat);
    }

    // A crash at any point of the last write: the unfinished line was never sent to anyone, so it is dropped, and the
    // match goes on (and survives another crash) from the step before it.
    [Fact]
    public async Task ACrashInTheMiddleOfAWriteLosesOnlyWhatNobodySaw()
    {
        var server = await Start();
        var (one, two, welcome) = await Pair(server, "melee");
        var playing = await PlayPast(30, one, two);
        await server.StopAsync();
        await playing;
        await Stop(server);
        var bytes = File.ReadAllBytes(Journal(Data, welcome.MatchId));
        var lastLine = Array.LastIndexOf(bytes, (byte)'\n', bytes.Length - 2) + 1;
        var damaged = (byte[])bytes.Clone();
        damaged.AsSpan(bytes.Length - 20, 19).Clear();
        var images = new List<byte[]> { damaged };
        images.AddRange(new[] { lastLine + 1, lastLine + 10, lastLine + 17, (lastLine + bytes.Length) / 2, bytes.Length - 1 }.Select(cut => bytes[..cut]));
        var expected = 0;
        foreach (var image in images.Prepend(bytes[..lastLine]))
        {
            var data = CrashImage();
            File.WriteAllBytes(Journal(data, welcome.MatchId), image);
            var restarted = await Start(data);
            Assert.Equal([welcome.MatchId], restarted.Recovery!.Restored);
            var log = restarted.Lobby.LogOf(welcome.Code)!;
            // The first image has no torn line: the others must come back to exactly the same point.
            expected = expected == 0 ? log.Count : expected;
            Assert.Equal(expected, log.Count);
            Assert.Equal(bytes[..lastLine], File.ReadAllBytes(Journal(data, welcome.MatchId)));

            // One more step, and another restart reads the whole file.
            var back = await Connect(restarted);
            await Rejoin(back, welcome.Code, one.SeatToken!);
            await Stop(restarted);
            Assert.True(new FileInfo(Journal(data, welcome.MatchId)).Length > lastLine);
            Assert.Equal([welcome.MatchId], (await Start(data)).Recovery!.Restored);
        }
    }

    public static TheoryData<string> Damages => ["middle", "missing line", "empty", "other rules", "other match", "link"];

    // A journal that cannot be trusted, or that an older build made under other rules, never comes back into play: it is
    // set aside, the match is recorded as Unrecorded, and the server starts.
    [Theory]
    [MemberData(nameof(Damages))]
    public async Task AJournalThatCannotBeUsedIsSetAside(string damage)
    {
        var server = await Start();
        var (_, _, welcome) = await Pair(server);
        Assert.True(await server.Records!.DrainAsync(TimeSpan.FromSeconds(30)));
        await WaitForSavedSeats(welcome.MatchId);
        var data = CrashImage();
        var path = Journal(data, welcome.MatchId);
        var lines = File.ReadAllLines(path);
        Assert.True(lines.Length > 3);
        string Signed(string json) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16] + " " + json;
        switch (damage)
        {
            case "middle":
                lines[1] = lines[1].Replace("MatchCreated", "MatchCreatex", StringComparison.Ordinal);
                break;
            case "missing line":
                lines = [lines[0], .. lines[2..]];
                break;
            case "empty":
                lines = [];
                break;
            case "other rules":
                lines[0] = Signed(lines[0][17..].Replace($"\"replayCompatibility\":{RecordFormat.ReplayCompatibility}", "\"replayCompatibility\":1", StringComparison.Ordinal));
                break;
            case "other match":
                lines[0] = Signed(lines[0][17..].Replace(welcome.MatchId, new string('a', 32), StringComparison.Ordinal));
                break;
        }
        if (damage == "link")
        {
            if (OperatingSystem.IsWindows())
            {
                return;
            }
            File.Move(path, path + ".real");
            File.CreateSymbolicLink(path, path + ".real");
        }
        else
        {
            File.WriteAllText(path, string.Concat(lines.Select(l => l + "\n")));
        }

        var restarted = await Start(data);
        Assert.Empty(restarted.Recovery!.Restored);
        Assert.Equal([welcome.MatchId], restarted.Recovery.BadJournals);
        Assert.Equal([welcome.MatchId], restarted.Recovery.Unrecorded);
        Assert.Equal(VerdictKind.Unrecorded, VerdictOf(restarted, welcome.MatchId).Kind);
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(path + ".bad"));
        var late = await Connect(restarted);
        Assert.Equal(ProtocolError.UnknownMatch, CodeOf(await late.RejoinAsync(welcome.Code, RecordFormat.Base64Url(new byte[32]), Token)));
        await Stop(restarted);
        // Nothing is left to settle at the next start.
        Assert.Empty((await Start(data)).Recovery!.BadJournals);
    }

    // A disk that stops taking writes never stops the match; but what is on disk would then be behind what the players
    // saw, so it is not restored.
    [Theory]
    [InlineData(WriteStep.Write)]
    [InlineData(WriteStep.Flush)]
    public async Task AFailedWriteGivesUpTheJournalNotTheMatch(WriteStep step)
    {
        var faults = new Faults { Permanent = true };
        var server = await Start(faults: faults);
        var (one, two, welcome) = await Pair(server);
        Assert.True(await server.Records!.DrainAsync(TimeSpan.FromSeconds(30)));
        faults.FailAt = step;
        var playing = await PlayPast(30, one, two);
        Assert.False(File.Exists(Journal(Data, welcome.MatchId)));
        faults.FailAt = null;
        var data = CrashImage();
        await playing;
        Assert.Equal(Phase.Ended, one.Mirror.State.Phase);

        Assert.Equal([welcome.MatchId], (await Start(data)).Recovery!.Unrecorded);
    }

    // The server stops after a match closed and before its record is written: the next start writes the real record.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AClosedMatchWhoseRecordWasNotWrittenIsRecordedAtTheNextStart(bool finished)
    {
        var faults = new Faults { Permanent = true };
        var server = await Start(faults: faults);
        var (one, two, welcome) = await Pair(server);
        Assert.True(await server.Records!.DrainAsync(TimeSpan.FromSeconds(30)));
        // Records are renamed into place; journal lines are not.
        faults.FailAt = WriteStep.Rename;
        if (finished)
        {
            await Task.WhenAll(PlayQuietly(one, 3), PlayQuietly(two, 4));
        }
        else
        {
            two.Abort();
            await one.WaitForAsync(c => c.IsPaused, Token);
            Time.Advance(Window);
            await one.WaitForAsync(c => c.Aborted is not null, Token);
        }
        Assert.True(await server.Records.DrainAsync(TimeSpan.FromSeconds(30)));
        await Stop(server);
        Assert.False(File.Exists(Record(Data, welcome.MatchId)));

        var restarted = await Start();
        Assert.Equal([welcome.MatchId], restarted.Recovery!.Completed);
        Assert.Empty(restarted.Recovery.Unrecorded);
        Assert.Equal(0, restarted.Lobby.MatchCount);
        var verdict = VerdictOf(restarted, welcome.MatchId);
        Assert.Equal(finished ? VerdictKind.Completed : VerdictKind.Aborted, verdict.Kind);
        Assert.Equal(one.Mirror.Hash, verdict.FinalHash);
        AssertNothingOpen(Data);
    }

    // Players who do not come back: the window starts again with the server, and then the match is aborted as usual.
    [Fact]
    public async Task ARestoredMatchNobodyReturnsToExpires()
    {
        var server = await Start();
        var (_, two, welcome) = await Pair(server);
        await Stop(server);
        Time.Advance(TimeSpan.FromHours(3));
        server = await Start();
        Assert.Equal(Time.GetUtcNow() + Window, server.Lobby.DeadlineOf(welcome.Code, Seat.One));
        await Rejoin(await Connect(server), welcome.Code, two.SeatToken!);
        Time.Advance(Window);
        await _clients[^1].WaitForAsync(c => c.Aborted is not null, Token);
        Assert.Equal((AbortReason.RejoinExpired, (Seat?)Seat.One), (_clients[^1].Aborted!.Reason, _clients[^1].Aborted!.Seat));
        Assert.True(await server.Records!.DrainAsync(TimeSpan.FromSeconds(30)));
        Assert.Equal(VerdictKind.Aborted, VerdictOf(server, welcome.MatchId).Kind);
        AssertNothingOpen(Data);
    }

    // The server's pause cap also holds for a restored match, whose count starts again with the server.
    [Fact]
    public async Task ARestoredMatchIsUnderThePauseCap()
    {
        var server = await Start(window: TimeSpan.FromMinutes(20));
        var (_, _, welcome) = await Pair(server);
        await Stop(server);
        server = await Start(window: TimeSpan.FromMinutes(20));
        Assert.Equal(Time.GetUtcNow() + Lobby.DefaultPauseBudget, server.Lobby.DeadlineOf(welcome.Code, Seat.One));
        Assert.Equal(Time.GetUtcNow() + Lobby.DefaultPauseBudget, server.Lobby.DeadlineOf(welcome.Code, Seat.Two));
    }

    // A roster match comes back with its own setup, map and names, though the rosters themselves are not kept.
    [Fact]
    public async Task ARosterMatchComesBackWithItsNames()
    {
        static string RosterFile(string name) => new WarbandRoster(name, "principality", null, 700, 0,
            [new RosterModel("lieutenant", null, ["bolt-action-rifle", "standard-armour"], [])]).ToJson();
        var server = await Start();
        var one = await Connect(server);
        var welcome = Assert.IsType<Welcome>(await one.CreateWithRosterAsync(RosterFile("Iron Line"), "fields-of-glory", Token));
        var two = await Connect(server);
        var joined = Assert.IsType<Welcome>(await two.JoinAsync(welcome.Code, RosterFile("Mud Saints"), Token));
        await Settle(server, welcome.Code, one, two);
        await Stop(server);

        server = await Start();
        var oneBack = await Connect(server);
        var back = await Rejoin(oneBack, welcome.Code, one.SeatToken!);
        Assert.Contains("Mud Saints", back.Warbands, StringComparison.Ordinal);
        Assert.Equal((joined.Warbands, joined.Scenario), (back.Warbands, back.Scenario));
        var twoBack = await Connect(server);
        await Rejoin(twoBack, welcome.Code, two.SeatToken!);
        await Task.WhenAll(PlayQuietly(oneBack, 1), PlayQuietly(twoBack, 2));
        Assert.True(await server.Records!.DrainAsync(TimeSpan.FromSeconds(30)));
        var verdict = VerdictOf(server, welcome.MatchId);
        Assert.Equal((VerdictKind.Completed, "fields-of-glory"), (verdict.Kind, verdict.Body!.Map));
    }

    // Stopped between seating the second player and starting the match: the next start starts it.
    [Fact]
    public async Task AMatchThatWasOnlyJustJoinedIsStartedAfterARestart()
    {
        var server = await Start();
        var (one, two, welcome) = await Pair(server);
        var data = CrashImage();
        var path = Journal(data, welcome.MatchId);
        File.WriteAllText(path, string.Concat(File.ReadAllLines(path).Take(2).Select(l => l + "\n")));
        File.Delete(Path.Combine(data, "matches", "open", welcome.MatchId + ".json"));

        var restarted = await Start(data);
        Assert.True(File.Exists(Path.Combine(data, "matches", "open", welcome.MatchId + ".json")));
        Assert.True(restarted.Lobby.LogOf(welcome.Code)!.Count > 1);
        var oneBack = await Connect(restarted);
        await Rejoin(oneBack, welcome.Code, one.SeatToken!);
        var twoBack = await Connect(restarted);
        await Rejoin(twoBack, welcome.Code, two.SeatToken!);
        await Task.WhenAll(PlayQuietly(oneBack, 1), PlayQuietly(twoBack, 2));
        Assert.Equal(Phase.Ended, oneBack.Mirror.State.Phase);
    }

    // Without a rejoin window nobody could come back, so nothing is kept and a stop aborts the match, as before.
    [Fact]
    public async Task WithoutARejoinWindowAStopAbortsTheMatch()
    {
        var server = await Start(window: TimeSpan.Zero);
        var (one, _, welcome) = await Pair(server);
        await server.StopAsync();
        await one.Completion.WaitAsync(Token);
        Assert.Equal(AbortReason.ServerShutdown, one.Aborted?.Reason);
        Assert.Equal(VerdictKind.Aborted, VerdictOf(server, welcome.MatchId).Kind);
        AssertNothingOpen(Data);
    }
}
