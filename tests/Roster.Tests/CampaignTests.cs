using System.Runtime.CompilerServices;

namespace Roster.Tests;

// Campaign play (docs/campaign.md) on the shipped lists.
public class CampaignTests
{
    private static string Folder([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "content", "roster");

    private static readonly KeywordVocabulary Words = KeywordVocabulary.Parse(File.ReadAllText(Path.Combine(Folder(), "keywords.json"))).Value!;
    private static readonly Catalogue Kit = Catalogue.Parse(File.ReadAllText(Path.Combine(Folder(), "catalogue.json")), Words).Value!;
    private static readonly IReadOnlyList<Faction> Factions =
        [.. Directory.GetFiles(Path.Combine(Folder(), "factions"), "*.json").Order().Select(f => Faction.Parse(File.ReadAllText(f), Kit, Words).Value!)];

    private static RosterModel M(string entry, params string[] kit) => new(entry, null, kit, []);

    private static WarbandRoster Line(string name) => new(name, "principality", null, 700, 0,
        [M("lieutenant", "pistol", "sword-axe"), M("yeoman", "bolt-action-rifle"), M("yeoman", "bolt-action-rifle"), M("yeoman", "trench-club")]);

    private static Campaign Start(int length = 5, uint seed = 1) => Campaign.Start("c1", "War", Line("Iron Line"), Line("Mud Saints"), length, seed, Kit, Factions).Value!;

    private static CampaignReport Result(int winner, int[]? out1 = null, int[]? out2 = null, params CampaignDeed[] deeds) => new(winner, [out1 ?? [], out2 ?? []], deeds);

    private static Campaign Fought(CampaignReport report, int length = 5, uint seed = 1)
    {
        var c = Start(length, seed);
        Assert.NotNull(c.BeginMatch());
        Assert.Null(c.Report(c.State.Ticket, report));
        return c;
    }

    private static void ToCamp(Campaign c)
    {
        for (var side = 0; side < 2; side++)
        {
            c.EndPromotions(side);
            if (c.State.Sides[side].Step == "explore")
                Assert.Null(c.Explore(side, c.ExplorationTables[0]));
            c.KeepDice(side);
            c.LeavePlace(side);
            Assert.Equal("camp", c.State.Sides[side].Step);
        }
    }

    [Fact]
    public void ACampaignStartsFromTwoLegalRostersAndKeepsWhatTheyDidNotSpend()
    {
        var c = Start();
        var side = c.State.Sides[0];
        Assert.Equal(4, side.Models.Count);
        Assert.Equal(700 - side.Models.Sum(m => c.CostOf(side, m).Ducats), side.Ducats);
        Assert.True(c.Ready);
        Assert.Contains(c.State.Scenario, c.ScenarioChoices);
        Assert.Equal((700, 10), (c.Threshold(side), c.Strength));

        var broken = Line("No Leader") with { Models = [M("yeoman")] };
        Assert.Null(Campaign.Start("c", "War", broken, Line("B"), 5, 1, Kit, Factions).Value);
    }

    [Fact]
    public void AMatchIsCountedOnceAndPaysPointsAndGlory()
    {
        var c = Start();
        var forces = c.BeginMatch()!.Value;
        Assert.True(WarbandRoster.Parse(forces.One).Value!.Campaign);
        var ticket = c.State.Ticket;
        Assert.Null(c.Report(ticket, Result(0, deeds: [new CampaignDeed(0, 1, "Sniper"), new CampaignDeed(1, -1, "Hold Your Ground")])));
        Assert.NotNull(c.Report(ticket, Result(0)));
        Assert.Equal((15, 7), (c.State.Sides[0].Points, c.State.Sides[1].Points));
        Assert.Equal((1, 1), (c.State.Sides[0].Glory, c.State.Sides[1].Glory));
        Assert.Equal(1, c.State.Played);
        Assert.Equal("promote", c.State.Sides[0].Step);
        Assert.Equal(2, c.State.Sides[0].PromotionDice);
        Assert.False(c.Ready);
        Assert.Equal((800, 11), (c.Threshold(c.State.Sides[0]), c.Strength));
        Assert.NotNull(c.Hire(0, "yeoman"));
    }

    [Fact]
    public void ATwelveMatchCampaignGrowsFromSevenHundredDucatsAndTenModels()
    {
        var c = Start(12);
        Assert.Equal((700, 10), (c.Threshold(c.State.Sides[0]), c.Strength));
        for (var played = 1; played < 12; played++)
        {
            Assert.NotNull(c.BeginMatch());
            Assert.Null(c.Report(c.State.Ticket, Result(0)));
            ToCamp(c);
            var last = played == 11;
            Assert.Equal((700 + 100 * (last ? 12 : played), Math.Min(22, 10 + (last ? 12 : played))), (c.Threshold(c.State.Sides[0]), c.Strength));
        }
        Assert.Equal((1900, 22), (c.Threshold(c.State.Sides[0]), c.Strength));
        Assert.NotNull(c.BeginMatch());
        Assert.Null(c.Report(c.State.Ticket, Result(0)));
        Assert.True(c.Over);
        Assert.Equal((1900, 22), (c.Threshold(c.State.Sides[0]), c.Strength));
    }

    [Fact]
    public void ElitesWhoFoughtGainExperienceAndADeedDoublesIt()
    {
        var c = Fought(Result(-1, deeds: [new CampaignDeed(0, 0, "Sniper")]));
        c.EndPromotions(0);
        c.EndPromotions(1);
        Assert.Equal(2, c.State.Sides[0].Models[0].Xp);
        Assert.Equal(1, c.State.Sides[1].Models[0].Xp);
        Assert.Equal(0, c.State.Sides[0].Models[1].Xp);

        // Two XP earn a skill: two tables, then one of what they offer.
        var hero = c.State.Sides[0].Models[0];
        Assert.Equal(1, c.SkillsOwed(hero));
        Assert.Null(c.PickTable(0, hero.Id, "melee"));
        Assert.NotNull(c.PickTable(0, hero.Id, "melee"));
        Assert.Null(c.PickTable(0, hero.Id, "stealth"));
        Assert.True(hero.Offers.Count >= 2);
        Assert.Null(c.TakeSkill(0, hero.Id, hero.Offers[0]));
        Assert.Single(hero.Skills);
        Assert.Equal(0, c.SkillsOwed(hero));
        ToCamp(c);
        Assert.Contains(hero.Skills[0], WarbandRoster.Parse(c.BeginMatch()!.Value.One).Value!.Models[0].Marks);
    }

    [Fact]
    public void PromotionsStopWithASuccessAfterFiveFailures()
    {
        var c = Fought(Result(0));
        var side = c.State.Sides[0];
        (side.PromotionDice, side.FailedPromotions) = (2, 5);
        var trooper = side.Models[1];
        Assert.False(c.MayPromote(side, side.Models[0]));
        Assert.Null(c.Promote(0, trooper.Id));
        Assert.True(trooper.Promoted);
        Assert.Equal(0, side.FailedPromotions);
        Assert.False(c.MayPromote(side, trooper));
        c.EndPromotions(0);
        Assert.Equal(1, trooper.Xp);
    }

    // Over many seeds: troopers die on a third of the falls, and an ELITE meets every injury the table has.
    [Fact]
    public void TheFallenDieHealOrCarryInjuries()
    {
        var (dead, falls) = (0, 0);
        var seen = new HashSet<string>();
        for (uint seed = 1; seed <= 600; seed++)
        {
            var c = Fought(Result(1, [0, 1]), seed: seed);
            var side = c.State.Sides[0];
            falls++;
            dead += side.Models.Any(m => m.Id == 2) ? 0 : 1;
            var leader = side.Models.FirstOrDefault(m => m.Id == 1);
            seen.UnionWith(leader is null ? ["dead"] : leader.Ransom > 0 ? ["captured"] : leader.Misses > 0 ? ["misses"] : leader.Injuries);
            if (leader is { Ransom: 0, Misses: 0 })
                Assert.Equal(leader.Injuries.Count(CampaignTables.Scars), leader.Scars);
            if (leader?.Injuries.Contains("lost-arm") == true)
                Assert.Single(leader.Kit);
        }
        Assert.InRange(dead, falls / 4, falls * 5 / 12);
        Assert.Superset(CampaignTables.Injuries.Values.Append("dead").Append("captured").Append("misses").ToHashSet(), seen);
    }

    [Fact]
    public void ACaptiveIsRansomedOrLost()
    {
        var c = Fought(Result(0));
        ToCamp(c);
        var side = c.State.Sides[1];
        (side.Models[0].Ransom, side.Models[1].Ransom, side.Ducats) = (40, 30, 50);
        Assert.Equal(2, c.Force(side).Models);
        Assert.Null(c.PayRansom(1, side.Models[0].Id));
        Assert.Equal((10, 3), (side.Ducats, c.Force(side).Models));
        Assert.NotNull(c.PayRansom(1, side.Models[1].Id));
        c.BeginMatch();
        Assert.Null(c.Report(c.State.Ticket, Result(0)));
        Assert.Equal(3, side.Models.Count);
        Assert.Contains(side.News, n => n.Contains("never ransomed"));
    }

    [Fact]
    public void TheCampHiresBuysMovesAndSells()
    {
        var c = Fought(Result(0));
        ToCamp(c);
        var side = c.State.Sides[0];
        side.Ducats = 200;
        Assert.Null(c.Hire(0, "yeoman"));
        var fresh = side.Models[^1];
        var spent = 200 - side.Ducats;
        Assert.Null(c.Buy(0, fresh.Id, "shotgun"));
        Assert.Contains("ranged weapons", c.Buy(0, fresh.Id, "semi-automatic-rifle"));
        // Bought just now, a gun sells for its price; from before the last match, for half.
        Assert.Null(c.StorePiece(0, fresh.Id, 0));
        Assert.Null(c.Sell(0, 0, 0));
        Assert.Equal(200 - spent, side.Ducats);
        Assert.Null(c.Sell(0, side.Models[0].Id, 0));
        var half = side.Ducats - (200 - spent);
        Assert.Equal((c.PriceOf(side, null, "pistol")!.Amount + 1) / 2, half);
        // A piece at a unit's own price stays with it.
        Assert.NotNull(c.StorePiece(0, side.Models[1].Id, 0));
        Assert.Null(c.Retire(0, fresh.Id));
        Assert.Equal(200 + half, side.Ducats);
        Assert.NotNull(c.Retire(0, side.Models[0].Id));
        side.Models[0].Scars = 2;
        Assert.Null(c.Retire(0, side.Models[0].Id));
        Assert.Single(side.Arsenal);
        Assert.NotNull(c.Hire(0, "nobody"));
        // The leader is gone, and a new one may be hired; the force fights on without one.
        Assert.Null(c.Force(side).Problem);
        Assert.NotNull(c.HireProblem(c.State.Sides[1], c.Entries(side).First(e => e.Id == "lieutenant")));
    }

    [Fact]
    public void TheForceStaysWithinTheMatchsLimits()
    {
        var c = Fought(Result(0));
        ToCamp(c);
        var side = c.State.Sides[0];
        side.Ducats = 3000;
        for (var i = 0; i < 9; i++)
            Assert.Null(c.Hire(0, "yeoman"));
        Assert.Contains("may fight", c.Force(side).Problem);
        Assert.False(c.Ready);
        Assert.Null(c.Bench(0, side.Models[^1].Id));
        Assert.Null(c.Bench(0, side.Models[^2].Id));
        Assert.Null(c.Force(side).Problem);
        // A found piece costs the force nothing.
        var before = c.Force(side).Ducats;
        side.Arsenal.Add(new CampaignKit { Id = "standard-armour", Free = true });
        Assert.Null(c.Give(0, side.Models[1].Id, 0));
        Assert.Equal(before, c.Force(side).Ducats);
        Assert.NotNull(c.BeginMatch());
    }

    [Fact]
    public void ReinforcementsReplaceExploringAndOnlyHire()
    {
        var c = Fought(Result(1));
        c.EndPromotions(0);
        var side = c.State.Sides[0];
        side.Ducats = 500;
        side.Arsenal.Add(new CampaignKit { Id = "shovel" });
        Assert.Null(c.Reinforce(0));
        Assert.Equal(800 - side.Models.Sum(m => c.CostOf(side, m).Ducats), side.Ducats);
        Assert.Empty(side.Arsenal);
        Assert.NotNull(c.Explore(0, "common"));
        Assert.Contains("only hires", c.Buy(0, side.Models[1].Id, "standard-armour"));
        Assert.Null(c.Hire(0, "yeoman"));
        Assert.Null(c.Buy(0, side.Models[^1].Id, "standard-armour"));
        c.EndPromotions(1);
        c.Reinforce(1);
        c.BeginMatch();
        c.Report(c.State.Ticket, Result(0));
        Assert.Equal(0, side.Ducats);
    }

    [Fact]
    public void MarksChangeWhatTheMatchPlays()
    {
        ReadyModel Of(params string[] marks) => MatchReadiness.Check(
            new WarbandRoster("w", "principality", null, 900, 0, [M("lieutenant", "bolt-action-rifle", "sword-axe") with { Marks = marks }]) { Campaign = true },
            Factions.First(f => f.Id == "principality"), Kit).Models.Single();
        var plain = Of();
        Assert.Equal(plain.MeleeDice + 1, Of("melee-proficiency").MeleeDice);
        Assert.Equal(plain.RangedDice - 1, Of("lost-eye").RangedDice);
        Assert.Equal(plain.MovementInches - 2, Of("leg-wound").MovementInches);
        Assert.Equal(plain.RangeInches + 6, Of("far-shot").RangeInches);
        Assert.Contains("Risky", Of("frayed-nerves").RangedWeaponKeywords);
        Assert.Equal(2, Of("champion").MeleeWeaponCleave);
        Assert.Contains("NegateFear", Of("hardened").Traits);
        Assert.Equal(plain.InjuryDiceTaken + 1, Of("chest-wound").InjuryDiceTaken);
        Assert.True(Of("dodge").Stealthy);

        // Outside a campaign nobody has marks.
        var cheat = Line("Cheats") with { Models = [M("lieutenant") with { Marks = ["dodge"] }] };
        Assert.Contains(RosterValidator.Check(cheat, Factions.First(f => f.Id == "principality"), Kit).Problems, p => p.Contains("only a campaign warband"));
    }

    [Fact]
    public void ASavedCampaignGoesOnWithTheSameDiceAndABrokenOneIsRefused()
    {
        var c = Fought(Result(0, [1], [0, 2]), seed: 77);
        var again = Campaign.Parse(c.ToJson(), Kit, Factions);
        Assert.Empty(again.Problems);
        ToCamp(c);
        ToCamp(again.Value!);
        Assert.Equal(c.ToJson(), again.Value!.ToJson());

        foreach (var broken in new[] { "", "{}", "[]", "null", c.ToJson().Replace("\"principality\"", "\"nowhere\""), c.ToJson().Replace("\"yeoman\"", "\"dragon\""),
            c.ToJson().Replace("\"played\":1", "\"played\":9"), c.ToJson().Replace("trench-sim.campaign", "x"), c.ToJson().Replace("\"models\":[", "\"models\":[null,") })
            Assert.Null(Campaign.Parse(broken, Kit, Factions).Value);
    }

    // Whole campaigns of every faction, every choice made at random: no state the rules cannot leave, the strongbox never
    // goes below nothing, every save loads back alike, and each campaign ends with its points counted.
    [Fact]
    public void RandomCampaignsRunToTheirEnd()
    {
        var starts = new List<WarbandRoster>();
        foreach (var faction in Factions)
            foreach (var variant in faction.Variants.Select(v => (string?)v.Id).Prepend(null))
                if (Cheapest(faction, variant) is { } roster)
                    starts.Add(roster);
        Assert.True(starts.Select(s => s.Faction).Distinct().Count() == 6, string.Join(", ", starts.Select(s => $"{s.Faction}/{s.Variant}")));
        var (found, skills, promoted, blocked) = (new HashSet<string>(), 0, 0, new List<string>());
        for (var n = 0; n < 40; n++)
        {
            var dice = new Random(n);
            var c = Campaign.Start("c", "War", starts[n % starts.Count], starts[(n * 7 + 3) % starts.Count], CampaignTables.Lengths[n % 4], (uint)n + 1, Kit, Factions).Value!;
            var turns = 0;
            while (!c.Over)
            {
                Assert.True(turns++ < 20);
                for (var s = 0; s < 2; s++)
                    Live(c, s, dice, blocked);
                Assert.Null(Campaign.Parse(c.ToJson(), Kit, Factions).Problems.FirstOrDefault());
                Assert.Equal(c.ToJson(), Campaign.Parse(c.ToJson(), Kit, Factions).Value!.ToJson());
                var forces = c.BeginMatch();
                Assert.True(forces is not null, string.Join(" / ", c.State.Sides.Select(s => c.Force(s).Problem)));
                int[] Out(int s) => [.. Enumerable.Range(0, c.State.Sides[s].Fighting.Count).Where(_ => dice.Next(3) == 0)];
                var deeds = Enumerable.Range(0, dice.Next(4)).Select(_ => new CampaignDeed(dice.Next(2), dice.Next(-1, 4), "Sniper")).ToArray();
                Assert.Null(c.Report(c.State.Ticket, new CampaignReport(dice.Next(-1, 2), [Out(0), Out(1)], deeds)));
            }
            Assert.NotNull(c.Winner);
            Assert.False(c.Ready);
            found.UnionWith(c.State.Sides.SelectMany(s => s.Places));
            skills += c.State.Sides.Sum(s => s.Models.Sum(m => m.Skills.Count));
            promoted += c.State.Sides.Sum(s => s.Models.Count(m => m.Promoted));
        }
        Assert.True(found.Count >= 15, string.Join(", ", found));
        Assert.True(skills > 100 && promoted > 50, $"{skills} skills, {promoted} promoted");
        Assert.True(blocked.All(b => b.Contains("Alchemist") || b.Contains("Costly Care")), string.Join("\n", blocked.Distinct().Take(20)));
    }

    // One side's steps after a match and its camp, at random, ending with a force that may fight.
    private static void Live(Campaign c, int index, Random dice, List<string> blocked)
    {
        var side = c.State.Sides[index];
        T Any<T>(IReadOnlyList<T> of) => of[dice.Next(of.Count)];
        for (var step = 0; side.Step != "camp"; step++)
        {
            Assert.True(step < 200, side.Step);
            switch (side.Step)
            {
                case "promote":
                    Assert.Null(c.Promote(index, Any(side.Models.Where(m => c.MayPromote(side, m)).ToList()).Id));
                    break;
                case "explore":
                    Assert.Null(dice.Next(5) == 0 ? c.Reinforce(index) : c.Explore(index, Any(c.ExplorationTables)));
                    break;
                case "reroll":
                    if (dice.Next(2) == 0)
                        c.RerollDie(index, dice.Next(side.Dice.Count));
                    else
                        Assert.Null(c.KeepDice(index));
                    break;
                case "found" when side.Pick.Length == 0:
                    if (c.TakeOffer(index, dice.Next(2)) is not null && dice.Next(4) == 0)
                        c.LeavePlace(index);
                    break;
                default:
                    Assert.Null(c.PickChoices(side) is { Count: > 0 } picks ? c.TakePick(index, Any(picks).Id) : c.LeavePlace(index));
                    break;
            }
        }
        foreach (var m in side.Models.ToList())
            while (c.SkillsOwed(m) > 0)
                Assert.Null(m.Offers.Count > 0 ? c.TakeSkill(index, m.Id, Any(m.Offers)) : c.PickTable(index, m.Id, Any(c.OpenTables(m))));
        for (var i = 0; i < 12; i++)
        {
            var worth = Worth(c, side);
            var m = side.Models.Count > 0 ? Any(side.Models) : null;
            _ = dice.Next(9) switch
            {
                0 or 1 => c.Hire(index, Any(c.Entries(side)).Id),
                2 or 3 when m is not null && c.Shop(side, m) is { Count: > 0 } shop => c.Buy(index, m.Id, Any(shop)),
                4 when m is not null && side.Arsenal.Count > 0 => c.Give(index, m.Id, dice.Next(side.Arsenal.Count)),
                5 when m is { Kit.Count: > 0 } => c.StorePiece(index, m.Id, dice.Next(m.Kit.Count)),
                6 when m is not null && c.EntryOf(side, m).Upgrades is { Count: > 0 } ups => c.ToggleUpgrade(index, m.Id, Any(ups).Id),
                7 when m is not null => c.Retire(index, m.Id),
                8 when m is not null => c.PayRansom(index, m.Id),
                _ => null,
            };
            Assert.True(side.Ducats >= 0 && side.Glory >= 0);
            Assert.True(Worth(c, side) <= worth, "the camp made money");
        }
        while (!side.Models.Any(c.MayFight))
        {
            side.Ducats += 500;
            Assert.Contains(c.Entries(side), e => c.Hire(index, e.Id) is null);
        }
        foreach (var m in side.Models)
            m.Benched = false;
        while (c.Force(side) is { Problem: { } problem } force)
        {
            if (force.Models <= 1)
            {
                // One model alone may be unable to fight (an Alchemist without its element): someone else is hired.
                blocked.Add($"{side.Faction}/{side.Variant}: {problem}");
                foreach (var m in side.Models)
                    m.Benched = true;
                side.Ducats += 500;
                side.Reinforcing = false;
                foreach (var e in c.Entries(side))
                {
                    if (c.Hire(index, e.Id) is null)
                    {
                        if (c.Force(side).Problem is null)
                            break;
                        side.Models[^1].Benched = true;
                    }
                }
                Assert.Null(c.Force(side).Problem);
                break;
            }
            Assert.Null(c.Bench(index, Any(side.Models.Where(m => c.MayFight(m) && !m.Benched).ToList()).Id));
        }
    }

    // Everything a side owns at the price it would fetch in full: no camp action may raise it.
    private static int Worth(Campaign c, CampaignSide side)
    {
        int Value(Cost? cost) => cost is null ? 0 : cost.Currency == Currency.Ducats ? cost.Amount : cost.Amount * 1000;
        return side.Ducats + side.Glory * 1000 + side.Arsenal.Sum(k => Value(c.PriceOf(side, null, k.Id)))
            + side.Models.Sum(m => Value(c.EntryOf(side, m).Cost) + m.Kit.Sum(k => Value(c.PriceOf(side, c.EntryOf(side, m), k.Id))) + m.Upgrades.Sum(u => Value(c.EntryOf(side, m).Upgrades.First(x => x.Id == u).Cost)));
    }

    // A small legal roster of a list: its required models, each with the first piece that makes it legal, and cheap troops.
    private static WarbandRoster? Cheapest(Faction faction, string? variant)
    {
        var (entries, armoury) = faction.As(variant)!.Value;
        var chosen = faction.Variants.FirstOrDefault(v => v.Id == variant);
        var roster = new WarbandRoster($"{faction.Id} {variant}", faction.Id, variant, chosen?.BudgetDucats ?? faction.BudgetDucats, chosen?.BudgetGlory ?? 0, []);
        bool Fine(RosterModel m) => RosterValidator.Check(roster with { Models = [m] }, faction, Kit).Problems.All(p => !p.StartsWith("model ", StringComparison.Ordinal))
            && MatchReadiness.Check(roster with { Models = [m] }, faction, Kit).Refused.Count == 0;
        foreach (var entry in entries.Where(e => e.Min > 0).SelectMany(e => Enumerable.Repeat(e, e.Min))
                     .Concat(entries.Where(e => e.Max is null or > 3 && !e.HasKeyword("ELITE")).OrderBy(e => e.Cost?.Amount ?? 999).Take(2).SelectMany(e => Enumerable.Repeat(e, 2))))
        {
            var ids = entry.Access == KitAccess.Listed ? entry.Listed : [.. armoury.Where(a => a.From is null).Select(a => a.Kit)];
            var model = ids.Select(k => M(entry.Id, k)).Prepend(M(entry.Id)).FirstOrDefault(Fine);
            if (model is not null)
                roster = roster with { Models = [.. roster.Models, model] };
        }
        return RosterValidator.Check(roster, faction, Kit).Legal ? roster : null;
    }
}
