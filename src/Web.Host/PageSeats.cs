using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using Match.Client;
using Rules.Core.State;

// The page keeps the seat of an online match in its own storage (the WebAssembly file system is lost on reload), so the
// player can rejoin after closing the page. The page defines globalThis.trenchSeat(op, json): "save" (a seat as JSON,
// answers "ok" once it is stored) and "forget" ({matchId, seat}).
public static partial class Seats
{
    [JSImport("globalThis.trenchSeat")]
    private static partial string Page(string op, string json);

    public static bool Save(SavedSeat seat)
    {
        try
        {
            var text = JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["server"] = seat.Server,
                ["code"] = seat.Code,
                ["matchId"] = seat.MatchId,
                ["seat"] = seat.Seat.ToString(),
                ["token"] = seat.Token,
            }, WebGame.Options);
            return Page("save", text) == "ok";
        }
        catch (Exception e) when (e is JSException or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }

    public static void Forget(string matchId, Seat seat)
    {
        try
        {
            Page("forget", JsonSerializer.Serialize(new Dictionary<string, string> { ["matchId"] = matchId, ["seat"] = seat.ToString() }, WebGame.Options));
        }
        catch (Exception e) when (e is JSException or InvalidOperationException or NotSupportedException)
        {
        }
    }
}
