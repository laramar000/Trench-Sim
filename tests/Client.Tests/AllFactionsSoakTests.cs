using Client.Core;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// A wide pass over every faction list: each unit entry (in every variant) is made legal with the first kit that does
// it, alone and with each of its upgrades, turned into the engine's profile by MatchReadiness, and played by the bot in
// matches between every pair of factions. The Runner checks the rules, invariants and replay of every match.
public class AllFactionsSoakTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static Dictionary<string, List<ModelProfile>> PlayableProfiles(out List<string> unplayed)
    {
        var byFaction = new Dictionary<string, List<ModelProfile>>();
        unplayed = [];
        var builder = RosterBuilder.Shipped();
        foreach (var faction in RosterBuilder.ShippedFactions)
        {
            builder.ChooseFaction(faction);
            var profiles = byFaction[faction] = [];
            foreach (var variant in builder.Variants)
            {
                builder.ChooseVariant(variant?.Id);
                foreach (var entry in builder.Entries)
                {
                    var found = false;
                    var upgrades = UpgradesOf(builder, entry.Id);
                    foreach (var kit in Kits(builder, entry.Id))
                    {
                        // Alone and with each upgrade (an Alchemist plays only with its element chosen).
                        var played = new string?[] { null }.Concat(upgrades).Select(u => Try(builder, entry.Id, kit, u)).OfType<ModelProfile>().ToList();
                        if (played.Count > 0)
                        {
                            profiles.AddRange(played);
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        unplayed.Add($"{faction}/{variant?.Id ?? "-"}/{entry.Id}");
                    }
                }
            }
        }
        return byFaction;
    }

    private static List<string[]> Kits(RosterBuilder builder, string entry)
    {
        var index = builder.Add(entry);
        builder.Select(index);
        var choices = builder.KitChoices.Select(k => k.Id).ToList();
        builder.Remove(index);
        return [[], .. choices.Select(c => new[] { c }), .. choices.SelectMany(a => choices.Where(b => string.CompareOrdinal(a, b) < 0).Select(b => new[] { a, b })).Take(40)];
    }

    private static List<string> UpgradesOf(RosterBuilder builder, string entry)
    {
        var index = builder.Add(entry);
        builder.Select(index);
        var upgrades = builder.Upgrades.Select(u => u.Id).ToList();
        builder.Remove(index);
        return upgrades;
    }

    private static ModelProfile? Try(RosterBuilder builder, string entry, string[] kit, string? upgrade)
    {
        var index = builder.Add(entry);
        builder.Select(index);
        try
        {
            foreach (var k in kit)
            {
                builder.AddKit(k);
            }
            if (upgrade is not null)
            {
                builder.ToggleUpgrade(upgrade);
            }
            var ready = builder.MatchCheck();
            // A lone model may break the list's own limits (a leader or a minimum to field); only its own refusals count.
            if (ready.Refused.Count > 0 || ready.Models.Count != 1)
            {
                return null;
            }
            var warband = Content.Parse(ready.ToContentJson("w", "W")).Single();
            return warband.Models.Count == 1 ? warband.Models[0].Profile : null;
        }
        finally
        {
            builder.Remove(index);
        }
    }

    [Fact]
    public void EveryFactionsUnitsPlayInBotMatches()
    {
        var byFaction = PlayableProfiles(out var unplayed);
        Assert.All(RosterBuilder.ShippedFactions, f => Assert.True(byFaction[f].Count >= 5, $"{f}: only {byFaction[f].Count} playable profiles"));
        var template = Content.Load(Content.MeleePath());
        var failures = new List<string>();
        var matches = 0;
        foreach (var one in RosterBuilder.ShippedFactions)
        {
            foreach (var two in RosterBuilder.ShippedFactions)
            {
                for (var seed = 1; seed <= 3; seed++)
                {
                    var warbands = template.Select((w, wi) =>
                    {
                        var pool = byFaction[wi == 0 ? one : two];
                        return w with { Models = [.. w.Models.Select((m, i) => m with { Profile = pool[(i * 7 + seed * 3 + wi) % pool.Count] })] };
                    }).ToList();
                    var result = Runner.Run(seed, warbands);
                    matches++;
                    if (!result.Terminal)
                    {
                        failures.Add($"{one} v {two} seed {seed}: {result.Describe()}");
                    }
                }
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.Equal(108, matches);
        // Every unit of every faction plays (U170: oval bases too, as round bases of the same area).
        Assert.Empty(unplayed);
    }
    // U171: the same rosters on the Great War map, one match per pair of factions: each ends, no Morale Check is taken,
    // and each warband's Victory Points are exactly what the enemy models it took Out of Action cost.
    [Fact]
    public void EveryFactionPlaysGreatWarAndScoresWhatItTookOut()
    {
        var byFaction = PlayableProfiles(out _);
        var template = Content.Load(Content.MeleePath());
        var map = MapFiles.Load(Path.Combine(MapFiles.FolderNextTo(Content.MeleePath()), ScenarioSetups.GreatWarMap + ".json"));
        var failures = new List<string>();
        var scored = 0;
        foreach (var one in RosterBuilder.ShippedFactions)
        {
            foreach (var two in RosterBuilder.ShippedFactions)
            {
                var warbands = template.Select((w, wi) =>
                {
                    var pool = byFaction[wi == 0 ? one : two];
                    return w with { Models = [.. w.Models.Select((m, i) => m with { Profile = pool[(i * 5 + wi) % pool.Count] })] };
                }).ToList();
                MatchSetup? setup = null;
                var result = Runner.Run(1, warbands, setupOf: models => setup = Rules.Core.Scenarios.GreatWar.Definition.Setup(map.ToScenario(), map.ArchetypeKind, models));
                if (!result.Terminal)
                {
                    failures.Add($"{one} v {two}: {result.Describe()}");
                    continue;
                }
                Assert.DoesNotContain(result.Log, e => e is Rules.Core.Events.MoraleCheckRolled);
                var state = MatchState.None;
                foreach (var e in result.Log)
                {
                    state = Rules.Core.Reducer.Apply(state, e);
                }
                foreach (var seat in new[] { Seat.One, Seat.Two })
                {
                    var owed = state.Models.Where(m => m.Seat == seat.Opponent() && m.Status == ModelStatus.OutOfAction)
                        .Sum(m => Rules.Core.Scenarios.GreatWar.PointsFor(setup!.ProfileOf(m.Id)));
                    Assert.Equal(owed, state.SeatFor(seat).VictoryPoints);
                    scored += owed;
                }
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.True(scored > 0);
    }

    // The same rosters on random battlefields: every scenario's, with different factions, seeds and big bases among them.
    [Fact]
    public void EveryFactionPlaysOnRandomBattlefields()
    {
        const int Each = 3;
        var byFaction = PlayableProfiles(out _);
        var template = Content.Load(Content.MeleePath());
        var factions = RosterBuilder.ShippedFactions;
        var failures = new List<string>();
        for (var n = 0; n < MapBattlefields.Kinds.Length * Each; n++)
        {
            var map = MapGenerator.Generate(MapBattlefields.Kinds[n % MapBattlefields.Kinds.Length], 500 + n);
            var pair = new[] { factions[n % factions.Count], factions[(n + 1 + n / factions.Count) % factions.Count] };
            var warbands = template.Select((w, wi) =>
            {
                var pool = byFaction[pair[wi]];
                return w with { Models = [.. w.Models.Select((m, i) => m with { Profile = pool[(i * 7 + n * 3 + wi) % pool.Count] })] };
            }).ToList();
            var result = Runner.Run(n, warbands, setupOf: models => ScenarioSetups.DefinitionFor(map)!.Setup(map.ToScenario(), map.ArchetypeKind, models));
            if (!result.Terminal)
            {
                failures.Add($"{map.Id} {pair[0]} v {pair[1]}: {result.Describe()}");
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    // The computer player with real rosters against the plain bot, on Great War and random battlefields in turn. Each pairing is
    // played twice with the warbands changed over, so a stronger faction helps neither. Every match ends, and it wins clearly.
    [Fact]
    public void TheComputerPlaysEveryFaction()
    {
        var byFaction = PlayableProfiles(out _);
        var template = Content.Load(Content.MeleePath());
        var great = MapFiles.Load(Path.Combine(MapFiles.FolderNextTo(Content.MeleePath()), ScenarioSetups.GreatWarMap + ".json"));
        var factions = RosterBuilder.ShippedFactions;
        var scores = new Duel.Score[18];
        Parallel.For(0, scores.Length, n =>
        {
            var map = n % 3 == 0 ? great : MapGenerator.Generate(MapBattlefields.Kinds[n % MapBattlefields.Kinds.Length], 900 + n);
            var pair = new[] { factions[n % factions.Count], factions[(n + 1 + n / factions.Count) % factions.Count] };
            var warbands = template.Select((w, wi) =>
            {
                var pool = byFaction[pair[wi]];
                return w with { Models = [.. w.Models.Select((m, i) => m with { Profile = pool[(i * 5 + n + wi) % pool.Count] })] };
            }).ToList();
            // The Runner seats the real models.
            var setup = ScenarioSetups.DefinitionFor(map)!.Setup(map.ToScenario(), map.ArchetypeKind, warbands.Select((w, wi) => new SetupModel(new ModelId($"m{wi}"), (Seat)wi, w.Models[0].Profile)));
            scores[n] = Duel.Play($"{map.Id} {pair[0]} v {pair[1]}", setup, warbands, 2, 2 * (n % 2));
        });
        foreach (var score in scores)
        {
            output.WriteLine(score.ToString());
        }
        Assert.Empty(scores.SelectMany(s => s.Unfinished));
        int won = scores.Sum(s => s.Won), lost = scores.Sum(s => s.Lost);
        Assert.True(won >= 2 * lost, $"won {won}, lost {lost}");
    }
}
