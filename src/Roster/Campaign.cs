using System.Text.Json;

namespace Roster;

// What a finished match did to the two forces, by each side's own order of models.
public sealed record CampaignReport(int Winner, IReadOnlyList<IReadOnlyList<int>> OutOfAction, IReadOnlyList<CampaignDeed> Deeds);

public sealed record CampaignDeed(int Side, int Model, string Name);

public sealed record CampaignForce(int Ducats, int Threshold, int Models, int Strength, string? Problem);

// Campaign play (docs/campaign.md): the rules between matches. Every operation returns null, or why it cannot be done.
public sealed class Campaign
{
    private readonly Catalogue _catalogue;
    private readonly IReadOnlyList<Faction> _factions;
    private readonly Dictionary<(string, string?, string, string), int> _refusals = [];

    private Campaign(CampaignState state, Catalogue catalogue, IReadOnlyList<Faction> factions) =>
        (State, _catalogue, _factions) = (state, catalogue, factions);

    public CampaignState State { get; }

    public Catalogue Catalogue => _catalogue;

    public bool Over => State.Played >= State.Length;

    // ---- Starting, saving, loading ----

    public static Checked<Campaign> Start(string id, string name, WarbandRoster one, WarbandRoster two, int length, uint seed, Catalogue catalogue, IReadOnlyList<Faction> factions)
    {
        if (length is < 2 or > 12)
            return new(null, ["a campaign is 2 to 12 matches long"]);
        var state = new CampaignState { Id = id, Name = name, Length = length, Seed = seed };
        foreach (var roster in new[] { one, two })
        {
            if (factions.FirstOrDefault(f => f.Id == roster.Faction) is not { } faction)
                return new(null, [$"there is no faction \"{roster.Faction}\""]);
            var (ducats, glory) = Budget(faction, roster.Variant);
            var check = RosterValidator.Check(roster with { BudgetDucats = ducats, BudgetGlory = glory }, faction, catalogue);
            if (roster.Campaign || !check.Legal)
                return new(null, [$"{roster.Name} is not legal: {(check.Legal ? "it is a campaign force" : check.Problems[0])}"]);
            var side = new CampaignSide { Name = roster.Name, Faction = roster.Faction, Variant = roster.Variant, Ducats = ducats - check.Ducats, Glory = glory - check.Glory };
            foreach (var m in roster.Models)
                side.Models.Add(new CampaignModel { Id = side.NextModel++, Entry = m.Entry, Name = m.Name ?? "", Kit = [.. m.Kit.Select(k => new CampaignKit { Id = k })], Upgrades = [.. m.Upgrades] });
            state.Sides.Add(side);
        }
        if (two.Name == one.Name)
            state.Sides[1].Name += " II";
        var campaign = new Campaign(state, catalogue, factions);
        foreach (var side in state.Sides)
            foreach (var spare in side.Models.Skip(CampaignTables.StartingStrength))
                spare.Benched = true;
        campaign.RollScenario();
        return new(campaign, []);
    }

    private static (int Ducats, int Glory) Budget(Faction faction, string? variant)
    {
        var chosen = faction.Variants.FirstOrDefault(v => v.Id == variant);
        return (chosen?.BudgetDucats ?? faction.BudgetDucats, chosen?.BudgetGlory ?? 0);
    }

    public string ToJson() => JsonSerializer.Serialize(State, CampaignJson.Default.CampaignState);

    public static Checked<Campaign> Parse(string json, Catalogue catalogue, IReadOnlyList<Faction> factions)
    {
        CampaignState? state;
        try
        {
            state = JsonSerializer.Deserialize(json, CampaignJson.Default.CampaignState);
        }
        catch (JsonException)
        {
            return new(null, ["it is not a campaign file"]);
        }
        return state is null || Fault(state, catalogue, factions) is { } fault
            ? new(null, ["it is not a campaign this game can play" + (state is null ? "" : $": {Fault(state, catalogue, factions)}")])
            : new(new Campaign(state, catalogue, factions), []);
    }

    // A campaign file may come from anywhere: everything the rules below take for granted is checked here.
    private static string? Fault(CampaignState s, Catalogue catalogue, IReadOnlyList<Faction> factions)
    {
        static bool Text(string? t, int most = 60) => t is not null && t.Length <= most && !t.Any(char.IsControl);
        static bool In(int n, int least, int most) => n >= least && n <= most;
        static bool List<T>(List<T>? l, int most, Func<T, bool> fine) => l is not null && l.Count <= most && l.All(x => x is not null && fine(x));
        const int rich = 1_000_000;

        if (s.Format != CampaignState.FormatName || s.Version != CampaignState.CurrentVersion)
            return "another format";
        if (!Text(s.Id) || !Text(s.Name) || !Text(s.Map) || !Text(s.Ticket) || !In(s.Length, 2, 12) || !In(s.Played, 0, s.Length) || !In(s.Chooser, -1, 1))
            return "its header";
        if (!List(s.History, 12, h => Text(h.Scenario) && In(h.Winner, -1, 1) && List(h.Points, 2, p => In(p, 0, rich)) && h.Points.Count == 2) || s.History.Count != s.Played)
            return "its history";
        if (s.Played < s.Length && !CampaignTables.Scenarios(s.Played + 1, s.Length).Contains(s.Scenario))
            return "its next scenario";
        if (s.Sides is not { Count: 2 })
            return "its warbands";
        foreach (var side in s.Sides)
        {
            if (side is null || !Text(side.Name) || factions.FirstOrDefault(f => f.Id == side.Faction)?.As(side.Variant) is not { } list)
                return "a warband's faction";
            bool Kit(CampaignKit k)
            {
                if (!Text(k.Id, 100))
                    return false;
                var (id, _) = KitRef.Split(k.Id);
                return catalogue.Find(id) is not null;
            }
            if (!In(side.Ducats, 0, rich) || !In(side.Glory, 0, rich) || !In(side.Points, 0, rich) || !In(side.Wins, 0, 12) || !In(side.NextModel, 1, rich)
                || !In(side.PromotionDice, 0, 100) || !In(side.FailedPromotions, 0, 100) || !In(side.ExtraDice, 0, 20) || !In(side.LootBonus, 0, 1000)
                || !In(side.Rerolls, 0, 100) || !In(side.Picks, 0, 100) || !In(side.PickBudget, 0, 1000))
                return "a warband's numbers";
            if (side.Step is not ("promote" or "explore" or "reroll" or "found" or "camp") || !Text(side.Table)
                || !(side.Pick is "" or "heavy" or "equipment" or "recruit" or "ranged" or "drill" or "rifle" or "any" or "scar" or "injury")
                || !List(side.Dice, 40, d => In(d, 1, 6)) || !List(side.Rerolled, 40, i => In(i, 0, 39)) || !List(side.Places, 50, p => Text(p))
                || (side.Step is "reroll" or "found") && side.Dice.Count == 0
                || side.Step == "found" && CampaignTables.Places.All(p => p.Table != side.Table || p.Total != side.Dice.Sum())
                || !List(side.News, 200, n => Text(n, 300)) || !List(side.Fighting, 60, _ => true))
                return "a warband's step";
            if (!List(side.Arsenal, 300, Kit))
                return "a warband's arsenal";
            if (!List(side.Models, 60, m => list.Models.Any(e => e.Id == m.Entry && List(m.Upgrades, 20, u => e.Upgrades.Any(x => x.Id == u)) && List(m.FreshUpgrades, 20, m.Upgrades.Contains))
                    && Text(m.Name) && List(m.Kit, 30, Kit)
                    && List(m.Skills, 30, CampaignMarks.IsSkill) && List(m.Injuries, 30, CampaignMarks.IsInjury) && List(m.Offers, 30, CampaignMarks.IsSkill)
                    && List(m.Tables, 2, t => CampaignTables.Skills.Any(k => k.Id == t))
                    && In(m.Id, 1, side.NextModel - 1) && In(m.Xp, 0, 100) && In(m.Advances, 0, 100) && In(m.Scars, 0, 10) && In(m.Misses, 0, 10) && In(m.Ransom, 0, rich))
                || side.Models.Select(m => m.Id).Distinct().Count() != side.Models.Count)
                return "a warband's models";
        }
        return null;
    }

