using Rules.Core;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Rules.Tests.Match;

// Whole matches between two simulated players whose warbands have Melee Weapons, so that the bots charge, fight,
// retreat and shoot into melee. Runner enforces the same checks as for Slice A (no dice on a rejection, an invariant
// after every command, replay of the log); these tests require every match to end and every action to occur.
public class MeleeSimulationTests
{
    private static readonly IReadOnlyList<Warband> Warbands = Content.Load(Content.MeleePath());

    // Regression pins of this implementation's own behaviour under StateHash version 5, not an independent oracle.
    // Re-pinned for version 5 (Glorious Deeds, U96, 2026-10-26): every match is event-for-event the same as under
    // version 4 apart from the GloriousDeedCompleted events added, and only the Victory Points those deeds give changed.
    // Seeds 1, 5, 15 and 23 re-pinned 2026-11-03 (U124): a charge may now carry on to a second enemy (its player is asked),
    // and Suicidal Bravery is a Scenario I deed.
    // Re-pinned 2026-12-08 for rules 1.1 (U127 to U134): the objective scoring of stage 3 (U134) changes the points of
    // nearly every match; seed 5 had already changed with the free-strike falls of stage 1 (U130).
    private static readonly Dictionary<int, string> PinnedFinalHashes = new()
    {
        [1] = "0f7b77867bab9938f66ec903072c5d5a8a227544aaf9aac456293007673b9fd6",
        [2] = "7ba383ede02a194759b8a34c9e8d0190561374fda4a35b64f917dd4ebb5dd76e",
        [3] = "47b4ebddc58c3fe3aa69b652b5463625e04e8c9d2493aff6bd084441e4372541",
        [4] = "cdb5668b5a9f7e9bcad509a54c7b9af777d61fe499394aacec34d17f07aab541",
        [5] = "2273a6ed42d699c433360cb6037322202de4a6503e94502a949ca72865c8fb3d",
        [6] = "f126ea7fa72e5f1732e45be25d23b13255581bef88e4da711363c324ff3052fe",
        [7] = "45593c7fb4e90ea1977c45b1eebd65f17c463d477968f408c0e1f480b4db87f1",
        [8] = "3e13435a1943986ad56d3b46388f8ec0367a8df542a0d01242d74236eeab64c7",
        [9] = "627ac29fc93d0cfff41525b1cf3fb55882ecd2c41ce2a8bb6f831a20a9e5b5c4",
        [10] = "d9abc9939c04ad5a344920c8786b06efdc2dc743e016dd40204d480089f373ff",
        [11] = "1b9d2d425c779121caf87b65d863436b65fea08bf20b24f62e8775efbc860024",
        [12] = "dd20c8373a6c5d33fc0110d7c440b48503af7745243f9a6e2b5382f8d22e6e6a",
        [13] = "d3e10c0ed979399f8e43e6e36a2c6ee96d54cf59f0ea9dd80bb0d9e4a9742823",
        [14] = "64688905d90614c3e501481a6e59ee4b6abdea816ba1e34d78b405a5e45d262c",
        [15] = "1f96438c35d93252bb2aebc95585edb79fd90ec5ae95d9f2199ab27706075f51",
        [16] = "6e82344ccb852b4167dc197249eafc03f813e3d62cb31b458ce1ba5d19bb076b",
        [17] = "429a35dcc63e672a0b722e03b77db4da08e468ea28c0c7c52ce44cf347430121",
        [18] = "13b0ae39b50fb6fd33cd3f291ed598a971e71e4fdd6d40b3ee814b4f67e9325b",
        [19] = "22bb241590571d76e9215d3d90d6e5a548d9c64c50bfa135fddb9e0866b99e93",
        [20] = "875af7ae75cfe36be02d99ede3de86aaba4c5667af6b9724f42cf7de7b04d589",
        [21] = "1fd23ea6c2f3f2254835607e0cf9060bd45d3b77d7019de84ce70ada5d818117",
        [22] = "6f7a2512d863b2f4c81240b49c7f9a0a73b34041c00aaa9e95c93e55a8dc11f7",
        [23] = "a9f6b48e483edc8a730ebbca63479f8bdcb1cddaa090039b989ebe059f14592c",
        [24] = "73f8e288f6753df968e3bcd8e12d5116cd850e6eb7fac8e8ed6197c23f314938",
        [25] = "34c7993d97c180c58608fe9fe37490f23d8754671e5db774ef8de90be16374e5",
        [26] = "19be8087888a80352bccaf74a0810cf794d176e34e92b3db914109c99eab8c45",
        [27] = "6e6e0df13875351868010ee61526aeb1720bbd580c9c2372133a5f9799ac7e1b",
        [28] = "9a74cf45950dcab9cc0623e0890e3078b9eabd43c10cc33cc91b7a318a618208",
        [29] = "5d9641144bf5c6d033874e414f61c50e6311c5c819a69821535dc2b3654d335d",
        [30] = "3089aabd0824b60a9993e70821d985c6e9ec1f087e99f230f167d3d4d6c4cdb3"
    };

    public static TheoryData<int> Seeds() => [.. Enumerable.Range(1, 30)];

    [Theory]
    [MemberData(nameof(Seeds))]
    [Trait("Rule", "Gate 1: a full simulated melee match reaches a terminal state")]
    public void EverySeededMeleeMatchReachesATerminalState(int seed)
    {
        var result = Runner.Run(seed, Warbands);

        Assert.True(result.Terminal, result.Describe());
        Assert.NotNull(result.Outcome);
        Assert.True(result.Commands < Runner.DefaultMaxCommands);
        Assert.Equal(PinnedFinalHashes[seed], result.FinalHash);
    }

