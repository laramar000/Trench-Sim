using System.Runtime.InteropServices.JavaScript;
using System.Text;
using Match.Protocol;
using Match.Server;
using Rules.Core.Dice;

// The in-page match host (web pivot, docs/web.md): the server's Lobby running inside the page, with no sockets.
// The page writes the content files into the WebAssembly file system under /content (AppContext.BaseDirectory),
// then talks in the protocol's own JSON: Receive(connection, json) in, lines "connection<TAB>json" out.
Console.WriteLine("Web.Host ready");

public static partial class Host
{
    private static readonly object Gate = new();
    private static readonly StringBuilder Out = new();
    private static Lobby? _lobby;

    // Starts (or restarts) the host. Returns "ok" or why not. Dice come from the browser's random source.
    [JSExport]
    public static string Start()
    {
        lock (Gate)
        {
            Out.Clear();
            var maps = ScenarioCatalog.Maps;
            _lobby = new Lobby(
                ScenarioCatalog.FromContent(),
                () => new RandomDice(),
                new Outbox(Send, close: connection => Out.Append(connection.Value).Append("\tclose\n")),
                maps: maps,
                rosters: RosterMatches.FromContent(maps));
            return "ok";
        }
    }

    // One message from a connection. Returns what the Lobby sent back, as lines "connection<TAB>json".
    [JSExport]
    public static string Receive(int connection, string json)
    {
        lock (Gate)
        {
            _lobby!.Receive(new ConnectionId(connection), Encoding.UTF8.GetBytes(json));
            return Drain();
        }
    }

    [JSExport]
    public static string Disconnect(int connection)
    {
        lock (Gate)
        {
            _lobby!.Disconnect(new ConnectionId(connection));
            return Drain();
        }
    }

    // Time passing (rejoin windows, join time-outs): the page calls it about once a second.
    [JSExport]
    public static string Tick()
    {
        lock (Gate)
        {
            _lobby!.Tick();
            return Drain();
        }
    }

    private static void Send(ConnectionId to, ServerMessage message) =>
        Out.Append(to.Value).Append('\t').Append(Encoding.UTF8.GetString(Codec.Encode(message))).Append('\n');

    private static string Drain()
    {
        var text = Out.ToString();
        Out.Clear();
        return text;
    }
}
