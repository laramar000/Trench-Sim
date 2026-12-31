namespace Client.Core;

// Web pivot P4: the Build Your Own Roster screen without drawing, the same way PlayScreen is the match screen. It wraps
// RosterBuilder (all the rules about lists, kit and prices stay there) and answers the page's actions with a view the
// page draws. Saved rosters are the page's own business (it keeps their text); this class reads and writes that text.
public sealed class RosterPage
{
    private readonly RosterBuilder _builder = RosterBuilder.Shipped();
    private string? _message;

    public sealed record FactionView(string Id, string Name);

    public sealed record VariantView(string Id, string Name);

    public sealed record EntryView(string Id, string Name, string Cost, string Limit, bool Mercenary);

    public sealed record ModelView(int Index, string Title, string Cost, bool Selected, string Unit, IReadOnlyList<string> Kit, IReadOnlyList<string> Arms, IReadOnlyList<RosterBuilder.AbilityRow> Abilities, bool Mercenary);

    public sealed record KitView(string Id, string Name, string Cost, string Rules, string Category);

    public sealed record CarriedView(int Position, string Name, string Cost);

    public sealed record UpgradeView(string Id, string Name, string Cost, bool Bought, string Rules);

    public sealed record AmmoView(int Index, string Label, bool CanChange);

    public sealed record RosterPageView(
        string Name, string FactionId, string VariantId, string ListName, string Total, string Source,
        int BudgetDucats, int BudgetGlory, bool GloryOn, IReadOnlyList<int> LimitChoices,
        IReadOnlyList<FactionView> Factions, IReadOnlyList<VariantView> Variants, IReadOnlyList<string> Rules,
        IReadOnlyList<EntryView> Entries, IReadOnlyList<ModelView> Models, int Selected, string? SelectedTitle,
        IReadOnlyList<CarriedView> Carried, IReadOnlyList<UpgradeView> Upgrades, IReadOnlyList<AmmoView> Ammunition,
        IReadOnlyList<KitView> Kit, IReadOnlyList<string> Check, IReadOnlyList<string> Match, string? Message, bool Playable);

    public RosterBuilder Builder => _builder;

    public RosterPageView View()
    {
        var b = _builder;
        var selected = b.Selected;
        var models = b.Models;
        var check = b.CheckLines;
        var ready = b.MatchCheck();
        return new RosterPageView(
            b.Name, b.Faction.Id, b.Variant ?? "", b.ListName, b.TotalText, RosterBuilder.SourceNote,
            b.BudgetDucats, b.BudgetGlory, b.GloryOn, b.LimitChoices,
            [.. b.Factions.Select(f => new FactionView(f.Id, f.Name))],
            [.. b.Variants.Select(v => new VariantView(v?.Id ?? "", v is null ? "Standard list" : v.Name))],
            b.RuleLines,
            [.. b.Entries.Select(e => new EntryView(e.Id, e.Name, e.CostText, e.LimitText, e.Mercenary))],
            [.. models.Select(m => new ModelView(m.Index, m.Title, m.CostText, m.Index == selected, m.Unit, b.KitNamesOf(m.Index), b.ArmsOf(m.Index), b.AbilitiesOf(m.Index), m.Mercenary))],
            selected, selected >= 0 && selected < models.Count ? models[selected].Title : null,
            [.. b.Carried.Select(c => new CarriedView(c.Position, c.Name, c.CostText))],
            [.. b.Upgrades.Select(u => new UpgradeView(u.Id, u.Name, u.CostText, u.Bought, u.Rules))],
            [.. b.Ammunition.Select(a => new AmmoView(a.Index, a.GunName is null ? $"{a.Name}: no gun can use it" : $"{a.Name} used for: {a.GunName}", a.Choices > 1))],
            selected < 0 ? [] : [.. b.KitChoices.Select(k => new KitView(k.Id, k.Name, k.CostText, k.Rules, k.Category))],
            check, b.MatchLines, _message, ready.RosterProblems.Count == 0 && ready.Refused.Count == 0);
    }

    // One action from the page: faction, variant, name, add, remove, select, kit, unkit, upgrade, ammo, clear, load (text).
    // Returns null, or the words to show when the action could not be done.
    public string? Act(string action, string? id = null, int index = -1, string? text = null, int ducats = 0, bool glory = false)
    {
        _message = null;
        switch (action)
        {
            case "faction": _builder.ChooseFaction(id ?? ""); break;
            case "variant": _builder.ChooseVariant(string.IsNullOrEmpty(id) ? null : id); break;
            case "limit": _builder.SetLimit(ducats > 0 ? ducats : _builder.BudgetDucats, glory); break;
            case "name": _builder.Name = text ?? ""; break;
            case "add": _builder.Add(id ?? ""); break;
            case "remove": _builder.Remove(index); break;
            case "select": _builder.Select(index); break;
            case "kit": _builder.AddKit(id ?? ""); break;
            case "unkit": _builder.RemoveKit(index); break;
            case "upgrade": _builder.ToggleUpgrade(id ?? ""); break;
            case "ammo": _builder.NextAmmoGun(index); break;
            case "clear": _builder.Clear(); break;
            case "load":
                _message = _builder.LoadText(text ?? "") ?? $"Loaded {_builder.Name}.";
                return _message;
            default: return _message = "Unknown action " + action + ".";
        }
        return null;
    }

    // The roster as the file text to keep (a saved roster).
    public string Text() => _builder.Roster.ToJson();
}
