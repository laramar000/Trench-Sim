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
    // Re-pinned again for stage 5: the setup now names rules version 1.1, which is part of every state hash.
    // Re-pinned again for the openings rule (U136): bases pass openings half their width, so routes and matches change.
    private static readonly Dictionary<int, string> PinnedFinalHashes = new()
    {
        [1] = "56027ae29ecdbe177d4a599c3df8bb35e81e30cd59af5f7637eb38c7d13ac218",
        [2] = "b9bd08062012289fd7357440b8c7afd5945c78ac7791ba80220ed692acdd1879",
        [3] = "b11ae4f8bb50465cf5cb0a049dfd50f6f6301b883127e6265f24c43a071b0ca6",
        [4] = "4ca18e7f5ef0bc66c4f3070b65b9bce44a0b7bfc705aa69b6efc8ba549f5c3e0",
        [5] = "be7e4e57c8b80efd198191597b84221456c4bd5e6f7832bebf10a4b208c92fa3",
        [6] = "f119454cc37fd4e0a97f973848ee63599d213f341024e595039f3bb1125eef24",
        [7] = "86ba6453302154547f51dff68a402f62775dde5e3d81d1ce11bf09aefaa08594",
        [8] = "44bb552190ecd05ebcf6be4a5889b68bcf5cbc42ae1decbde9bcdc44c8370590",
        [9] = "439caf0f6686fc62354d91b4b04bff7677add6ee9b7262018e0c1fc8909922da",
        [10] = "a171cbcd678d50f0f14881ecb81578515f11f4cc53c235bafa92e631c956a7c3",
        [11] = "44cc464a30679bb0790fbc8729d719662fb4ddfe3c48256485b201accd8aa458",
        [12] = "2da674e4321fbae7597c554343f43ec28fe330e3147e9cecfe56ee7ff71f9d6d",
        [13] = "3889fed2b2f42b3454ec6a73bc1ab554fc1de58ba180d7c9d7f32ec22238ab9b",
        [14] = "2472ac24f0cb540de48cac85d68624a8867aa848a5aedfe8a05b3312b2b5b063",
        [15] = "4b951512b658f6d38247ec67cdca3cbc3f0af34c690e18593d69162ef8a1bf47",
        [16] = "94ff18873df6e2ce81573a84397f4e2eef2e8f61364dbb4e9ad58ac5390d4670",
        [17] = "fc2ba9e20e23b6931b92d169231bcfa8205d282dcb00a21a45220fa52c11f9ac",
        [18] = "c9c8fe626aa52dfb353eb013395145e645102eae373dc738db80d6514adbe013",
        [19] = "cf47ad2cf1feff4536858c415bd0b50cc8d81203f971e01116dd21de00466ba1",
        [20] = "4907c7bb4065117313e956033b2993d015b1a530f9d45cde26a5a38798322ac9"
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
