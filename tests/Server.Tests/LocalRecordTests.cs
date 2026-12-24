using System.Security.Cryptography;
using System.Text;
using Match.Cli;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Server.Tests;

// The unsigned record of a match played in the page: it replays, it is never taken for a signed record, and what is
// wrong with a log is found by the same replay.
public class LocalRecordTests
{
    private static readonly Lazy<MatchRecordBody> Ranged = new(() => TestRecords.Completed("ranged", 1));
    private static readonly Lazy<MatchRecordBody> Stopped = new(() => TestRecords.Aborted("ranged", 2, 12));

    [Fact]
    public void AFinishedMatchReplaysAsCompletedAndSaysItIsUnsigned()
    {
        var bytes = LocalRecord.Make(Ranged.Value);
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Contains("\"signed\":false", text);
        Assert.DoesNotContain("\"signature\"", text);

        var replay = LocalRecord.Replay(bytes);
        Assert.Equal(LocalReplayKind.Completed, replay.Kind);
        Assert.StartsWith("Unsigned local record.", replay.Detail);
        Assert.Equal(Ranged.Value.Events[^1].Hash, replay.Body!.Events[^1].Hash);
    }

    // U236: moves of several legs were always in the records, so records from before the page offered them still replay.
    [Fact]
    public void ARecordWithMovesOfSeveralLegsReplays()
    {
        var played = TestRecords.Completed("ranged-towers", 3);
        Assert.Contains(played.Events, e => e.Event is ModelMoved { Path.Length: > 1 });
        Assert.Equal(LocalReplayKind.Completed, LocalRecord.Replay(LocalRecord.Make(played)).Kind);
    }

    [Fact]
    public void AMatchThatStoppedReplaysAsAbortedNotAsAFinish()
    {
        var replay = LocalRecord.Replay(LocalRecord.Make(Stopped.Value));
        Assert.Equal(LocalReplayKind.Aborted, replay.Kind);
        Assert.Contains("not a completed match", replay.Detail);
    }

    [Fact]
    public void TheSignedVerifierNeverAcceptsALocalRecord()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var verdict = RecordVerifier.Verify(LocalRecord.Make(Ranged.Value), [new TrustedKey(RecordKeys.KeyIdOf(key), key)]);
        Assert.False(verdict.IsCompletedMatch);
        Assert.NotEqual(VerdictKind.Completed, verdict.Kind);
    }

    [Fact]
    public void ASignedRecordIsNotALocalRecord()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.Equal(LocalReplayKind.Invalid, LocalRecord.Replay(RecordFormat.Sign(Ranged.Value, key)).Kind);
    }

    [Fact]
    public void AChangedHashAndAChangedEventAreFoundByTheReplay()
    {
        var events = Ranged.Value.Events.ToList();
        events[5] = events[5] with { Hash = new string('0', 64) };
        var changed = LocalRecord.Replay(LocalRecord.Make(TestRecords.With(Ranged.Value, events)));
        Assert.Equal(LocalReplayKind.Invalid, changed.Kind);
        Assert.Contains("stored hash", changed.Detail);

        var shortened = Ranged.Value.Events.Take(Ranged.Value.Events.Count - 3).ToList();
        Assert.Equal(LocalReplayKind.Invalid, LocalRecord.Replay(LocalRecord.Make(TestRecords.With(Ranged.Value, shortened))).Kind);
    }

    [Fact]
    public void RecordsFromOtherRulesCannotBeReplayedAndSaySo()
    {
        var other = Ranged.Value.Engine with { };
        var older = new RecordEngine(other.RulesVersion, other.StateHashVersion, other.ReplayCompatibility - 1, other.ProtocolVersion, other.Build);
        Assert.Equal(LocalReplayKind.Unverifiable, LocalRecord.Replay(LocalRecord.Make(TestRecords.With(Ranged.Value, engine: older))).Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"format\":\"trench-sim.local-record\",\"recordVersion\":1,\"signed\":true,\"body\":{}}")]
    [InlineData("{\"format\":\"trench-sim.local-record\",\"recordVersion\":1,\"signed\":false,\"body\":{}}")]
    [InlineData("{\"format\":\"trench-sim.local-record\",\"recordVersion\":1,\"signed\":false,\"signed\":false,\"body\":{}}")]
    [InlineData("{\"format\":\"trench-sim.local-record\",\"recordVersion\":2,\"signed\":false,\"body\":{}}")]
    public void GarbageIsInvalidAndNeverThrows(string text) =>
        Assert.Equal(LocalReplayKind.Invalid, LocalRecord.Replay(Encoding.UTF8.GetBytes(text)).Kind);

    [Fact]
    public async Task AMatchPlayedInThePageLeavesAMarkerThenAReplayableRecord()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var recorder = new LocalRecorder();
        var server = new InPageServer(outbox => new Lobby(Scenarios.All, () => new SeededDice(1), outbox, recorder: recorder));
        await using var one = ClientSession.Attach(server.Connect());
        var welcome = Assert.IsType<Welcome>(await one.CreateAsync("ranged", timeout.Token));
        await using var two = ClientSession.Attach(server.Connect());
        Assert.IsType<Welcome>(await two.JoinAsync(welcome.Code, timeout.Token));

        var started = Assert.Single(recorder.Take());
        Assert.Equal(LocalRecordItemKind.Started, started.Kind);
        Assert.Contains(welcome.Code, Encoding.UTF8.GetString(started.Bytes));

        await Task.WhenAll(BotPlayer.PlayAsync(one, 1, timeout.Token), BotPlayer.PlayAsync(two, 2, timeout.Token));

        var closed = Assert.Single(recorder.Take());
        Assert.Equal(LocalRecordItemKind.Closed, closed.Kind);
        Assert.Equal(started.MatchId, closed.MatchId);
        var replay = LocalRecord.Replay(closed.Bytes);
        Assert.Equal(LocalReplayKind.Completed, replay.Kind);
        Assert.Equal(Phase.Ended, one.Mirror.State.Phase);
        Assert.Equal(one.Mirror.Hash, replay.Body!.Events[^1].Hash);
        Assert.Empty(recorder.Take());
    }
}
