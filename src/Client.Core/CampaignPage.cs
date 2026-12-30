using System.Globalization;
using Roster;
using Rules.Core.State;

namespace Client.Core;

// The campaign screen without drawing (docs/campaign.md), the same way RosterPage is the roster builder. The rules between
// matches are Roster.Campaign's; this class answers the page's actions with a view, turns a finished match into the
// campaign's report, and names scenarios the way a match is created. Saved campaigns are the page's own business.
public sealed class CampaignPage
{
    private readonly RosterBuilder _data = RosterBuilder.Shipped();
    private Campaign? _campaign;
    private string? _message;
    private (int Side, int Model) _open = (-1, 0);

    public sealed record MarkView(string Name, string Rule);

    public sealed record ChoiceView(string Id, string Name);

    public sealed record ScenarioView(string Id, string Name, IReadOnlyList<ChoiceView> Choices, string Chooser, string Create, string Map);

    public sealed record PieceView(int Index, string Name, string Rules, string Sells, bool Found, bool Store, string? Problem);

    public sealed record OfferView(string Id, string Name, string Cost, string Rules, string Category, string? Problem, bool Mercenary = false);

    public sealed record UpgradeView(string Id, string Name, string Cost, string Rules, bool Bought, bool Locked, string? Problem);

    // What can be done with the one model that is open.
    public sealed record OpenView(string Name, IReadOnlyList<PieceView> Kit, IReadOnlyList<string> Included, IReadOnlyList<PieceView> Arsenal,
        IReadOnlyList<OfferView> Shop, IReadOnlyList<UpgradeView> Upgrades, string Retire);

    public sealed record ModelView(int Id, string Title, string Unit, string Cost, bool Elite, int Xp, int NextXp, int Scars, int MostScars,
        IReadOnlyList<MarkView> Skills, IReadOnlyList<MarkView> Injuries, string Kit, IReadOnlyList<string> Arms, bool Fights, bool Benched, int Ransom, bool Misses,
        bool MayPromote, IReadOnlyList<ChoiceView> Tables, IReadOnlyList<MarkView> Offers, IReadOnlyList<string> OfferIds, OpenView? Open);

    public sealed record DiceView(IReadOnlyList<int> Dice, IReadOnlyList<int> Used, int Rerolls, int Loot, string Place);

    public sealed record PlaceView(string Name, IReadOnlyList<ChoiceView> Offers, IReadOnlyList<ChoiceView> Picks, int Left);

    public sealed record SideView(string Name, string List, int Points, int Ducats, int Glory, string Step, IReadOnlyList<string> News,
        int ForceDucats, int Threshold, int ForceModels, int Strength, string? Problem, int PromotionDice, bool SurePromotion,
        IReadOnlyList<ChoiceView> Explore, int ExploreDice, int Reinforcements, bool Reinforcing, DiceView? Dice, PlaceView? Place,
        IReadOnlyList<ModelView> Models, IReadOnlyList<PieceView> Arsenal, IReadOnlyList<OfferView> Hires);

    public sealed record GameView(string Scenario, string Result);

    public sealed record CampaignView(string Id, string Name, int Played, int Length, bool Over, string? Winner, ScenarioView? Next, bool Ready,
        IReadOnlyList<SideView> Sides, IReadOnlyList<GameView> History, string? Message);

    public Campaign? Campaign => _campaign;

    // A new campaign between two saved rosters, or why not. seed: the page's own random number (Client.Core has none).
    public string? New(string id, string name, string rosterOne, string rosterTwo, int length, uint seed)
    {
        var rosters = new List<WarbandRoster>();
        foreach (var text in new[] { rosterOne, rosterTwo })
        {
            if (RosterMatch.PrepareText(text, "").Problem is { } problem)
            {
                return problem;
            }
            rosters.Add(WarbandRoster.Parse(text).Value!);
        }
        name = name.Trim().Length == 0 ? $"{rosters[0].Name} v {rosters[1].Name}" : name.Trim();
        return Take(global::Roster.Campaign.Start(id, name.Length > 60 ? name[..60] : name, rosters[0], rosters[1], length, seed, _data.Catalogue, _data.Lists));
    }

