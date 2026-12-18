using System.Text.Json;
using Client.Core;

// The menu and the roster builder for the page (web pivot P4): Client.Core's own data and RosterPage, as JSON.
internal static class WebMenu
{
    private static RosterPage? _roster;

    private static RosterPage Roster => _roster ??= new RosterPage();

    // Plain classes with setters, not anonymous types: the trimmed browser build cannot read an anonymous type's constructor.
    private sealed class MapInfo { public string Id { get; set; } = ""; public string Name { get; set; } = ""; }

    private sealed class ScenarioInfo { public string Id { get; set; } = ""; public string Label { get; set; } = ""; public List<MapInfo> Maps { get; set; } = []; }

    private sealed class CreditInfo { public string Heading { get; set; } = ""; public string Text { get; set; } = ""; }

    private sealed class MenuData
    {
        public List<ScenarioInfo> Scenarios { get; set; } = [];
        public List<CreditInfo> Credits { get; set; } = [];
        public string DefaultMap { get; set; } = "";
        public string Version { get; set; } = "";
    }

    public static string InfoJson() => JsonSerializer.Serialize(new MenuData
    {
        Scenarios = [.. ContentNames.Choices.Select(id => new ScenarioInfo
        {
            Id = id,
            Label = ContentNames.Label(id),
            Maps = [.. MapChoices.For(id).Select(m => new MapInfo { Id = m.Id, Name = m.Name })],
        })],
        Credits = [.. Credits.Entries.Select(e => new CreditInfo { Heading = e.Heading, Text = e.Text })],
        DefaultMap = MapChoices.DefaultLabel,
        Version = $"Trenches in the browser. Rules version {Rules.Core.Scenarios.ClaimNoMansLand.RulesVersion}.",
    }, WebGame.Options);

    public static string Check(string text, string name)
    {
        var prepared = RosterMatch.PrepareText(text, name);
        return prepared.Problem is not null ? "no\t" + prepared.Problem.Replace('\t', ' ') : "ok\t" + string.Join("; ", prepared.PlayedWithout).Replace('\t', ' ');
    }

    public static string RosterViewJson()
    {
        try
        {
            return JsonSerializer.Serialize(Roster.View(), WebGame.Options);
        }
        catch (Exception problem)
        {
            return "ERROR " + problem.GetType().Name + ": " + problem.Message;
        }
    }

    public static string RosterActJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var a = doc.RootElement;
            string? Text(string name) => a.TryGetProperty(name, out var v) ? v.GetString() : null;
            var index = a.TryGetProperty("index", out var i) ? i.GetInt32() : -1;
            Roster.Act(Text("a") ?? "", Text("id"), index, Text("text"));
            return RosterViewJson();
        }
        catch (Exception problem)
        {
            return "ERROR " + problem.GetType().Name + ": " + problem.Message;
        }
    }

    public static string RosterText() => Roster.Text();
}
