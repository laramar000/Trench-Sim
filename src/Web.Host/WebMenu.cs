using System.Text.Json;
using Client.Core;
using Rules.Core.Geometry;
using Match.Server;
using Roster;
using Sim;

// The menu and the roster builder for the page (web pivot P4): Client.Core's own data and RosterPage, as JSON.
internal static class WebMenu
{
    private static RosterPage? _roster;

    private static RosterPage Roster => _roster ??= new RosterPage();

    // Plain classes with setters, not anonymous types: the trimmed browser build cannot read an anonymous type's constructor.
    private sealed class MapInfo { public string Id { get; set; } = ""; public string Name { get; set; } = ""; }

    private sealed class ScenarioInfo { public string Id { get; set; } = ""; public string Label { get; set; } = ""; public List<MapInfo> Maps { get; set; } = []; }

    private sealed class MenuData
    {
        public List<ScenarioInfo> Scenarios { get; set; } = [];
        public string Notice { get; set; } = "";
        public string DefaultMap { get; set; } = "";
        public string Version { get; set; } = "";
        public int FullSize { get; set; }
    }

    public static string InfoJson() => JsonSerializer.Serialize(new MenuData
    {
        Scenarios = [.. ContentNames.Choices.Select(id => new ScenarioInfo
        {
            Id = id,
            Label = ContentNames.Label(id),
            Maps = [.. MapChoices.For(id).Where(m => !MapChoices.IsRandom(m.Id)).Select(m => new MapInfo { Id = m.Id, Name = m.Name })],
        })],
        Notice = Credits.ShortNotice,
        DefaultMap = MapChoices.DefaultLabel,
        FullSize = ScenarioCatalog.FromContent()["melee"].Models.Count(m => m.Seat == Rules.Core.State.Seat.One),
        Version = $"Trenches in the browser. Rules version {Rules.Core.Scenarios.ClaimNoMansLand.RulesVersion}.",
    }, WebGame.Options);

    // A new random battlefield for a create-match name: its id, which both players' match is made from ("Random battlefield").
    public static string RandomMap(string scenario) => MapGenerator.IdOf(MapChoices.RandomKindOf(scenario), Random.Shared.Next(100_000));

    private sealed class PreviewPiece { public string Kind { get; set; } = ""; public List<double[]> Rects { get; set; } = []; }

    private sealed class PreviewData
    {
        public string Name { get; set; } = "";
        public double Width { get; set; }
        public double Height { get; set; }
        public List<double[]> Zones { get; set; } = [];
        public List<PreviewPiece> Pieces { get; set; } = [];
        public List<double[]> Objectives { get; set; } = [];
    }

    // The map a match would be played on, seen from above (inches, y north), as JSON; "" when there is no such map. An
    // empty map is the scenario's own.
    public static string PreviewJson(string scenario, string map)
    {
        var id = MapChoices.RosterMap(scenario, map.Length == 0 ? null : map) ?? ScenarioSetups.PlainMap;
        if (ScenarioSetups.MapById(ScenarioCatalog.Maps, id) is not { } made || !made.IsFor(MapChoices.ScenarioIdOf(scenario)))
        {
            return "";
        }
        var field = made.Battlefield;
        return JsonSerializer.Serialize(new PreviewData
        {
            Name = made.Name,
            Width = Inches(field.Width),
            Height = Inches(field.Height),
            Zones = [.. field.Zones.SelectMany(z => Rects(z.Area))],
            Pieces = [.. field.Terrain.Select(t => new PreviewPiece { Kind = KindOf(t, made), Rects = Rects(t.Footprint) })],
            Objectives = [.. field.Terrain.Where(t => made.ObjectiveIds.Contains(t.Id)).Select(t => t.Footprint.Bounds)
                .Select(b => new[] { (Inches(b.Min.X) + Inches(b.Max.X)) / 2, (Inches(b.Min.Y) + Inches(b.Max.Y)) / 2 })],
        }, WebGame.Options);
    }

    private static double Inches(Length length) => length.Thousandths / 1000.0;

    private static List<double[]> Rects(Footprint f) => [.. f.Parts.Select(r => new[] { Inches(r.Min.X), Inches(r.Min.Y), Inches(r.Max.X), Inches(r.Max.Y) })];

    private static string KindOf(TerrainBlock t, MapDefinition map) =>
        t.IsTower ? "tower" : t.IsTrench ? "trench" : t.Smoke ? "smoke" : t.Profile == TerrainProfile.Wall ? "wall"
        : map.RuinIds.Contains(t.Id) ? "ruin" : t.Profile == TerrainProfile.Cover ? "cover" : t.IsDifficult ? "rough" : "low";

    public static string Check(string text, string name) => Check(text, name, 0, 0);

    public static string Check(string text, string name, int ducats, int glory)
    {
        var limit = ducats > 0 ? new MatchLimit(ducats, glory) : null;
        var prepared = RosterMatch.PrepareText(text, name, limit);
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
            var ducats = a.TryGetProperty("ducats", out var d) ? d.GetInt32() : 0;
            var glory = a.TryGetProperty("glory", out var g) && g.ValueKind == JsonValueKind.True;
            Roster.Act(Text("a") ?? "", Text("id"), index, Text("text"), ducats, glory);
            return RosterViewJson();
        }
        catch (Exception problem)
        {
            return "ERROR " + problem.GetType().Name + ": " + problem.Message;
        }
    }

    public static string RosterText() => Roster.Text();
}
