using Rules.Core;
using Rules.Core.State;
using Sim;

namespace Rules.Tests.Match;

// Whole matches between two simulated players, with every rule enforced by Rules.Core. The simulator's own checks
// (no dice on a rejection, an invariant after every event, replay of the log) run inside Runner; these tests
// require that every seeded match really ends.
public class SimulationTests
{
    private static readonly IReadOnlyList<Warband> Warbands = Content.Load(Content.DefaultPath());

    // Regression pins of this implementation's own behaviour under StateHash version 5, not an independent oracle.
    // Re-pinned for version 5 (Glorious Deeds, U96, 2026-10-26): every match is event-for-event the same as under
    // version 4 apart from the GloriousDeedCompleted events added, and only the Victory Points those deeds give changed.
    // Re-pinned 2026-12-08 for rules 1.1 (U127 to U134): the objective scoring of stage 3 (U134) changes the points of
    // nearly every match; seed 5 had already changed with the free-strike falls of stage 1 (U130).
    private static readonly Dictionary<int, string> PinnedFinalHashes = new()
    {
        [1] = "18c8d034078d404416464a7513b00563e6a8b06469e9db83871bd7c4046c2e42",
        [2] = "c12d93c774082a3e4a8eae060b03b3dda96f64d53dd86b59b4887f2f0a29af1e",
        [3] = "231684a56bab6cd00a9fe97ea00dac6f1d8960136bb5e65dd31dde6dc266cdaa",
        [4] = "ddde92371b6293c6861b9bf77e505f4f648074e97c2ae7c21e3821609ea3e0d5",
        [5] = "6bc4861c2fc101e76eb5ba6a2aca69a890b85c6f4a234fae3bdebed3a39d2019",
        [6] = "a7f20900be0f76dc2980051a414ab18c943e5235cdc0975534f24457e06ddae9",
        [7] = "e74d6a239768175fdebecaf2a581f6821265572deb081e022ea7fd6292d2f600",
        [8] = "b075714805f351ece8d334a867b66b7fb2e3341ea418a05ee1286143d392e9d5",
        [9] = "973276bce53a51e02916e6e1d411178ad431d2a27693db311c961623708ce34d",
        [10] = "fbc1666651b31434a48b4794f016f35042422eb4b5edf330097ca85fd86a661e",
        [11] = "cefa3527fa918487d42a31cb90b54ed8e2334b1152b5b001a2233cbb0d124120",
        [12] = "0b6029347b964e3a01c53d1081a7021a17c4ae8d86e35fa17c6f11285e98c098",
        [13] = "75af233888e31cbb7c89201fdcce10fe1697b38b6bf4e3bcbcaff0bc21de551a",
        [14] = "acc663dad1c2ec1500c85538eb277ae0d9cda920f552d3ee0c0a0448fa59b0d1",
        [15] = "556bc94f38d012b0231059b7c1b395f927ab0e8ed2cb5a9de1fd354ebadd38e1",
        [16] = "8efd14c6efe628628334ee64b979a92c2935956f94b97785556d1e6c0a976d82",
        [17] = "052520a06b856f1d16b2c726f31ce246da55abb211ee44a6b235adc3863c3e77",
        [18] = "54058e0235d5bd529e704adbab4ecabd3c064ed234ace7560a898c27ea767b20",
        [19] = "6461606ef2143596a89ee596c1080927ffa4fcb18ea67a0c463857991dc88b6e",
        [20] = "fd459264c6388a6e255009e01c9c4e36f20daf3345bb590bb743e3c516d8d1fe"
    };

    public static TheoryData<int> Seeds() => [.. Enumerable.Range(1, 20)];

    [Theory]
    [MemberData(nameof(Seeds))]
    [Trait("Rule", "Gate 1: a full simulated match reaches a terminal state")]
    public void EverySeededMatchReachesATerminalState(int seed)
    {
        var result = Runner.Run(seed, Warbands);

        Assert.True(result.Terminal, result.Describe());
        Assert.Equal("terminal", result.Status);
        Assert.NotNull(result.Outcome);
        Assert.True(result.Commands < Runner.DefaultMaxCommands);
        Assert.InRange(result.Turns, 1, ClaimNoMansLandTurns);
        Assert.Equal(PinnedFinalHashes[seed], result.FinalHash);
    }