    // ---- Dice: SplitMix64 of the seed and the number of rolls so far ----

    private int Roll(int sides)
    {
        var z = ((ulong)State.Seed << 32 | State.Rolls++) + 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return (int)((z ^ (z >> 31)) % (ulong)sides) + 1;
    }

    // ---- What the lists say ----

    public Faction FactionOf(CampaignSide side) => _factions.First(f => f.Id == side.Faction);

    private (IReadOnlyList<ModelEntry> Models, IReadOnlyList<ArmouryItem> Armoury) Lists(CampaignSide side) => FactionOf(side).As(side.Variant)!.Value;

    public ModelEntry EntryOf(CampaignSide side, CampaignModel m) => Lists(side).Models.First(e => e.Id == m.Entry);

    public bool IsElite(CampaignSide side, CampaignModel m) => m.Promoted || EntryOf(side, m).HasKeyword("ELITE");

    // What a model is called: the player's name for it, else its unit's, numbered when there are more.
    public string Title(CampaignSide side, CampaignModel m)
    {
        if (m.Name.Length > 0)
            return m.Name;
        var same = side.Models.Where(o => o.Entry == m.Entry).ToList();
        return EntryOf(side, m).Name + (same.Count > 1 ? $" {same.IndexOf(m) + 1}" : "");
    }

    public string KitName(string reference) => _catalogue.Find(KitRef.Split(reference).Kit)?.Name ?? reference;

    // A piece's price for a model of an entry (its own first), or in the armoury when there is no entry.
    public Cost? PriceOf(CampaignSide side, ModelEntry? entry, string reference)
    {
        var (kit, from) = KitRef.Split(reference);
        return (from is null ? entry?.Prices.FirstOrDefault(p => p.Kit == kit)?.Cost : null) ?? Lists(side).Armoury.FirstOrDefault(a => a.Kit == kit && a.From == from)?.Cost;
    }

    private static RosterModel ToRoster(CampaignModel m, bool match = false) => new(m.Entry, null, [.. m.Kit.Select(k => k.Id)], [.. m.Upgrades])
    {
        Marks = [.. m.Promoted ? new[] { CampaignMarks.Promoted } : [], .. m.Skills, .. m.Injuries, .. match && m.Shaken ? new[] { CampaignMarks.Shaken } : []],
    };

    private WarbandRoster Whole(CampaignSide side, IEnumerable<RosterModel> models) =>
        new(side.Name, side.Faction, side.Variant, int.MaxValue, int.MaxValue, [.. models]) { Campaign = true };

    private RosterCheck Check(CampaignSide side, IEnumerable<RosterModel> models) => RosterValidator.Check(Whole(side, models), FactionOf(side), _catalogue);

    // What a model costs with everything it has, found battlekit aside.
    public (int Ducats, int Glory) CostOf(CampaignSide side, CampaignModel m)
    {
        var entry = EntryOf(side, m);
        var costs = new[] { entry.Cost }.Concat(m.Kit.Where(k => !k.Free).Select(k => PriceOf(side, entry, k.Id)))
            .Concat(m.Upgrades.Select(u => entry.Upgrades.First(x => x.Id == u).Cost)).OfType<Cost>().ToList();
        return (costs.Where(c => c.Currency == Currency.Ducats).Sum(c => c.Amount), costs.Where(c => c.Currency == Currency.Glory).Sum(c => c.Amount));
    }

    // The first problem a change would bring to the warband that it does not have already.
    private string? NewProblem(CampaignSide side, CampaignModel? changed, RosterModel after, IReadOnlyList<string>? before = null)
    {
        before ??= Problems(side);
        var models = side.Models.Select(m => m == changed ? after : ToRoster(m));
        return Check(side, changed is null ? models.Append(after) : models).Problems.FirstOrDefault(p => !before.Contains(p)) is { } problem ? Plain(problem) : null;
    }

    // What is wrong with the warband now: worked out once for a whole list of offers.
    public IReadOnlyList<string> Problems(CampaignSide side) => Check(side, side.Models.Select(m => ToRoster(m))).Problems;

    // "model 3, Yeoman: can wear only one ..." -> "can wear only one ...": the screen already says which model.
    private static string Plain(string problem) =>
        problem.StartsWith("model ", StringComparison.Ordinal) && problem.IndexOf(": ", StringComparison.Ordinal) is var at and > 0 ? problem[(at + 2)..] : problem;

    // Whether a match can be played with this piece on this model at all (MatchReadiness refuses some by name).
    private bool Playable(CampaignSide side, CampaignModel m, string kit) => RefusalCount(side, m, kit) <= RefusalCount(side, m, "");

