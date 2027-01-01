using System.Security.Cryptography;
using System.Text;
using Match.Protocol;
using Rules.Core.State;
using Sim;

namespace Server.Tests;

// Records of finished matches on the later scenarios and on a random battlefield: they verify, and an altered
// record is refused. The older ranged and melee records are already covered by RecordTests.
public class FinishedRecordTests
{
    private static readonly ECDsa Key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static readonly TrustedKey[] Trusted = [new(RecordKeys.KeyIdOf(Key), Key)];

    private static RecordVerdict Check(MatchRecordBody body) => RecordVerifier.Verify(RecordFormat.Sign(body, Key), Trusted);

    public static TheoryData<string> LaterScenarios =>
    [
        "melee-trench-warfare",
        "melee-fields-of-glory",
        "melee-great-war",
        "melee-high-ground",
        "melee-supply-raid",
        "melee-relic-hunt",
        "melee-dragon-hunt",
        "melee-armoured-train",
        "melee-from-below",
        "melee-hunt-for-heroes",
        "melee-dont-breathe",
    ];

    [Theory]
    [MemberData(nameof(LaterScenarios))]
    public void AFinishedMatchOnALaterScenarioVerifies(string scenario)
    {
        var body = TestRecords.Completed(scenario, 4);
        var verdict = Check(body);
        Assert.Equal(VerdictKind.Completed, verdict.Kind);
        Assert.True(verdict.IsCompletedMatch);
        Assert.Equal(body.Events[^1].Hash, verdict.FinalHash);
        Assert.Equal(scenario, body.Scenario);
    }

    [Theory]
    [MemberData(nameof(LaterScenarios))]
    public void AnAlteredRecordOfALaterScenarioIsRefused(string scenario)
    {
        var body = TestRecords.Completed(scenario, 4);
        Assert.Equal(VerdictKind.Completed, Check(body).Kind);

        var events = body.Events.ToList();
        events[^1] = events[^1] with { Hash = new string('a', 64) };
        var hashed = Check(TestRecords.With(body, events));
        Assert.Equal(VerdictKind.Invalid, hashed.Kind);
        Assert.Equal(VerdictReason.HashMismatch, hashed.Reason);

        var other = body.Result.Winner == Seat.One ? Seat.Two : Seat.One;
        var winner = Check(TestRecords.With(body, result: body.Result with { Winner = other }));
        Assert.Equal(VerdictKind.Invalid, winner.Kind);
        Assert.Equal(VerdictReason.ResultMismatch, winner.Reason);

        var cut = body.Events.Take(body.Events.Count - 1).ToList();
        var unfinished = Check(TestRecords.With(body, cut, TestRecords.ResultFor(body.Result, cut)));
        Assert.Equal(VerdictKind.Invalid, unfinished.Kind);
        Assert.Equal(VerdictReason.NotCompleted, unfinished.Reason);

        var file = RecordFormat.Sign(body, Key);
        var text = Encoding.UTF8.GetString(file);
        var at = text.IndexOf("\"body\":", StringComparison.Ordinal) + 12;
        var copy = (byte[])file.Clone();
        copy[at] = copy[at] == (byte)'1' ? (byte)'2' : (byte)'1';
        var signed = RecordVerifier.Verify(copy, Trusted);
        Assert.NotEqual(VerdictKind.Completed, signed.Kind);
        Assert.True(signed.Reason is VerdictReason.BadSignature or VerdictReason.Malformed, signed.Reason.ToString());
    }

    [Fact]
    public void AFinishedMatchOnARandomBattlefieldVerifiesAndAChangedMapIsRefused()
    {
        var id = MapGenerator.IdOf("claim-no-mans-land", 48213);
        var recorder = new CapturingRecorder();
        var harness = new Harness(recorder: recorder);
        var one = harness.Connect();
        one.Send(new CreateMatch("melee") { Map = id });
        var two = harness.Connect();
        two.Send(new JoinMatch(one.Welcome!.Code));
        Play.ToEnd(one, two, 1);
        var body = Assert.Single(recorder.Closed);
        Assert.Equal(id, body.Map);

        var verdict = Check(body);
        Assert.Equal(VerdictKind.Completed, verdict.Kind);
        Assert.True(verdict.IsCompletedMatch);

        var forged = body with { MapHash = RecordFormat.MapHash(MapGenerator.FromId(MapGenerator.IdOf("claim-no-mans-land", 1))!.ToScenario()) };
        var refused = Check(forged);
        Assert.Equal(VerdictKind.Invalid, refused.Kind);
        Assert.Equal(VerdictReason.BadSetup, refused.Reason);

        var events = body.Events.ToList();
        events[^1] = events[^1] with { Hash = new string('b', 64) };
        var hashed = Check(TestRecords.With(body, events));
        Assert.Equal(VerdictKind.Invalid, hashed.Kind);
        Assert.Equal(VerdictReason.HashMismatch, hashed.Reason);
    }
}