    private const int ClaimNoMansLandTurns = 4;

    [Fact]
    [Trait("Rule", "Gate 1: a stalled or unfinished simulation is a failure")]
    public void AMatchThatHitsTheStepLimitIsAFailureNotAResult()
    {
        var result = Runner.Run(1, Warbands, maxCommands: 25);

        Assert.False(result.Terminal);
        Assert.StartsWith("step-limit", result.Status);
        Assert.Null(result.Outcome);
    }

    [Fact]
    [Trait("Rule", "Architecture: deterministic replay")]
    public void RunningASeedTwiceGivesTheSameMatchEventForEvent()
    {
        foreach (var seed in new[] { 1, 6, 13, 20 })
        {
            var first = Runner.Run(seed, Warbands);
            var second = Runner.Run(seed, Warbands);
            Assert.Equal(first.FinalHash, second.FinalHash);
            Assert.Equal(first.Log.Count, second.Log.Count);
            Assert.Equal(
                first.Log.Select(e => e.GetType().Name),
                second.Log.Select(e => e.GetType().Name));
        }
    }

    [Fact]
    [Trait("Rule", "Architecture: replaying any prefix of the log gives the state at that moment")]
    public void EveryPrefixOfALogReplaysToTheHashSeenWhileItWasPlayed()
    {
        var result = Runner.Run(7, Warbands);
        var state = MatchState.None;
        var seen = new List<string>();
        foreach (var e in result.Log)
        {
            state = Reducer.Apply(state, e);
            seen.Add(StateHash.Compute(state));
        }
        Assert.Equal(result.FinalHash, seen[^1]);
        for (var length = 1; length <= result.Log.Count; length += 7)
        {
            Assert.Equal(seen[length - 1], StateHash.Compute(Reducer.Replay(result.Log.Take(length))));
        }
    }

    [Fact]
    [Trait("Rule", "Architecture: the rules engine knows no warband content")]
    public void RenamingEveryWarbandAndModelChangesNothing()
    {
        var json = File.ReadAllText(Content.DefaultPath());
        var renamed = Content.Parse(
            json.Replace("Ash Company", "Group Nine").Replace("Lantern Guard", "Group Ten")
                .Replace("Sharpshooter", "Type A").Replace("Skirmisher", "Type B").Replace("Bulwark", "Type C").Replace("Banner Carrier", "Type D")
                .Replace("Marksman", "Type E").Replace("Runner", "Type F").Replace("Shieldbearer", "Type G").Replace("Lamp Keeper", "Type H"));
        Assert.Equal("Group Nine", renamed[0].Name);

        foreach (var seed in new[] { 2, 9, 17 })
        {
            var original = Runner.Run(seed, Warbands);
            var other = Runner.Run(seed, renamed);
            Assert.Equal(original.FinalHash, other.FinalHash);
            Assert.NotEqual(original.WarbandOne, other.WarbandOne);
        }
    }

    [Fact]
    [Trait("Rule", "Architecture: the rules engine knows no warband content")]
    public void RulesCoreSourceNamesNoWarbandOrModel()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Rules.Core"));
        Assert.True(Directory.Exists(root), root);
        var names = Warbands.SelectMany(w => new[] { w.Name }.Concat(w.Models.Select(m => m.Name))).ToList();
        Assert.NotEmpty(names);
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            foreach (var name in names)
            {
                Assert.DoesNotContain(name, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    [Trait("Rule", "Gate 1: coverage of match endings")]
    public void ManySeedsEndInEveryKindOfWayTheScenarioAllows()
    {
        var results = Enumerable.Range(1, 150).Select(s => Runner.Run(s, Warbands)).ToList();

        Assert.All(results, r => Assert.True(r.Terminal, r.Describe()));
        var reasons = results.Select(r => r.Outcome!.Reason).Distinct().ToList();
        Assert.Contains(OutcomeReason.VictoryPoints, reasons);
        Assert.Contains(OutcomeReason.OpponentFled, reasons);
        Assert.Contains(results, r => r.Outcome!.Winner is null);
        Assert.Contains(results, r => r.Rejections > 0);
        Assert.Contains(results, r => r.Hits > 0 && r.OutOfAction > 0);
    }
}