    private int RefusalCount(CampaignSide side, CampaignModel m, string kit)
    {
        var key = (side.Faction, side.Variant, m.Entry + "|" + string.Join(",", m.Upgrades), kit);
        if (!_refusals.TryGetValue(key, out var count))
            _refusals[key] = count = Refusals(side, m, kit.Length == 0 ? [] : [kit]).Count;
        return count;
    }

    private IReadOnlyList<string> Refusals(CampaignSide side, CampaignModel m, IReadOnlyList<string> kit) =>
        MatchReadiness.Check(Whole(side, [ToRoster(m) with { Kit = kit, Marks = [] }]), FactionOf(side), _catalogue).Refused;

    // ---- The next match ----

    // Growth is +100 ducats and +1 model for each match already played. The last match also takes the unused
    // increment that would otherwise land after the campaign ends, so a 12-match campaign's last fight is 22 models
    // and 1,900 ducats from a 700-ducat start (owner, 2027-01-01).
    private int Grown => State.Played >= State.Length - 1 ? State.Length : State.Played;

    public int Threshold(CampaignSide side) => Budget(FactionOf(side), side.Variant).Ducats + CampaignTables.DucatsPerMatch * Grown;

    public int Strength => Math.Min(CampaignTables.MostModels, CampaignTables.StartingStrength + Grown);

    public bool MayFight(CampaignModel m) => m is { Misses: 0, Ransom: 0 };

    private List<CampaignModel> ForceOf(CampaignSide side) => [.. side.Models.Where(m => MayFight(m) && !m.Benched)];

    private WarbandRoster ForceRoster(CampaignSide side)
    {
        var force = ForceOf(side).Select(m => ToRoster(m, match: true)).ToList();
        var check = Check(side, force);
        return Whole(side, force) with { BudgetDucats = Math.Max(check.Ducats, 1), BudgetGlory = check.Glory };
    }

    public CampaignForce Force(CampaignSide side)
    {
        var force = ForceOf(side);
        var (ducats, threshold) = (force.Sum(m => CostOf(side, m).Ducats), Threshold(side));
        string? Problem()
        {
            if (force.Count == 0)
                return "no one to fight";
            if (force.Count > Strength)
                return $"{force.Count} models, {Strength} may fight";
            if (ducats > threshold)
                return $"{ducats - threshold} ducats over the limit";
            var care = force.Count(m => m.Injuries.Contains("costly-care")) * CampaignTables.CareCost;
            if (care > side.Ducats)
                return $"Costly Care needs {care} ducats";
            var ready = MatchReadiness.Check(ForceRoster(side), FactionOf(side), _catalogue);
            return ready.RosterProblems.Concat(ready.Refused).FirstOrDefault() is { } first ? Named(force, first) : null;
        }
        string Named(List<CampaignModel> models, string problem)
        {
            // The validator numbers the force's models; the player knows them by title.
            for (var i = models.Count; i > 0; i--)
                if (problem.StartsWith($"model {i},", StringComparison.Ordinal))
                    return $"{Title(side, models[i - 1])}: {Plain(problem)}";
            return problem;
        }
        return new(ducats, threshold, force.Count, Strength, Problem());
    }

    public bool Ready => !Over && State.Sides.All(s => s.Step == "camp" && Force(s).Problem is null);

    public IReadOnlyList<string> ScenarioChoices => Over ? [] : CampaignTables.Scenarios(State.Played + 1, State.Length);

    private void RollScenario()
    {
        (State.Map, State.Chooser) = ("", -1);
        var table = ScenarioChoices;
        if (table.Count == 0)
        {
            State.Scenario = "";
            return;
        }
        var roll = table.Count == 1 ? 1 : Roll(6);
        if (roll > table.Count)
        {
            // A 6 is a choice, for whoever has won less.
            State.Chooser = State.Sides[0].Wins == State.Sides[1].Wins ? Roll(2) - 1 : State.Sides[0].Wins < State.Sides[1].Wins ? 0 : 1;
            roll = 1;
        }
        State.Scenario = table[roll - 1];
    }

    public string? ChooseScenario(string id)
    {
        if (!ScenarioChoices.Contains(id))
            return "that scenario is not on this match's table";
        (State.Scenario, State.Map) = (id, "");
        return null;
    }

    // The two forces as roster files for a hot-seat match; a match left half-way is simply begun again.
    public (string One, string Two)? BeginMatch()
    {
        if (!Ready)
            return null;
        foreach (var side in State.Sides)
            side.Fighting = [.. ForceOf(side).Select(m => m.Id)];
        State.Ticket = $"{State.Played + 1}-{State.Rolls}";
        return (ForceRoster(State.Sides[0]).ToJson(indented: false), ForceRoster(State.Sides[1]).ToJson(indented: false));
    }

    // ---- After the match ----

    public string? Report(string ticket, CampaignReport report)
    {
        if (State.Ticket.Length == 0 || ticket != State.Ticket)
            return "that match is already counted";
        State.Ticket = "";
        var points = new List<int>();
        for (var i = 0; i < 2; i++)
        {
            var gained = report.Winner < 0 ? CampaignTables.DrawPoints : report.Winner == i ? CampaignTables.WinPoints : CampaignTables.LossPoints;
            State.Sides[i].Points += gained;
            points.Add(gained);
        }
        State.History.Add(new CampaignMatch { Scenario = State.Scenario, Winner = report.Winner, Points = points });
        State.Played++;
        for (var i = 0; i < 2; i++)
        {
            State.Sides[i].Won = report.Winner == i;
            State.Sides[i].Wins += report.Winner == i ? 1 : 0;
            Aftermath(i, report);
        }
        RollScenario();
        return null;
    }