    public string? Load(string text) => Take(global::Roster.Campaign.Parse(text, _data.Catalogue, _data.Lists));

    private string? Take(Checked<Campaign> made)
    {
        if (made.Value is null)
        {
            return Sentence(made.Problems[0]);
        }
        (_campaign, _open, _message) = (made.Value, (-1, 0), null);
        return null;
    }

    public string Text() => _campaign?.ToJson() ?? "";

    // One action of one side (0 or 1). id: what is meant by name; model and index: which model and which piece.
    public void Act(string action, int side = 0, string? id = null, int model = 0, int index = -1)
    {
        if (_campaign is not { } c || side is not (0 or 1))
        {
            return;
        }
        id ??= "";
        var problem = action switch
        {
            "scenario" => c.ChooseScenario(id),
            "map" => Map(c, id),
            "promote" => c.Promote(side, model),
            "promoted" => c.EndPromotions(side),
            "table" => c.PickTable(side, model, id),
            "skill" => c.TakeSkill(side, model, id),
            "explore" => c.Explore(side, id),
            "reinforce" => c.Reinforce(side),
            "reroll" => c.RerollDie(side, index),
            "keep" => c.KeepDice(side),
            "offer" => c.TakeOffer(side, index),
            "pick" => c.TakePick(side, id),
            "leave" => c.LeavePlace(side),
            "hire" => c.Hire(side, id),
            "retire" => c.Retire(side, model),
            "ransom" => c.PayRansom(side, model),
            "bench" => c.Bench(side, model),
            "rename" => c.Rename(side, model, id),
            "buy" => c.Buy(side, model, id),
            "give" => c.Give(side, model, index),
            "store" => c.StorePiece(side, model, index),
            "sell" => c.Sell(side, model, index),
            "upgrade" => c.ToggleUpgrade(side, model, id),
            "open" => null,
            _ => "unknown action",
        };
        _message = problem is null ? null : Sentence(problem);
        if (action == "open")
        {
            _open = _open == (side, model) ? (-1, 0) : (side, model);
        }
        else if (action == "hire" && problem is null)
        {
            _open = (side, c.State.Sides[side].Models[^1].Id);
        }
    }

    private static string? Map(Campaign c, string map)
    {
        c.State.Map = map.StartsWith(MapChoices.GeneratedPrefix, StringComparison.Ordinal) && map.Length <= 60 ? map : "";
        return null;
    }

    private static string Sentence(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..] + (s.EndsWith('.') ? "" : ".");

    // ---- The match ----

    // The name a match of this scenario is created under: guns and blades, on the scenario's own table.
    public static string CreateName(string scenario) => ContentNames.Choices
        .Where(c => c.StartsWith("melee", StringComparison.Ordinal) && !c.EndsWith(ContentNames.TowersSuffix, StringComparison.Ordinal) && ScenarioOf(c) == scenario)
        .MinBy(c => c.Length)!;

    // The campaign's own scenario ids are the names the lists use, without the "the-" two of the map ids carry.
    private static string ScenarioOf(string create) => MapChoices.ScenarioIdOf(create) is var id && id.StartsWith("the-", StringComparison.Ordinal) ? id[4..] : id;

    public static string ScenarioName(string scenario)
    {
        var words = scenario == "claim-no-mans-land" ? "Claim No Man's Land" : scenario == "dont-breathe" ? "Don't Breathe"
            : string.Join(' ', scenario.Split('-').Select(w => w is "for" ? w : char.ToUpperInvariant(w[0]) + w[1..]));
        return scenario is "high-ground" or "great-war" ? "The " + words : words;
    }

    // Starts the next match: its scenario, map and the two forces as roster texts; null when a side is not ready.
    public (string Scenario, string Map, string One, string Two, string Ticket)? Begin() =>
        _campaign is { } c && c.BeginMatch() is { } forces ? (CreateName(c.State.Scenario), c.State.Map, forces.One, forces.Two, c.State.Ticket) : null;

