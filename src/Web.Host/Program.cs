using System.Runtime.InteropServices.JavaScript;
using System.Text;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Client.Core;
using Rules.Core.Dice;
using Rules.Core.State;

// The in-page match host (web pivot, docs/web.md): the server's Lobby running inside the page, with no sockets.
// The page writes the content files into the WebAssembly file system under /content (AppContext.BaseDirectory),
// then talks in the protocol's own JSON: Receive(connection, json) in, lines "connection<TAB>json" out.
Console.WriteLine("Web.Host ready");

public static partial class Host
{
    private static readonly object Gate = new();
    private static readonly StringBuilder Out = new();
    private static Lobby? _lobby;
    private static LocalRecorder _recorder = new();

    // Starts (or restarts) the host. Returns "ok" or why not. Dice come from the browser's random source.
    [JSExport]
    public static string Start()
    {
        lock (Gate)
        {
            Out.Clear();
            _recorder = new LocalRecorder();
            var maps = ScenarioCatalog.Maps;
            _lobby = new Lobby(
                ScenarioCatalog.FromContent(),
                () => new RandomDice(),
                new Outbox(Send, close: connection => Out.Append(connection.Value).Append("\tclose\n")),
                recorder: _recorder,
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

    // What the matches reported since the last call, as lines "kind<TAB>matchId<TAB>base64". "started" is a match with
    // no record yet (keep it until the same match's "closed"); "closed" carries the unsigned local record; "failed"
    // says why a record could not be made.
    [JSExport]
    public static string TakeRecords()
    {
        lock (Gate)
        {
            var text = new StringBuilder();
            foreach (var item in _recorder.Take())
            {
                var kind = item.Kind switch { LocalRecordItemKind.Started => "started", LocalRecordItemKind.Closed => "closed", _ => "failed" };
                text.Append(kind).Append('\t').Append(item.MatchId).Append('\t')
                    .Append(item.Problem is null ? Convert.ToBase64String(item.Bytes) : item.Problem.Replace('\t', ' ').Replace('\n', ' ')).Append('\n');
            }
            return text.ToString();
        }
    }

    // Replays a stored local record (base64). Returns "kind<TAB>detail". Never "verified": nobody signed it.
    [JSExport]
    public static string ReplayRecord(string base64)
    {
        var replay = LocalRecord.Replay(Convert.FromBase64String(base64));
        return $"{replay.Kind}\t{replay.Detail}";
    }

    // The client's own hot-seat (HotSeat, MatchController, Client.Core) over the in-page server, both seats played by
    // the simulator's bot: proves the whole client stack runs here. Returns "events<TAB>hash<TAB>phase".
    [JSExport]
    public static async Task<string> PlayHotSeatWithBots(string scenario, int seed)
    {
        var maps = ScenarioCatalog.Maps;
        var server = new InPageServer(outbox => new Lobby(
            ScenarioCatalog.FromContent(), () => new RandomDice(), outbox, recorder: _recorder, maps: maps, rosters: RosterMatches.FromContent(maps)));
        return await HotSeatBots.PlayAsync(server, scenario, seed);
    }

    // A hot-seat match the page can look at (P2). Starts one (replacing any), returns "ok" or why not.
    [JSExport]
    public static async Task<string> GameStart(string scenario, int seed)
    {
        try
        {
            _game = await WebGame.StartAsync(_recorder, scenario, seed);
            _game.Speed = _speed;
            return "ok";
        }
        catch (Exception problem)
        {
            return problem.GetType().Name + ": " + problem.Message;
        }
    }

    // The command the bot's last run stopped at because the match refused it (empty when it stopped for another reason).
    [JSExport]
    public static string GameBotNote() => _game?.BotNote ?? "";

    // Lets the bot play up to n commands so the table fills. Returns the number sent.
    [JSExport]
    public static async Task<int> GameBot(int commands) => _game is null ? -1 : await _game.BotAsync(commands);

    // The board now (BoardScene as JSON), or "" before a game starts.
    [JSExport]
    public static string GameScene()
    {
        try
        {
            return _game?.SceneJson() ?? "";
        }
        catch (Exception problem)
        {
            return "ERROR " + problem.GetType().Name + ": " + problem.Message;
        }
    }

    // The match screen (P3): its view as JSON, and one player action (JSON) that returns the view after the server's answer.
    [JSExport]
    public static string PlayView()
    {
        try
        {
            return _game?.ViewJson() ?? "";
        }
        catch (Exception problem)
        {
            return "ERROR " + problem.GetType().Name + ": " + problem.Message;
        }
    }

    // The scenario card and the key sheet, as JSON, when the page opens them.
    [JSExport]
    public static string ScenarioCard() => _game?.ScenarioCardJson() ?? "";

    [JSExport]
    public static string KeySheet() => WebGame.KeySheetJson();

    // What this build of the rules does not do yet (key F1), as JSON.
    [JSExport]
    public static string RulesGaps() => WebGame.RulesGapsJson();

    [JSExport]
    public static async Task<string> PlayAct(string action)
    {
        try
        {
            return _game is null ? "" : await _game.ActAsync(action);
        }
        catch (Exception problem)
        {
            return "ERROR " + problem.GetType().Name + ": " + problem.Message;
        }
    }

    // How fast the battlefield plays what happened: "full", "fast" or "off" (display only).
    [JSExport]
    public static void GameSpeed(string speed)
    {
        _speed = speed switch { "fast" => Client.Core.AnimationSpeed.Fast, "off" => Client.Core.AnimationSpeed.Off, _ => Client.Core.AnimationSpeed.Full };
        if (_game is not null)
        {
            _game.Speed = _speed;
        }
    }

    private static Client.Core.AnimationSpeed _speed = Client.Core.AnimationSpeed.Full;

    // A body's fall as a flat list of joint positions (see WebGame.RagdollJson); "" without a table.
    [JSExport]
    public static string RagdollFall(string model, double[] joints, double ground, double pushX, double pushY, double pushZ, double height, double hit, bool down)
    {
        try
        {
            return _game?.RagdollJson(model, joints, ground, pushX, pushY, pushZ, height, hit, down) ?? "";
        }
        catch (Exception problem)
        {
            return "ERROR " + problem.GetType().Name + ": " + problem.Message;
        }
    }

    // The menu's data (P4): the scenarios with their maps, the fan project notice and the version line, as JSON.
    [JSExport]
    public static string MenuInfo() => WebMenu.InfoJson();

    // A new random battlefield's id for a scenario, and any map seen from above as JSON ("" for a map that is not there).
    [JSExport]
    public static string RandomMap(string scenario) => WebMenu.RandomMap(scenario);

    [JSExport]
    public static string MapPreview(string scenario, string map) => WebMenu.PreviewJson(scenario, map);

    // A hot-seat match from the menu: the chosen scenario and map, practice warbands or a saved roster (text) for each seat.
    [JSExport]
    public static async Task<string> GameStartWith(string scenario, int seed, string map, string rosterOne, string rosterTwo, bool computer, int limitDucats, int limitGlory)
    {
        try
        {
            _game = await WebGame.StartAsync(_recorder, scenario, seed, map.Length == 0 ? null : map,
                rosterOne.Length == 0 ? null : rosterOne, rosterTwo.Length == 0 ? null : rosterTwo, limitDucats, limitGlory);
            _game.Speed = _speed;
            if (computer)
            {
                _game.AgainstComputer(seed);
            }
            return "ok";
        }
        catch (Exception problem)
        {
            return problem is LocalServerException ? problem.Message : problem.GetType().Name + ": " + problem.Message;
        }
    }

    // Against the computer: lets it send one command. "sent", "wait" (the player's turn) or why it is stuck.
    [JSExport]
    public static async Task<string> GameComputer()
    {
        try
        {
            return _game is null ? "wait" : await _game.ComputerAsync();
        }
        catch (Exception problem)
        {
            return problem.GetType().Name + ": " + problem.Message;
        }
    }

    // Online (P8): host (empty code) or join (the code) a match on a server at the given ws:// or wss:// address, with a
    // saved roster (text) or the practice warband. "ok<TAB>code" or the problem in words.
    [JSExport]
    public static async Task<string> OnlineStart(string url, string scenario, string map, string roster, string code, int limitDucats, int limitGlory)
    {
        try
        {
            if (_game is { IsOnline: true } old)
            {
                _game = null;
                await old.DisposeAsync();
            }
            _game = await WebGame.StartOnlineAsync(url, scenario, map.Length == 0 ? null : map, roster.Length == 0 ? null : roster, code.Length == 0 ? null : code, limitDucats, limitGlory);
            _game.Speed = _speed;
            return "ok\t" + _game.Code;
        }
        catch (Exception problem)
        {
            return problem is LocalServerException ? problem.Message : ConnectProblem(problem);
        }
    }

    // Takes a seat the page saved back (after the page was closed): "ok<TAB>code" or the problem in words.
    [JSExport]
    public static async Task<string> OnlineRejoin(string url, string server, string code, string matchId, string seat, string token)
    {
        try
        {
            if (_game is { IsOnline: true } old)
            {
                _game = null;
                await old.DisposeAsync();
            }
            _game = await WebGame.RejoinOnlineAsync(url, server, code, matchId, seat, token);
            _game.Speed = _speed;
            return "ok\t" + _game.Code;
        }
        catch (Exception problem)
        {
            return problem is LocalServerException ? problem.Message : ConnectProblem(problem);
        }
    }

    private static string ConnectProblem(Exception problem) =>
        problem is System.Net.WebSockets.WebSocketException or HttpRequestException or TaskCanceledException or OperationCanceledException
            ? "Could not reach the server at that address. Check the address (ws:// or wss://) and that the server is running."
            : problem.GetType().Name + ": " + problem.Message;

    // Online: where the match stands before and after it begins, as JSON ({started, code, connection, text, away, seat}).
    [JSExport]
    public static string OnlineStatus() => _game?.StatusJson() ?? "";

    // Leaves an online match (closes the connection).
    [JSExport]
    public static async Task OnlineLeave()
    {
        if (_game is { IsOnline: true } game)
        {
            _game = null;
            await game.DisposeAsync();
        }
    }

    // Player-hosted match: the host's page runs the Lobby. "ok<TAB>code" or the problem in words.
    [JSExport]
    public static async Task<string> PeerHostStart(string scenario, string map, string roster, int limitDucats, int limitGlory)
    {
        try
        {
            if (_game is { IsOnline: true } old)
            {
                _game = null;
                await old.DisposeAsync();
            }
            _game = await WebGame.StartPeerHostAsync(scenario, map.Length == 0 ? null : map, roster.Length == 0 ? null : roster, limitDucats, limitGlory);
            _game.Speed = _speed;
            return "ok\t" + _game.Code;
        }
        catch (Exception problem)
        {
            return problem is LocalServerException ? problem.Message : problem.GetType().Name + ": " + problem.Message;
        }
    }

    [JSExport]
    public static async Task<string> PeerHostRestore(string journal, int seed, int rolls, string code, string matchId, string seat, string token)
    {
        try
        {
            if (_game is { IsOnline: true } old)
            {
                _game = null;
                await old.DisposeAsync();
            }
            _game = await WebGame.RestorePeerHostAsync(journal, seed, rolls, "peer://host", code, matchId, seat, token);
            _game.Speed = _speed;
            return "ok\t" + _game.Code;
        }
        catch (Exception problem)
        {
            return problem is LocalServerException ? problem.Message : problem.GetType().Name + ": " + problem.Message;
        }
    }

    [JSExport]
    public static async Task<string> PeerGuestStart(string roster, string code)
    {
        try
        {
            if (_game is { IsOnline: true } old)
            {
                _game = null;
                await old.DisposeAsync();
            }
            _game = await WebGame.StartPeerGuestAsync(roster, code.Length == 0 ? null : code, saved: null);
            _game.Speed = _speed;
            return "ok\t" + _game.Code;
        }
        catch (Exception problem)
        {
            return problem is LocalServerException ? problem.Message : problem.GetType().Name + ": " + problem.Message;
        }
    }

    [JSExport]
    public static async Task<string> PeerGuestRejoin(string code, string matchId, string seat, string token)
    {
        try
        {
            if (_game is { IsOnline: true } old)
            {
                _game = null;
                await old.DisposeAsync();
            }
            var saved = new SavedSeat("peer://guest", code, matchId, Enum.Parse<Seat>(seat), token);
            _game = await WebGame.StartPeerGuestAsync("", code, saved);
            _game.Speed = _speed;
            return "ok\t" + _game.Code;
        }
        catch (Exception problem)
        {
            return problem is LocalServerException ? problem.Message : problem.GetType().Name + ": " + problem.Message;
        }
    }

    [JSExport]
    public static void PeerUseSeed(int seed, int rolls) => _game?.UseDice(seed, rolls);

    [JSExport]
    public static string PeerGuestReceive(string json) => _game?.GuestReceive(json) ?? "";

    [JSExport]
    public static string PeerDrainGuest() => _game?.DrainGuest() ?? "";

    [JSExport]
    public static string PeerGuestGone() => _game?.GuestGone() ?? "";

    [JSExport]
    public static string PeerTick() => _game?.PeerTick() ?? "";

    [JSExport]
    public static string PeerSnapshot() => _game?.PeerSnapshot() ?? "";

    [JSExport]
    public static void PeerDeliver(string json) => ChannelSocket.Deliver(json);

    [JSExport]
    public static void PeerClosed() => ChannelSocket.RemoteClose();

    [JSExport]
    public static string FairHash(string seedHex) => FairDice.HashSeed(Convert.FromHexString(seedHex));

    [JSExport]
    public static bool FairCheck(string hash, string seedHex) => FairDice.CommitMatches(hash, Convert.FromHexString(seedHex));

    [JSExport]
    public static int FairSeed(string hostHex, string guestHex) =>
        FairDice.CombinedSeed(Convert.FromHexString(hostHex), Convert.FromHexString(guestHex));

    // Checks a saved roster for a match before the menu offers it: "ok<TAB>what it plays without" or "no<TAB>why".
    [JSExport]
    public static string RosterCheck(string text, string name, int ducats, int glory) => WebMenu.Check(text, name, ducats, glory);

    // The roster builder (P4): its view as JSON, and one action (JSON) that returns the view again.
    [JSExport]
    public static string RosterView() => WebMenu.RosterViewJson();

    [JSExport]
    public static string RosterAct(string action) => WebMenu.RosterActJson(action);

    // The roster being built, as the file text to keep.
    [JSExport]
    public static string RosterText() => WebMenu.RosterText();

    private static WebGame? _game;

    private static void Send(ConnectionId to, ServerMessage message) =>
        Out.Append(to.Value).Append('\t').Append(Encoding.UTF8.GetString(Codec.Encode(message))).Append('\n');

    private static string Drain()
    {
        var text = Out.ToString();
        Out.Clear();
        return text;
    }
}