    private void Aftermath(int index, CampaignReport report)
    {
        var side = State.Sides[index];
        side.News = [];
        // What reinforcements did not use is gone.
        if (side.Reinforcing)
            side.Ducats = 0;
        side.Reinforcing = false;
        side.Dice = [];
        var fought = side.Fighting.Select(id => side.Models.FirstOrDefault(m => m.Id == id)).ToList();
        side.Fighting = [];
        foreach (var kit in side.Arsenal)
            kit.Fresh = false;
        foreach (var m in side.Models)
        {
            (m.Fresh, m.FreshUpgrades, m.Deed) = (false, [], false);
            m.Fought = fought.Contains(m);
            foreach (var kit in m.Kit)
                kit.Fresh = false;
            // A captive nobody paid for never comes back; one who sat the match out has recovered.
            if (!m.Fought && m.Misses > 0)
                m.Misses--;
            if (m.Fought && m.Injuries.Contains("costly-care"))
                side.Ducats = Math.Max(0, side.Ducats - CampaignTables.CareCost);
        }
        foreach (var captive in side.Models.Where(m => m.Ransom > 0).ToList())
            Lose(side, captive, "was never ransomed.", keepKit: false);

        foreach (var deed in report.Deeds.Where(d => d.Side == index))
        {
            side.Glory++;
            var hero = deed.Model >= 0 && deed.Model < fought.Count ? fought[deed.Model] : null;
            if (hero is not null)
                hero.Deed = true;
            side.News.Add($"{(hero is null ? "The warband" : Title(side, hero))} earned {deed.Name}: 1 Glory.");
        }
        // The names stand still while models are lost, so "Yeoman 2" is the same model all the way through.
        var titles = side.Models.ToDictionary(m => m.Id, m => Title(side, m));
        var fallen = report.OutOfAction[index].Where(i => i >= 0 && i < fought.Count).Select(i => fought[i]).OfType<CampaignModel>().ToList();
        foreach (var m in fought.OfType<CampaignModel>().Where(m => m.Skills.Contains("glory-hound") && !fallen.Contains(m)))
        {
            side.Glory++;
            side.News.Add($"{titles[m.Id]}, Glory Hound: 1 Glory.");
        }
        if (Over)
            return;
        foreach (var m in fallen)
            Trauma(side, m, titles[m.Id]);
        foreach (var m in side.Models.Where(m => m.Injuries.Contains("shell-shock")))
            m.Shaken = Roll(6) <= 2;

        side.PromotionDice = 1 + report.Deeds.Count(d => d.Side == index) + side.Models.Count(m => m.Skills.Contains("show-off"));
        side.Step = "promote";
        if (!side.Models.Any(m => MayPromote(side, m)))
            EndPromotions(side);
    }

    private void Lose(CampaignSide side, CampaignModel m, string how, bool keepKit, string? title = null)
    {
        side.News.Add($"{title ?? Title(side, m)} {how}");
        side.Models.Remove(m);
        if (keepKit)
            Store(side, m, m.Kit);
    }

    // Battlekit back into the arsenal; a piece only this unit can buy goes with it.
    private void Store(CampaignSide side, CampaignModel m, IEnumerable<CampaignKit> kit)
    {
        foreach (var k in kit.ToList())
        {
            m.Kit.Remove(k);
            if (Movable(side, m, k))
                side.Arsenal.Add(k);
        }
    }

    // A piece a unit gets at its own price stays with it, or it could be passed on for more than it cost.
    private bool Movable(CampaignSide side, CampaignModel m, CampaignKit k) =>
        k.Free || EntryOf(side, m).Prices.All(p => p.Kit != k.Id) && PriceOf(side, null, k.Id) is not null;

    private void Trauma(CampaignSide side, CampaignModel m, string title)
    {
        if (!IsElite(side, m))
        {
            if (Roll(6) <= 2)
                Lose(side, m, "died of wounds.", keepKit: false, title);
            return;
        }
        var again = m.Skills.Contains("only-a-scratch");
        for (var tries = 0; tries < 200; tries++)
        {
            var code = Roll(6) * 10 + Roll(6);
            if (again && code <= 36)
            {
                again = false;
                continue;
            }
            if (code is 25 or 33)
                continue;
            if (code == 11)
            {
                Lose(side, m, "died of wounds.", keepKit: false, title);
                return;
            }
            if (code == 12)
            {
                m.Ransom = Math.Max(1, (CostOf(side, m).Ducats + 1) / 2);
                side.News.Add($"{title} was captured. The enemy wants {m.Ransom} ducats.");
                return;
            }
            if (code == 36)
            {
                m.Kit.Clear();
                side.News.Add($"{title} was robbed of all battlekit.");
                return;
            }
            if (code == 65)
            {
                var xp = Roll(3);
                Learn(side, m, xp);
                side.News.Add($"{title} survived against the odds: {xp} XP.");
                return;
            }
            if (code == 35)
            {
                m.Misses = 1;
                side.News.Add($"{title} misses the next match and is scarred.");
                Scar(side, m, title);
                return;
            }
            if (!CampaignTables.Injuries.TryGetValue(code, out var injury))
            {
                side.News.Add($"{title} recovered.");
                return;
            }
            if (m.Injuries.Contains(injury))
            {
                if (injury != "lost-eye")
                    continue;
                Lose(side, m, "lost the other eye and goes home.", keepKit: true, title);
                return;
            }
            m.Injuries.Add(injury);
            side.News.Add($"{title}: {CampaignMarks.Of(injury).Name}.");
            if (injury == "torn-muscle")
                m.Kit.RemoveAll(k => _catalogue.Find(KitRef.Split(k.Id).Kit)!.Keywords.Any(w => w.Id == "HEAVY"));
            if (injury == "lost-arm")
                OneArm(side, m);
            if (CampaignTables.Scars(injury))
                Scar(side, m, title);
            return;
        }
    }

    private void OneArm(CampaignSide side, CampaignModel m)
    {
        CatalogueEntry Of(CampaignKit k) => _catalogue.Find(KitRef.Split(k.Id).Kit)!;
        var held = m.Kit.Where(k => CampaignMarks.InHand(Of(k))).ToList();
        var kept = held.FirstOrDefault(k => Of(k).Hands is not 2);
        Store(side, m, held.Where(k => k != kept));
    }

    public static int ScarLimit(CampaignModel m) => CampaignTables.MaximumScars + (m.Skills.Contains("war-luck") ? 1 : 0);

    private void Scar(CampaignSide side, CampaignModel m, string title)
    {
        if (++m.Scars >= ScarLimit(m))
            Lose(side, m, "has one scar too many and goes home.", keepKit: true, title);
    }

    // ---- Promotions and experience ----

    private int Elites(CampaignSide side) => side.Models.Count(m => IsElite(side, m));

    private int MostElites(CampaignSide side) => RosterValidator.MaximumElites + (side.Models.Any(m => m.Skills.Contains(CampaignMarks.BadCompany)) ? 1 : 0);

    // A promotion die goes to a trooper who fought, or to an ELITE whose Head Wound keeps it from learning.
    public bool MayPromote(CampaignSide side, CampaignModel m) => side.Step == "promote" && side.PromotionDice > 0 && m.Fought && MayFight(m)
        && (m.Injuries.Contains("head-wound") || !IsElite(side, m) && CampaignTables.MayBePromoted(EntryOf(side, m)) && Elites(side) < MostElites(side));