    // Counts a finished match. False when it is not this campaign's match, is not over, or was counted already.
    public bool Finish(string ticket, MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_campaign is not { } c || state.Outcome is not { } outcome)
        {
            return false;
        }
        _open = (-1, 0);
        return c.Report(ticket, ReportOf(outcome.Winner, state)) is null;
    }

    private static CampaignReport ReportOf(Seat? winner, MatchState state)
    {
        static int Side(Seat seat) => seat == Seat.One ? 0 : 1;
        // a1, a2... are the first force in the order it was sent, b1, b2... the second.
        static int Index(ModelId id) => int.TryParse(id.Value.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n - 1 : -1;
        IReadOnlyList<int> Out(Seat seat) => [.. state.Models.Where(m => m.Seat == seat && m.Status == ModelStatus.OutOfAction).Select(m => Index(m.Id)).Order()];
        return new(winner is { } seat ? Side(seat) : -1, [Out(Seat.One), Out(Seat.Two)],
            [.. state.Deeds.Completed.Select(d => new CampaignDeed(Side(d.Seat), d.Model is { } m ? Index(m) : -1, Rules.Core.Deeds.Name(d.Deed)))]);
    }

    // ---- The view ----

    public CampaignView? View()
    {
        if (_campaign is not { } c)
        {
            return null;
        }
        var s = c.State;
        var next = c.Over ? null : new ScenarioView(s.Scenario, ScenarioName(s.Scenario),
            [.. c.ScenarioChoices.Select(id => new ChoiceView(id, ScenarioName(id)))], s.Chooser < 0 ? "" : s.Sides[s.Chooser].Name, CreateName(s.Scenario), s.Map);
        return new(s.Id, s.Name, s.Played, s.Length, c.Over, c.Winner is not { } w ? null : w < 0 ? "" : s.Sides[w].Name, next, c.Ready,
            [Side(c, 0), Side(c, 1)],
            [.. s.History.Select(h => new GameView(ScenarioName(h.Scenario), h.Winner < 0 ? "Draw" : s.Sides[h.Winner].Name))], _message);
    }

    private SideView Side(Campaign c, int index)
    {
        var side = c.State.Sides[index];
        var faction = c.FactionOf(side);
        var force = c.Force(side);
        var before = c.Problems(side);
        var camp = side.Step == "camp" && !c.Over;
        var place = side.Step == "found" ? c.PlaceAt(side) : null;
        return new(side.Name, side.Variant is null ? faction.Name : faction.Variants.First(v => v.Id == side.Variant).Name, side.Points, side.Ducats, side.Glory,
            c.Over ? "" : side.Step, side.News, force.Ducats, force.Threshold, force.Models, force.Strength, force.Problem, side.PromotionDice,
            side.FailedPromotions >= CampaignTables.FailsUntilSure,
            side.Step == "explore" ? [.. c.ExplorationTables.Select(t => new ChoiceView(t, char.ToUpperInvariant(t[0]) + t[1..]))] : [],
            c.ExplorationDice(side), c.ReinforcementMoney(side), side.Reinforcing,
            side.Step == "reroll" ? new DiceView(side.Dice, side.Rerolled, side.Rerolls, c.LootOf(side), c.PlaceAt(side)?.Name ?? "") : null,
            place is null ? null : new PlaceView(place.Name,
                side.Pick.Length > 0 ? [] : [.. place.Offers.Select((o, i) => (o, i)).Where(o => c.Offered(side, o.o)).Select(o => new ChoiceView($"{o.i}", o.o.Text))],
                [.. c.PickChoices(side).Select(p => new ChoiceView(p.Id, p.Text))], side.Picks > 1 ? side.Pick == "any" && side.PickBudget < 999 ? side.PickBudget : side.Picks : 0),
            [.. side.Models.Select(m => Model(c, index, side, m, before, camp))],
            [.. side.Arsenal.Select((k, i) => Piece(c, side, null, k, i))],
            camp ? [.. c.Entries(side).Select(e => (Entry: e, Problem: c.HireProblem(side, e, before)))
                .Where(e => e.Problem is null || e.Problem.StartsWith("not enough", StringComparison.Ordinal))
                .Select(e => new OfferView(e.Entry.Id, e.Entry.Name, RosterBuilder.CostText(e.Entry.Cost), "", "", e.Problem, CampaignTables.IsMercenary(e.Entry)))] : []);
    }

    private ModelView Model(Campaign c, int index, CampaignSide side, CampaignModel m, IReadOnlyList<string> before, bool camp)
    {
        var entry = c.EntryOf(side, m);
        var (ducats, glory) = c.CostOf(side, m);
        var elite = c.IsElite(side, m);
        static MarkView Mark(string id) => new(CampaignMarks.Of(id).Name, CampaignMarks.Of(id).Rule);
        var owed = c.SkillsOwed(m) > 0;
        return new(m.Id, c.Title(side, m), entry.Name, glory == 0 ? $"{ducats}" : ducats == 0 ? $"{glory} Glory" : $"{ducats} + {glory} Glory",
            elite, m.Xp, elite && !CampaignTables.IsMercenary(entry) ? CampaignTables.SkillAt.FirstOrDefault(x => x > m.Xp && x <= CampaignTables.MostXp(entry)) : 0, m.Scars, Campaign.ScarLimit(m),
            [.. m.Skills.Select(Mark)], [.. m.Injuries.Select(Mark), .. m.Shaken ? new[] { new MarkView("Shaken", "Shell Shock: -1 DICE this match.") } : []],
            string.Join(" · ", entry.StartsWith.Concat(m.Kit.Select(k => k.Id)).Select(c.KitName).Concat(m.Upgrades.Select(u => entry.Upgrades.First(x => x.Id == u).Name))),
            MatchReadiness.ArmsIn(c.Catalogue, entry.StartsWith.Concat(m.Kit.Select(k => k.Id))),
            c.MayFight(m) && !m.Benched, m.Benched, m.Ransom, m.Misses > 0, c.MayPromote(side, m),
            owed && m.Offers.Count == 0 ? [.. c.OpenTables(m).Select(t => new ChoiceView(t, CampaignTables.Skills.First(k => k.Id == t).Name))] : [],
            [.. m.Offers.Select(Mark)], m.Offers,
            camp && _open == (index, m.Id) ? Open(c, side, m, entry, before) : null);
    }

    private OpenView Open(Campaign c, CampaignSide side, CampaignModel m, ModelEntry entry, IReadOnlyList<string> before)
    {
        return new(m.Name, [.. m.Kit.Select((k, i) => Piece(c, side, m, k, i))], [.. entry.StartsWith.Select(c.KitName)],
            [.. side.Arsenal.Select((k, i) => Piece(c, side, null, k, i) with { Problem = c.FitProblem(side, m, k.Id, before) }).Where(p => p.Problem is null)],
            [.. c.Shop(side, m).Select(id => (Id: id, Problem: c.BuyProblem(side, m, id, before)))
                .Where(o => o.Problem is null || o.Problem.StartsWith("not enough", StringComparison.Ordinal))
                .Select(o => new OfferView(o.Id, c.KitName(o.Id), RosterBuilder.CostText(c.PriceOf(side, entry, o.Id)), RulesOf(c, o.Id), Entry(c, o.Id).Category.ToString(), o.Problem))],
            [.. entry.Upgrades.Select(u => new UpgradeView(u.Id, u.Name, RosterBuilder.CostText(u.Cost), u.Note ?? "", m.Upgrades.Contains(u.Id),
                m.Upgrades.Contains(u.Id) && !m.FreshUpgrades.Contains(u.Id), m.Upgrades.Contains(u.Id) ? null : c.UpgradeProblem(side, m, u)))],
            !c.MayRetire(m) ? "" : m.Fresh ? "Dismiss" : "Retire");
    }

    private static PieceView Piece(Campaign c, CampaignSide side, CampaignModel? m, CampaignKit k, int index) =>
        new(index, c.KitName(k.Id), RulesOf(c, k.Id), c.SaleOf(side, m, k) is { } price ? RosterBuilder.CostText(price) : "", k.Free, m is not null && c.MayStore(side, m, k), null);

    private static CatalogueEntry Entry(Campaign c, string reference) => c.Catalogue.Find(KitRef.Split(reference).Kit)!;

    private static string RulesOf(Campaign c, string reference) => RosterBuilder.RulesText(Entry(c, reference), null, null);
}