    [Fact]
    [Trait("Rule", "Gate 1: the simulated players really use Charge, Retreat, Fight and shooting into melee")]
    public void ManySeedsExerciseEveryNewAction()
    {
        var results = Enumerable.Range(1, 150).Select(s => Runner.Run(s, Warbands)).ToList();

        Assert.All(results, r => Assert.True(r.Terminal, r.Describe()));
        Assert.Contains(results, r => r.Melee.Charges > 0);
        Assert.Contains(results, r => r.Melee.ChargesReached > 0);
        Assert.Contains(results, r => r.Melee.Charges > r.Melee.ChargesReached);   // a failed charge
        Assert.Contains(results, r => r.Melee.Fights > 0);
        Assert.Contains(results, r => r.Melee.FightHits > 0);
        Assert.Contains(results, r => r.Melee.Retreats > 0);
        Assert.Contains(results, r => r.Melee.FreeFights > 0);
        Assert.Contains(results, r => r.Melee.ShotsIntoMelee > 0);
        Assert.Contains(results, r => r.Melee.FriendlyTargets > 0);
        Assert.Contains(results, r => r.Melee.TakenDown > 0);
        Assert.Contains(results, r => r.Log.OfType<MarkersSpent>().Any(m => m.Purpose == MarkerSpendPurpose.RaiseInjuryRoll && m.Count > 0));
        Assert.Contains(results, r => r.Log.OfType<InjuryRolled>().Any(i => i.Injury.Outcome == Rules.Core.Dice.InjuryOutcome.OutOfAction));
        var reasons = results.Select(r => r.Outcome!.Reason).Distinct().ToList();
        Assert.Contains(OutcomeReason.VictoryPoints, reasons);
    }

    [Fact]
    [Trait("Rule", "Charge Moves p. 37: the simulated players take routes round terrain, and every such charge replays")]
    public void ManySeedsIncludeChargesThatGoRoundTerrain()
    {
        var results = Enumerable.Range(1, 150).Select(s => Runner.Run(s, Warbands)).ToList();

        var routed = results.SelectMany(r => r.Log.OfType<ChargeMoved>()).Where(c => c.Path.Length > 2).ToList();
        Assert.True(routed.Count >= 10, $"only {routed.Count} charges went round something");
        Assert.Contains(routed, c => c.Reached);
        Assert.Contains(routed, c => !c.Reached);
        Assert.All(routed, c => Assert.True(c.Path.Length <= Rules.Core.Geometry.Charging.MaxLegs));
        // Runner replays every log and compares hashes, so a routed charge the reducer did not agree with would have failed.
        Assert.All(results, r => Assert.True(r.Terminal, r.Describe()));
    }

    [Fact]
    [Trait("Rule", "Architecture: deterministic replay")]
    public void RunningAMeleeSeedTwiceGivesTheSameMatchEventForEvent()
    {
        foreach (var seed in new[] { 1, 7, 15 })
        {
            var first = Runner.Run(seed, Warbands);
            var second = Runner.Run(seed, Warbands);
            Assert.Equal(first.FinalHash, second.FinalHash);
            Assert.Equal(first.Log.Select(e => e.GetType().Name), second.Log.Select(e => e.GetType().Name));
        }
    }

    [Fact]
    [Trait("Rule", "Architecture: replaying any prefix of the log gives the state at that moment")]
    public void EveryPrefixOfAMeleeLogReplaysToTheHashSeenWhileItWasPlayed()
    {
        var result = Runner.Run(10, Warbands);
        Assert.True(result.Melee.Charges > 0 && result.Melee.Retreats > 0 && result.Melee.FreeFights > 0 && result.Melee.ShotsIntoMelee > 0 && result.Melee.TakenDown > 0);

        var state = MatchState.None;
        var seen = new List<string>();
        foreach (var e in result.Log)
        {
            state = Reducer.Apply(state, e);
            seen.Add(StateHash.Compute(state));
        }
        Assert.Equal(result.FinalHash, seen[^1]);
        for (var length = 1; length <= result.Log.Count; length++)
        {
            Assert.Equal(seen[length - 1], StateHash.Compute(Reducer.Replay(result.Log.Take(length))));
        }
    }

    [Fact]
    [Trait("Rule", "Gate 1: a stalled or unfinished melee simulation is a failure")]
    public void AMeleeMatchThatHitsTheStepLimitIsAFailure()
    {
        var result = Runner.Run(1, Warbands, maxCommands: 40);
        Assert.False(result.Terminal);
        Assert.StartsWith("step-limit", result.Status);
    }

    [Fact]
    [Trait("Rule", "Slice A is unchanged: warbands without Melee Weapons never charge, fight or retreat")]
    public void RangedOnlyWarbandsStillPlayExactlyAsInSliceA()
    {
        var ranged = Content.Load(Content.DefaultPath());
        foreach (var seed in Enumerable.Range(1, 40))
        {
            var result = Runner.Run(seed, ranged);
            Assert.True(result.Terminal, result.Describe());
            Assert.Equal(0, result.Melee.Total);
            Assert.DoesNotContain(result.Log, e => e is ChargeDeclared or RetreatDeclared or MeleeAttackDeclared or ShootingTargetRolled);
        }
    }

    [Fact]
    [Trait("Rule", "Architecture: the rules engine knows no warband content")]
    public void RulesCoreSourceNamesNoMeleeWarbandOrModel()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Rules.Core"));
        var names = Warbands.SelectMany(w => new[] { w.Name }.Concat(w.Models.Select(m => m.Name))).ToList();
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            foreach (var name in names)
            {
                Assert.DoesNotContain(name, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