    public string? Promote(int side, int model)
    {
        var s = State.Sides[side];
        if (s.Models.FirstOrDefault(x => x.Id == model) is not { } m || !MayPromote(s, m))
            return "it cannot be promoted";
        s.PromotionDice--;
        var title = Title(s, m);
        var sure = s.FailedPromotions >= CampaignTables.FailsUntilSure;
        var die = sure ? 6 : Roll(6);
        if (die < 6)
        {
            s.FailedPromotions++;
            s.News.Add($"{title} rolled {die}: no promotion.");
        }
        else
        {
            s.FailedPromotions = 0;
            if (m.Injuries.Remove("head-wound"))
                s.News.Add($"{title} is over the Head Wound.");
            else
            {
                m.Promoted = true;
                s.News.Add($"{title} is now an ELITE.");
            }
        }
        if (!s.Models.Any(x => MayPromote(s, x)))
            EndPromotions(s);
        return null;
    }

    public string? EndPromotions(int side)
    {
        if (State.Sides[side].Step != "promote")
            return "promotions are over";
        EndPromotions(State.Sides[side]);
        return null;
    }

    private void EndPromotions(CampaignSide side)
    {
        side.PromotionDice = 0;
        side.Step = "explore";
        foreach (var m in side.Models.Where(m => m.Fought).ToList())
            Learn(side, m, m.Deed ? 2 : 1);
        foreach (var teller in side.Models.Where(m => m.Skills.Contains("war-stories")).ToList())
            TwoLearn(side, teller);
    }

    // Two other ELITES gain 1 XP: those with the least.
    private void TwoLearn(CampaignSide side, CampaignModel? teller)
    {
        foreach (var m in side.Models.Where(m => m != teller && Learns(side, m)).OrderBy(m => m.Xp).ThenBy(m => m.Id).Take(2).ToList())
            Learn(side, m, 1);
    }

    private bool Learns(CampaignSide side, CampaignModel m) => IsElite(side, m) && !CampaignTables.IsMercenary(EntryOf(side, m)) && !m.Injuries.Contains("head-wound");

    private void Learn(CampaignSide side, CampaignModel m, int xp)
    {
        if (Learns(side, m))
            m.Xp = Math.Min(m.Xp + xp, CampaignTables.MostXp(EntryOf(side, m)));
    }

    // ---- Skills ----

    public int SkillsOwed(CampaignModel m) => OpenTables(m).Count == 0 && m.Offers.Count == 0 ? 0 : Math.Max(0, CampaignTables.SkillAt.Count(x => x <= m.Xp) - m.Advances);

    // The tables that still have something for this model, less the one just picked.
    public IReadOnlyList<string> OpenTables(CampaignModel m) =>
        [.. CampaignTables.Skills.Where(t => !m.Tables.Contains(t.Id) && t.Skills.Values.Any(s => !m.Skills.Contains(s))).Select(t => t.Id)];

    // Picks a table; with two picked (or the last one left) each is rolled and offers its skill.
    public string? PickTable(int side, int model, string table)
    {
        if (State.Sides[side].Models.FirstOrDefault(x => x.Id == model) is not { } m || SkillsOwed(m) == 0 || m.Offers.Count > 0 || !OpenTables(m).Contains(table))
            return "it cannot roll on that table";
        m.Tables.Add(table);
        if (m.Tables.Count == 2 || OpenTables(m).Count == 0)
        {
            m.Offers = [.. m.Tables.SelectMany(t => RollSkill(m, CampaignTables.Skills.First(s => s.Id == t).Skills)).Distinct()];
            m.Tables = [];
        }
        return null;
    }

    private List<string> RollSkill(CampaignModel m, IReadOnlyDictionary<int, string> table)
    {
        var free = table.Where(t => !m.Skills.Contains(t.Value)).OrderBy(t => t.Key).ToList();
        var roll = Roll(6) + Roll(6);
        if (roll is 2 or 12)
            return [.. free.Select(t => t.Value)];
        return [(free.LastOrDefault(t => t.Key <= roll) is { Value: not null } lower ? lower : free.First()).Value];
    }

    public string? TakeSkill(int side, int model, string skill)
    {
        if (State.Sides[side].Models.FirstOrDefault(x => x.Id == model) is not { } m || !m.Offers.Contains(skill))
            return "that skill was not rolled";
        m.Skills.Add(skill);
        m.Advances++;
        m.Offers = [];
        return null;
    }

    // ---- Exploring or reinforcing ----

    public IReadOnlyList<string> ExplorationTables => CampaignTables.ExplorationTables(State.Played);

    public int ExplorationDice(CampaignSide side) =>
        CampaignTables.ExplorationDice(State.Played) + side.ExtraDice + side.Models.Count(m => m.Skills.Contains("scavenger"));

    public string? Explore(int side, string table)
    {
        var s = State.Sides[side];
        if (s.Step != "explore" || !ExplorationTables.Contains(table))
            return "it cannot explore there now";
        s.Table = table;
        s.Dice = [.. Enumerable.Range(0, ExplorationDice(s)).Select(_ => Roll(6))];
        s.Rerolled = [];
        s.Rerolls = 1 + (s.Won ? 1 : 0) + s.Models.Count(m => m.Skills.Contains("high-friends"));
        s.Step = "reroll";
        return null;
    }

    public string? RerollDie(int side, int die)
    {
        var s = State.Sides[side];
        if (s.Step != "reroll" || s.Rerolls == 0 || die < 0 || die >= s.Dice.Count || s.Rerolled.Contains(die))
            return "that die stays";
        s.Rerolls--;
        s.Rerolled.Add(die);
        s.Dice[die] = Roll(6);
        return null;
    }

    public CampaignTables.Place? PlaceAt(CampaignSide side) =>
        CampaignTables.Places.FirstOrDefault(p => p.Table == side.Table && p.Total == side.Dice.Sum() && !side.Places.Contains(p.Id));

    public int LootOf(CampaignSide side) => side.Dice.Sum() * 10 + side.LootBonus;

    public string? KeepDice(int side)
    {
        var s = State.Sides[side];
        if (s.Step != "reroll")
            return "there are no dice to keep";
        s.Ducats += LootOf(s);
        s.News.Add($"Exploring brought {LootOf(s)} ducats.");
        (s.Pick, s.Picks) = ("", 0);
        s.Step = PlaceAt(s) is null ? "camp" : "found";
        return null;
    }

