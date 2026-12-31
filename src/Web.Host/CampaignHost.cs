using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Client.Core;

// Campaign play for the page (docs/campaign.md): Client.Core's CampaignPage as JSON, and the match it starts.
public static partial class Host
{
    private static CampaignPage? _campaign;

    // The campaign's match on the table: another game started since is not the campaign's.
    private static WebGame? _campaignGame;
    private static string _ticket = "";

    private static CampaignPage Campaigns => _campaign ??= new CampaignPage();

    // A new campaign from two saved rosters (texts). "" or the problem in words.
    [JSExport]
    public static string CampaignNew(string id, string name, string rosterOne, string rosterTwo, int length) =>
        Guarded(() => Campaigns.New(id, name, rosterOne, rosterTwo, length, (uint)Random.Shared.NextInt64(1L << 32)) ?? "");

    // Opens a saved campaign's text. "" or the problem in words.
    [JSExport]
    public static string CampaignLoad(string text) => Guarded(() => Campaigns.Load(text) ?? "");

    // The campaign as the text to keep.
    [JSExport]
    public static string CampaignText() => Campaigns.Text();

    // The screen as JSON ("null" with no campaign open).
    [JSExport]
    public static string CampaignView() => Guarded(() => JsonSerializer.Serialize(Campaigns.View(), WebGame.Options));

    // One action, {a, side, id, model, index}; returns the screen again.
    [JSExport]
    public static string CampaignAct(string json) => Guarded(() =>
    {
        using var doc = JsonDocument.Parse(json);
        var a = doc.RootElement;
        string? Text(string name) => a.TryGetProperty(name, out var v) ? v.GetString() : null;
        int Number(string name, int none) => a.TryGetProperty(name, out var v) && v.TryGetInt32(out var n) ? n : none;
        Campaigns.Act(Text("a") ?? "", Number("side", 0), Text("id"), Number("model", 0), Number("index", -1));
        return CampaignView();
    });

    // Starts the campaign's next match as a hot-seat match: "ok", or the problem in words.
    [JSExport]
    public static async Task<string> CampaignPlay(int seed)
    {
        if (Campaigns.Begin() is not { } match)
        {
            return "Both warbands must be ready first.";
        }
        var started = await GameStartWith(match.Scenario, seed, match.Map, match.One, match.Two, false, 0, 0);
        (_campaignGame, _ticket) = started == "ok" ? (_game, match.Ticket) : (null, "");
        return started;
    }

    // Counts the campaign's match once it has ended; true when this call counted it.
    [JSExport]
    public static bool CampaignFinish()
    {
        if (_campaignGame is not { } game || game != _game || !Campaigns.Finish(_ticket, game.State))
        {
            return false;
        }
        _campaignGame = null;
        return true;
    }

    private static string Guarded(Func<string> work)
    {
        try
        {
            return work();
        }
        catch (Exception problem)
        {
            return "ERROR " + problem.GetType().Name + ": " + problem.Message;
        }
    }
}
