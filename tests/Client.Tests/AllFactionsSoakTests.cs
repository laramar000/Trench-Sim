using Client.Core;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// A wide pass over every faction list: each unit entry (in every variant) is made legal with the first kit that does
// it, alone and with each of its upgrades, turned into the engine's profile by MatchReadiness, and played by the bot in
// matches between every pair of factions. The Runner checks the rules, invariants and replay of every match.
public class AllFactionsSoakTests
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
        // Only the oval-based units are refused in matches (known gap).
        Assert.All(unplayed, u => Assert.True(u.EndsWith("/plague-hound", StringComparison.Ordinal) || u.EndsWith("/pit-locust", StringComparison.Ordinal), u));
    }
}