    // An offer of battlekit that this warband's armoury does not know is no offer.
    public bool Offered(CampaignSide side, CampaignTables.Offer offer) =>
        !offer.Effect.StartsWith("give:", StringComparison.Ordinal) || Known(side, offer.Effect.Split('+')[0].Split(':')[1]).Any();

    private IEnumerable<string> Known(CampaignSide side, string kit) => kit.Split(',').Where(k => Lists(side).Armoury.Any(a => a.Kit == k && a.From is null));

    public string? TakeOffer(int side, int offer)
    {
        var s = State.Sides[side];
        if (s.Step != "found" || s.Pick.Length > 0 || PlaceAt(s) is not { } place || offer < 0 || offer >= place.Offers.Count || !Offered(s, place.Offers[offer]))
            return "there is nothing to take";
        foreach (var effect in place.Offers[offer].Effect.Split('+'))
        {
            var words = effect.Split(':');
            var n = words.Length > 1 && int.TryParse(words[1], out var number) ? number : 0;
            switch (words[0])
            {
                case "ducats":
                    s.Ducats += n;
                    break;
                case "glory":
                    s.Glory += n;
                    break;
                case "xp":
                    TwoLearn(s, null);
                    break;
                case "die":
                    s.ExtraDice++;
                    break;
                case "loot":
                    s.LootBonus += n;
                    break;
                case "hoard":
                    var hoard = Enumerable.Range(0, 6).Sum(_ => Roll(6)) * 10;
                    s.Ducats += hoard;
                    s.News.Add($"{place.Name}: {hoard} ducats.");
                    break;
                case "honours":
                    var honours = 3 + Roll(3);
                    s.Glory += honours;
                    s.News.Add($"{place.Name}: {honours} Glory.");
                    break;
                case "points":
                    var points = Roll(3);
                    s.Points += points;
                    s.News.Add($"{place.Name}: {points} campaign points.");
                    break;
                case "trade":
                    var traded = Math.Min(n, s.Glory);
                    s.Glory -= traded;
                    s.Points += traded;
                    break;
                case "give":
                    s.Arsenal.AddRange(Known(s, words[1]).Select(k => new CampaignKit { Id = k, Free = true }));
                    break;
                case "maybe":
                    s.Arsenal.AddRange(Known(s, words[1]).Where(_ => Roll(6) >= 4).Select(k => new CampaignKit { Id = k, Free = true }));
                    break;
                case "pick":
                    (s.Pick, s.PickBudget, s.Picks) = (words[1], int.Parse(words[3], System.Globalization.CultureInfo.InvariantCulture), int.Parse(words[4], System.Globalization.CultureInfo.InvariantCulture));
                    break;
            }
        }
        if (s.Pick.Length == 0 || PickChoices(s).Count == 0)
            LeavePlace(side);
        return null;
    }

    // What may be picked at the place found: battlekit, a unit or one of the warband's models, by id.
    public IReadOnlyList<(string Id, string Text)> PickChoices(CampaignSide side)
    {
        if (side.Step != "found" || side.Pick.Length == 0 || side.Picks == 0)
            return [];
        var (entries, armoury) = Lists(side);
        switch (side.Pick)
        {
            case "recruit":
                return [.. entries.Where(e => !e.HasKeyword("ELITE") && !CampaignTables.IsMercenary(e) && e.Cost is { Currency: Currency.Ducats } c && c.Amount <= side.PickBudget
                    && NewProblem(side, null, new RosterModel(e.Id, null, [], [])) is null).Select(e => (e.Id, e.Name))];
            case "drill":
                return [.. side.Models.Where(m => m.Skills.Count > 0).Select(m => ($"{m.Id}", $"{Title(side, m)}: {CampaignMarks.Of(m.Skills[^1]).Name}"))];
            case "scar":
                return [.. side.Models.Where(m => m.Scars > 0).Select(m => ($"{m.Id}", Title(side, m)))];
            case "injury":
                return [.. side.Models.SelectMany(m => m.Injuries.Where(CampaignTables.Scars).Select(i => ($"{m.Id}:{i}", $"{Title(side, m)}: {CampaignMarks.Of(i).Name}")))];
            default:
                return [.. armoury.Where(a => a.From is null && a.Cost is { Currency: Currency.Ducats } c && c.Amount <= side.PickBudget && c.Amount <= MostEach(side)
                        && _catalogue.Find(a.Kit) is { CampaignOnly: false } kit && Fits(side.Pick, kit) && side.Models.Any(m => Playable(side, m, a.Kit)))
                    .Select(a => (a.Kit, $"{KitName(a.Kit)}, {a.Cost!.Amount} ducats")).Distinct()];
        }
    }

    // The dearest single piece the place allows (the offer's second number).
    private int MostEach(CampaignSide side) => PlaceAt(side) is { } place
        ? place.Offers.SelectMany(o => o.Effect.Split('+')).Where(e => e.StartsWith("pick:" + side.Pick + ":", StringComparison.Ordinal)).Select(e => int.Parse(e.Split(':')[2], System.Globalization.CultureInfo.InvariantCulture)).FirstOrDefault()
        : 0;

    private static bool Fits(string pick, CatalogueEntry kit) => pick switch
    {
        "heavy" => kit.Keywords.Any(k => k.Id == "HEAVY"),
        "equipment" => kit.Category == KitCategory.Equipment,
        "ranged" => kit.Category == KitCategory.Ranged,
        "rifle" => kit is { Category: KitCategory.Ranged, Hands: 2, RangeInches: >= 24 },
        _ => true,
    };

    public string? TakePick(int side, string id)
    {
        var s = State.Sides[side];
        if (PickChoices(s).All(c => c.Id != id))
            return "that is not on offer";
        CampaignModel Named(string text) => s.Models.First(m => m.Id == int.Parse(text, System.Globalization.CultureInfo.InvariantCulture));
        switch (s.Pick)
        {
            case "recruit":
                s.Models.Add(new CampaignModel { Id = s.NextModel++, Entry = id });
                s.News.Add($"{Lists(s).Models.First(e => e.Id == id).Name} joined.");
                break;
            case "drill":
                var pupil = Named(id);
                pupil.Skills.RemoveAt(pupil.Skills.Count - 1);
                pupil.Advances = Math.Max(0, pupil.Advances - 1);
                (pupil.Tables, pupil.Offers) = ([], []);
                break;
            case "scar":
                Named(id).Scars--;
                break;
            case "injury":
                var hurt = Named(id.Split(':')[0]);
                hurt.Injuries.Remove(id.Split(':')[1]);
                hurt.Scars = Math.Max(0, hurt.Scars - 1);
                hurt.Shaken &= hurt.Injuries.Contains("shell-shock");
                break;
            default:
                s.Arsenal.Add(new CampaignKit { Id = id, Free = true });
                s.PickBudget -= PriceOf(s, null, id)!.Amount;
                break;
        }
        s.Picks--;
        if (PickChoices(s).Count == 0)
            LeavePlace(side);
        return null;
    }

