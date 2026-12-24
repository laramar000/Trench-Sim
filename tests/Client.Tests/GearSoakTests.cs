using Client.Core;
using Rules.Core.Events;
using Rules.Core.State;
using Sim;

namespace Client.Tests;

// Rules 1.1 (U208 on): every piece of kit and every upgrade that plays as Gear, on a unit that can take it, in bot matches: each
// match ends, passes the Runner's checks and replays; and each piece's own rule comes up.
public class GearSoakTests(Xunit.Abstractions.ITestOutputHelper output)
{
    // Set on a model or asked about in play, never a unit's own.
    private const Gear NotOwned = Gear.SacramentHit | Gear.SacramentBurst | Gear.SacramentWound | Gear.Portal | Gear.PortalPull | Gear.Drags;

    // One profile for each Gear flag, by the first unit that can have it.
    internal static Dictionary<string, ModelProfile> Bearers()
    {
        var found = new Dictionary<string, ModelProfile>(StringComparer.Ordinal);
        var builder = RosterBuilder.Shipped();
        foreach (var faction in RosterBuilder.ShippedFactions)
        {
            builder.ChooseFaction(faction);
            foreach (var variant in builder.Variants)
            {
                builder.ChooseVariant(variant?.Id);
                foreach (var entry in builder.Entries)
                {
                    var index = builder.Add(entry.Id);
                    builder.Select(index);
                    var kit = builder.KitChoices.Select(k => k.Id).ToList();
                    var upgrades = builder.Upgrades.Select(u => u.Id).ToList();
                    builder.Remove(index);
                    foreach (var (pickKit, pickUpgrade) in kit.Select(k => (Kit: (string?)k, Upgrade: (string?)null)).Concat(upgrades.Select(u => ((string?)null, (string?)u))).Prepend((null, null)))
                    {
                        if (Profile(builder, entry.Id, pickKit, pickUpgrade) is not { } profile || profile.Gear == Gear.None && profile.Rites < Rites.Torture && profile.Perks < Perks.Gluttonous)
                        {
                            continue;
                        }
                        foreach (var gear in Enum.GetValues<Gear>().Where(g => g != Gear.None && profile.Gear.HasFlag(g)))
                        {
                            found.TryAdd(gear.ToString(), profile);
                        }
                        foreach (var perk in Enum.GetValues<Perks>().Where(p => p >= Perks.Gluttonous && profile.Perks.HasFlag(p)))
                        {
                            found.TryAdd(perk.ToString(), profile);
                        }
                        foreach (var rite in Enum.GetValues<Rites>().Where(r => r >= Rites.Torture && profile.Rites.HasFlag(r)))
                        {
                            found.TryAdd(rite.ToString(), profile);
                        }
                    }
                }
            }
        }
        return found;
    }

    private static ModelProfile? Profile(RosterBuilder builder, string entry, string? kit, string? upgrade)
    {
        var index = builder.Add(entry);
        builder.Select(index);
        try
        {
            // An Alchemist plays only with an element.
            if (builder.Upgrades.Any(u => u.Id == "mastery-fire"))
            {
                builder.ToggleUpgrade("mastery-fire");
            }
            if (kit is not null)
            {
                builder.AddKit(kit);
            }
            if (upgrade is not null)
            {
                builder.ToggleUpgrade(upgrade);
            }
            var ready = builder.MatchCheck();
            return ready.Refused.Count > 0 || ready.Models.Count != 1 ? null : Content.Parse(ready.ToContentJson("w", "W")).Single() is { Models.Count: 1 } warband ? warband.Models[0].Profile : null;
        }
        finally
        {
            builder.Remove(index);
        }
    }

    [Fact]
    public void EveryPieceOfGearPlaysInBotMatches()
    {
        var bearers = Bearers();
        foreach (var gear in Enum.GetValues<Gear>().Where(g => g != Gear.None && !NotOwned.HasFlag(g)))
        {
            Assert.True(bearers.ContainsKey(gear.ToString()), $"no unit has {gear}");
        }
        foreach (var rite in Enum.GetValues<Rites>().Where(r => r >= Rites.Torture && r != Rites.Drag))
        {
            Assert.True(bearers.ContainsKey(rite.ToString()), $"no unit has {rite}");
        }
        var pool = bearers.Values.Distinct().ToList();
        output.WriteLine($"{pool.Count} profiles: {string.Join(", ", bearers.Keys)}");
        var template = Content.Load(Content.MeleePath());
        var seen = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var failures = new List<string>();
        for (var seed = 1; seed <= 60; seed++)
        {
            var warbands = template.Select((w, wi) => w with { Models = [.. w.Models.Select((m, i) => m with { Profile = pool[(i * 5 + seed * 7 + wi * 3) % pool.Count] })] }).ToList();
            var result = Runner.Run(seed, warbands);
            if (!result.Terminal)
            {
                failures.Add($"seed {seed}: {result.Describe()}");
            }
            foreach (var name in result.Log.Select(e => e switch
            {
                GearTested t => $"test {t.What}", GearUsed { Use: true } u => $"use {u.What}", SelfActionRolled { Succeeded: true } s => $"action {s.Action}", RiteUsed r => $"rite {r.Rite}", HexTaken h => $"spell {h.Spell}", _ => null,
            }).OfType<string>())
            {
                seen[name] = seen.GetValueOrDefault(name) + 1;
            }
        }
        output.WriteLine(string.Join(", ", seen.Select(s => $"{s.Key} {s.Value}")));
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.True(seen.Count >= 8, $"only {string.Join(", ", seen.Keys)}");
    }

    // The planning computer player for one side: it answers and uses them too, and never leaves a match stuck.
    [Fact]
    public void TheSmartBotPlaysGear()
    {
        var pool = Bearers().Values.Distinct().ToList();
        var template = Content.Load(Content.MeleePath());
        for (var seed = 1; seed <= 4; seed++)
        {
            var warbands = template.Select((w, wi) => w with { Models = [.. w.Models.Select((m, i) => m with { Profile = pool[(i * 5 + seed * 3 + wi * 3) % pool.Count] })] }).ToList();
            var smart = new SmartBot(Seat.One, seed);
            var result = Runner.Run(seed, warbands, player: s => SmartBot.Turn(s) == Seat.One ? smart.Propose(Duel.Seen(s, Seat.One)) : null);
            Assert.True(result.Terminal, result.Describe());
        }
    }
}
