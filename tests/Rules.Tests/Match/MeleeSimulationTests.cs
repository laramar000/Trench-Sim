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
    // Re-pinned again for stage 5: the setup now names rules version 1.1, which is part of every state hash.
    // Re-pinned again for the openings rule (U136): bases pass openings half their width, so routes and matches change.
    private static readonly Dictionary<int, string> PinnedFinalHashes = new()
    {
        [1] = "50c9e45ef5ec33cdca4b580ecd19a3b93e26bbaebbeb2bb88077abbc9e5e66e6",
        [2] = "b3dee0cda444f62d5890aa67bcdcd1e41458be381685010c891cc78beacc94a6",
        [3] = "e0924b1342a76411f27baa3b928131ba57827bbacb419b6cfc0a31b11807096c",
        [4] = "e4448e2beacabe56f415322fba36bf62f377ac8ce6d617f5a72ba6e599812b4f",
        [5] = "fe1bca32b5a0da0864be2fc2916a795725b63b8e052b11e8d002ce60d746dbb8",
        [6] = "3654900091ab9f58b08de0326c5f2db51334964a53c636211dd9915420082b62",
        [7] = "fe092a8e1c358d6e68c7909fb23554c6627c3590a8c58388baa51b19c75ec8ba",
        [8] = "8d2695579a815b162ecaab81e1847235e00b296121039a9d5a72c949d914f486",
        [9] = "7fd1074e993c891dfa9c131e0c9eceed05f1b40e1e05511fc7239d9dbe12e989",
        [10] = "f20f34e9493afb0559e07f90abe2eed1c2a2348843ad5845121a10c9be172a18",
        [11] = "bbef9e02773e83492ba406d5e321e78e6efbc74809e06f9873ed1a6119e1d189",
        [12] = "7e9e15c5912c8bfb737fe6601d86e31e21c7b6b8379efe5bae941452d13d24b5",
        [13] = "73c42e26cc076c6bf1fa530dae945b67e19b89fed96ae69b015a68eaddaa26df",
        [14] = "202799f3c72809a64dcdbbafb79953ea0eeaf175333b143740935b9e63533c08",
        [15] = "8464c312a6bb5b5c49bb9145f6ad7d28ddab6a454388992c6a9e82593bd680bc",
        [16] = "4b6410c6c823b9fbe32b521bfc768dc89016c17bd277b5851178941a838114a3",
        [17] = "ad5d2796c28ece121577f1eeb10fb28f3ad52b011c3a7b077ff9902f69ef0b36",
        [18] = "20921f5b171d7ddf97fab430591773c3a43bb99ad89cb58382bc09a00bafb39d",
        [19] = "8a77de1a230573c87971a67af52eddb9df1518b33719daa13b2950029841c474",
        [20] = "f01da91038d8a94dcf299e9981cfb658b2fee28b2f23baebda7437de2772398f",
        [21] = "05ec625183a8726503e8ac67a89b1367aa1589d415178faeb7f3ee936087d01f",
        [22] = "dc6a572f17c18ebb7ce4645a0dce22146594e8ecc1c3c5c2addfd2f3ca1ccfa4",
        [23] = "be691d36a4b0d94aaae3b177c218bba577d6a0836c1df723027ff76e13473ae9",
        [24] = "47ad1f08d680fbf4518d987e30bd64e4e93e11ba255886375e552b23491b3573",
        [25] = "ee5b94025cba181e88625ca581b44405e07ae496c9ffb1ada79278ae85123c9d",
        [26] = "32c08e9765ffdcfe5bea150b7ed0c1ec185ee74a223c7b2c76d8b51178bd8aa3",
        [27] = "4142213ac9fea49caabf2eec00405764dac5214099284866acd0ef3513d1062b",
        [28] = "f2d73eeae608a10348da2b4dacf65e278061b8a2e68874043a262cc729266aaa",
        [29] = "7edbb516f2ea4843e49cd0d45f9392a35a252bebae0baa95b7c790bc3c23d83e",
        [30] = "51f7d0a08958529c63d0ed0991a26fe2dd239a868a55be7d6bb01b029cdda836"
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