    public string? LeavePlace(int side)
    {
        var s = State.Sides[side];
        if (s.Step != "found")
            return "there is no place to leave";
        if (PlaceAt(s) is { } place)
        {
            s.News.Add($"Found: {place.Name}.");
            s.Places.Add(place.Id);
        }
        (s.Pick, s.Picks, s.PickBudget, s.Step) = ("", 0, 0, "camp");
        return null;
    }

    // Reinforcements in place of exploring: the arsenal and strongbox are given up, and the warband is brought to the
    // next match's limit with new models only.
    public int ReinforcementMoney(CampaignSide side) => Math.Max(0, Threshold(side) - side.Models.Sum(m => CostOf(side, m).Ducats));

    public string? Reinforce(int side)
    {
        var s = State.Sides[side];
        if (s.Step != "explore")
            return "it is too late for reinforcements";
        s.Ducats = ReinforcementMoney(s);
        s.Arsenal = [];
        s.Reinforcing = true;
        s.Glory += Budget(FactionOf(s), s.Variant).Glory > 0 ? 4 : 0;
        s.Step = "camp";
        return null;
    }

    // ---- The camp ----

    private (CampaignSide Side, string? Problem) Camp(int side)
    {
        var s = State.Sides[side];
        return (s, Over ? "the campaign is over" : s.Step != "camp" ? "finish the steps after the match first" : null);
    }

    private static string? Pay(CampaignSide side, Cost? cost)
    {
        if (cost is null)
            return "it has no price yet";
        if (cost.Currency == Currency.Ducats ? side.Ducats < cost.Amount : side.Glory < cost.Amount)
            return cost.Currency == Currency.Ducats ? "not enough ducats" : "not enough Glory";
        Earn(side, cost, -1);
        return null;
    }

    private static void Earn(CampaignSide side, Cost? cost, int times = 1)
    {
        if (cost is { Currency: Currency.Ducats })
            side.Ducats += times * cost.Amount;
        else if (cost is not null)
            side.Glory += times * cost.Amount;
    }

    public string? HireProblem(CampaignSide side, ModelEntry entry, IReadOnlyList<string>? before = null) =>
        NewProblem(side, null, new RosterModel(entry.Id, null, [], []), before) ?? (entry.Cost is { } c && (c.Currency == Currency.Ducats ? side.Ducats : side.Glory) >= c.Amount ? null : entry.Cost?.Currency == Currency.Glory ? "not enough Glory" : "not enough ducats");

    public IReadOnlyList<ModelEntry> Entries(CampaignSide side) => Lists(side).Models;

    public string? Hire(int side, string entry)
    {
        var (s, wrong) = Camp(side);
        if (wrong is not null)
            return wrong;
        if (Lists(s).Models.FirstOrDefault(e => e.Id == entry) is not { } e)
            return "its list has no such unit";
        if (HireProblem(s, e) is { } problem)
            return problem;
        Pay(s, e.Cost);
        s.Models.Add(new CampaignModel { Id = s.NextModel++, Entry = entry, Fresh = true });
        return null;
    }

    // A model may leave: hired just now, at its full price; with two scars, honourably; its battlekit stays either way.
    public bool MayRetire(CampaignModel m) => m.Fresh || m.Scars >= CampaignTables.MaximumScars - 1;

    public string? Retire(int side, int model)
    {
        var (s, wrong) = Camp(side);
        if (wrong is not null || s.Models.FirstOrDefault(x => x.Id == model) is not { } m || !MayRetire(m))
            return wrong ?? "only a model with two scars may retire";
        foreach (var upgrade in m.FreshUpgrades)
            Earn(s, EntryOf(s, m).Upgrades.First(u => u.Id == upgrade).Cost);
        // What was bought for it just now and cannot be passed on is refunded with it.
        foreach (var kit in m.Kit.Where(k => k.Fresh && !Movable(s, m, k)))
            Earn(s, PriceOf(s, EntryOf(s, m), kit.Id));
        if (m.Fresh)
            Earn(s, EntryOf(s, m).Cost);
        Store(s, m, m.Kit);
        s.Models.Remove(m);
        return null;
    }

    public string? PayRansom(int side, int model)
    {
        var (s, wrong) = Camp(side);
        if (wrong is not null || s.Models.FirstOrDefault(x => x.Id == model) is not { Ransom: > 0 } m)
            return wrong ?? "it is not a captive";
        if (s.Reinforcing)
            return "reinforcement money only hires";
        if (Pay(s, new Cost(m.Ransom, Currency.Ducats)) is { } problem)
            return problem;
        m.Ransom = 0;
        return null;
    }

    public string? Bench(int side, int model)
    {
        var (s, wrong) = Camp(side);
        if (wrong is not null || s.Models.FirstOrDefault(x => x.Id == model) is not { } m)
            return wrong ?? "it is gone";
        m.Benched = !m.Benched;
        return null;
    }

    public string? Rename(int side, int model, string name)
    {
        if (State.Sides[side].Models.FirstOrDefault(x => x.Id == model) is not { } m)
            return "it is gone";
        name = new string([.. name.Where(c => !char.IsControl(c))]).Trim();
        m.Name = name.Length > 40 ? name[..40].TrimEnd() : name;
        return null;
    }

    // The battlekit this model could buy, cheap checks only: its own list, played in matches, not for campaigns' unbuilt pieces.
    public IReadOnlyList<string> Shop(CampaignSide side, CampaignModel m)
    {
        var entry = EntryOf(side, m);
        var (_, armoury) = Lists(side);
        var groups = FactionOf(side).GroupsFor(side.Variant);
        bool Offered(ArmouryItem a) => a.Group is not { } g || groups.FirstOrDefault(x => x.Id == g)?.NeedsUpgrade is not { } needed || m.Upgrades.Contains(needed);
        IEnumerable<string> ids = entry.Access switch
        {
            KitAccess.Armoury => armoury.Where(a => a.From is null).Select(a => a.Kit).Concat(entry.Prices.Select(p => p.Kit)).Distinct()
                .Concat(armoury.Where(a => a.From is not null && Offered(a)).Select(a => a.Ref)),
            KitAccess.Listed => entry.Listed,
            _ => [],
        };
        return [.. ids.Where(id => PriceOf(side, entry, id) is not null && Playable(side, m, id))];
    }

    // Why this model cannot have this piece (its price aside).
    public string? FitProblem(CampaignSide side, CampaignModel m, string kit, IReadOnlyList<string>? before = null)
    {
        var after = ToRoster(m);
        return Playable(side, m, kit) ? NewProblem(side, m, after with { Kit = [.. after.Kit, kit] }, before) : "the game cannot play it on this model";
    }

    public string? BuyProblem(CampaignSide side, CampaignModel m, string kit, IReadOnlyList<string>? before = null)
    {
        if (side.Reinforcing && !m.Fresh)
            return "reinforcement money only hires";
        if (PriceOf(side, EntryOf(side, m), kit) is not { } cost)
            return "it is not sold to this model";
        if ((cost.Currency == Currency.Ducats ? side.Ducats : side.Glory) < cost.Amount)
            return cost.Currency == Currency.Ducats ? "not enough ducats" : "not enough Glory";
        // A Limit counts what lies in the arsenal too.
        if (Lists(side).Armoury.FirstOrDefault(a => a.Ref == kit)?.Limit is { } most
            && side.Arsenal.Concat(side.Models.SelectMany(o => o.Kit)).Count(k => k.Id == kit) >= most)
            return $"limit {most}";
        return FitProblem(side, m, kit, before);
    }

    public string? Buy(int side, int model, string kit)
    {
        var (s, wrong) = Camp(side);
        if (wrong is not null || s.Models.FirstOrDefault(x => x.Id == model) is not { } m)
            return wrong ?? "it is gone";
        if (!Shop(s, m).Contains(kit))
            return "it is not sold to this model";
        if (BuyProblem(s, m, kit) is { } problem)
            return problem;
        Pay(s, PriceOf(s, EntryOf(s, m), kit));
        m.Kit.Add(new CampaignKit { Id = kit, Fresh = true });
        return null;
    }

    public string? Give(int side, int model, int piece)
    {
        var (s, wrong) = Camp(side);
        if (wrong is not null || s.Models.FirstOrDefault(x => x.Id == model) is not { } m || piece < 0 || piece >= s.Arsenal.Count)
            return wrong ?? "it is gone";
        if (FitProblem(s, m, s.Arsenal[piece].Id) is { } problem)
            return problem;
        m.Kit.Add(s.Arsenal[piece]);
        s.Arsenal.RemoveAt(piece);
        return null;
    }

    public bool MayStore(CampaignSide side, CampaignModel m, CampaignKit kit) => Movable(side, m, kit);

    public string? StorePiece(int side, int model, int piece)
    {
        var (s, wrong) = Camp(side);
        if (wrong is not null || s.Models.FirstOrDefault(x => x.Id == model) is not { } m || piece < 0 || piece >= m.Kit.Count)
            return wrong ?? "it is gone";
        if (!Movable(s, m, m.Kit[piece]))
            return "it was made for this unit";
        Store(s, m, [m.Kit[piece]]);
        return null;
    }

    // What a piece sells for: half its price rounded up, all of it when bought in this camp. model: who carries it, or null.
    public Cost? SaleOf(CampaignSide side, CampaignModel? m, CampaignKit kit)
    {
        if (side.Reinforcing && !kit.Fresh)
            return null;
        var cost = PriceOf(side, m is null ? null : EntryOf(side, m), kit.Id);
        return cost is null ? null : kit.Fresh ? cost : cost with { Amount = (cost.Amount + 1) / 2 };
    }

    public string? Sell(int side, int model, int piece)
    {
        var (s, wrong) = Camp(side);
        var m = s.Models.FirstOrDefault(x => x.Id == model);
        var pile = model == 0 ? s.Arsenal : m?.Kit;
        if (wrong is not null || pile is null || piece < 0 || piece >= pile.Count)
            return wrong ?? "it is gone";
        if (SaleOf(s, m, pile[piece]) is not { } price)
            return "nobody buys it";
        Earn(s, price);
        pile.RemoveAt(piece);
        return null;
    }

    public string? UpgradeProblem(CampaignSide side, CampaignModel m, Upgrade upgrade)
    {
        if (side.Reinforcing && !m.Fresh)
            return "reinforcement money only hires";
        var after = ToRoster(m);
        after = after with { Upgrades = [.. after.Upgrades, upgrade.Id] };
        return NewProblem(side, m, after)
            ?? (MatchReadiness.Check(Whole(side, [after with { Kit = [] }]), FactionOf(side), _catalogue).Refused.Count > RefusalCount(side, m, "") ? "the game cannot play it yet" : null)
            ?? (upgrade.Cost is { } c && (c.Currency == Currency.Ducats ? side.Ducats : side.Glory) >= c.Amount ? null : upgrade.Cost?.Currency == Currency.Glory ? "not enough Glory" : "not enough ducats");
    }

    // Buys an upgrade, or takes back one bought in this camp.
    public string? ToggleUpgrade(int side, int model, string id)
    {
        var (s, wrong) = Camp(side);
        if (wrong is not null || s.Models.FirstOrDefault(x => x.Id == model) is not { } m || EntryOf(s, m).Upgrades.FirstOrDefault(u => u.Id == id) is not { } upgrade)
            return wrong ?? "it is gone";
        if (m.Upgrades.Contains(id))
        {
            if (!m.FreshUpgrades.Remove(id))
                return "an upgrade stays with its model";
            m.Upgrades.Remove(id);
            Earn(s, upgrade.Cost);
            return null;
        }
        if (UpgradeProblem(s, m, upgrade) is { } problem)
            return problem;
        Pay(s, upgrade.Cost);
        m.Upgrades.Add(id);
        m.FreshUpgrades.Add(id);
        return null;
    }

    // ---- The end ----

    // Who won: the most campaign points, then the final battle; -1 when even that was drawn, null while it goes on.
    public int? Winner => !Over ? null
        : State.Sides[0].Points != State.Sides[1].Points ? State.Sides[0].Points > State.Sides[1].Points ? 0 : 1
        : State.History[^1].Winner;
}
