using System.Text.Json;
using System.Text.Json.Serialization;
using Client.Core;
using Match.Client;
using Match.Protocol;
using Match.Server;
using Rules.Core.Commands;
using Rules.Core.Dice;
using Rules.Core.State;
using Sim;

// A hot-seat match the page can look at (web pivot, P2): the client's own HotSeat over the in-page server, with the
// bot able to play commands so a board exists to draw. The page reads BoardScene as JSON; it never decides anything.
internal sealed class WebGame
{
    private readonly InPageServer _server;
    private readonly HotSeat _hot;
    private readonly Bot _bot;
    private readonly string _code;

    private WebGame(InPageServer server, HotSeat hot, Bot bot, string code)
    {
        _server = server;
        _hot = hot;
        _bot = bot;
        _code = code;
    }

    public static async Task<WebGame> StartAsync(LocalRecorder recorder, string scenario, int seed, string? map = null, string? rosterOne = null, string? rosterTwo = null)
    {
        var maps = ScenarioCatalog.Maps;
        var server = new InPageServer(outbox => new Lobby(
            ScenarioCatalog.FromContent(), () => new RandomDice(), outbox, recorder: recorder, maps: maps, rosters: RosterMatches.FromContent(maps)));
        MatchController Controller() => new(new MatchControllerOptions
        {
            Endpoint = new Uri("inpage://local"),
            Connect = (_, mirror, _) => Task.FromResult(ClientSession.Attach(server.Connect(), mirror)),
            LogLines = 100_000,
        });
        // With rosters both seats bring one and the match plays the scenario of its map (U171); otherwise the practice warbands.
        var hot = rosterOne is not null && rosterTwo is not null
            ? await HotSeat.StartWithRostersAsync(Controller, rosterOne, rosterTwo, MapChoices.RosterMap(scenario, map), CancellationToken.None)
            : await HotSeat.StartAsync(Controller, scenario, map, null, CancellationToken.None);
        string? code = null;
        for (var wait = 0; code is null && wait < 2000; wait++)
        {
            code = hot.One.Snapshot().Code;
            if (code is null)
            {
                await Task.Delay(5);
            }
        }
        return new WebGame(server, hot, new Bot(new Random(seed)), code ?? throw new InvalidOperationException("The match has no code."));
    }

    private PlayScreen? _screen;

    // The match screen's logic (Client.Core/PlayScreen): what to draw, and the player's actions as clicks, keys and buttons.
    public PlayScreen Screen => _screen ??= new PlayScreen(_hot);

    public string ViewJson()
    {
        Screen.Sync();
        return JsonSerializer.Serialize(Screen.View(), Options);
    }

    // One action from the page, as JSON {"a": "...", ...}. Returns the view after the server's answer has come back.
    public async Task<string> ActAsync(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var a = doc.RootElement;
        double Num(string name) => a.TryGetProperty(name, out var v) ? v.GetDouble() : 0;
        string Text(string name) => a.TryGetProperty(name, out var v) ? v.GetString() ?? "" : "";
        bool Flag(string name) => a.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
        var screen = Screen;
        switch (Text("a"))
        {
            case "bar": await screen.PressBarAsync((int)Num("i")); break;
            case "hint": await screen.PressHintAsync((int)Num("i")); break;
            case "combat": screen.PickCombat((int)Num("i")); break;
            case "click": await screen.ClickAsync(Num("x"), Num("y"), Flag("shift")); break;
            case "hover": screen.Hover(Num("x"), Num("y")); break;
            case "right": screen.RightClick(); break;
            case "key": await screen.KeyAsync(Text("k"), Flag("shift")); break;
            case "cancel": screen.Cancel(); break;
            case "confirm": await screen.ConfirmAsync(); break;
            case "undo": screen.Undo(); break;
            case "mine": screen.MineAction(Text("w")); break;
            case "select": screen.Select(Text("m") is { Length: > 0 } id ? new ModelId(id) : null); break;
            case "switch": screen.SwitchSeat(); break;
            case "tick": await screen.TickAsync(Num("t")); break;
        }
        await Settle();
        return ViewJson();
    }

    public MatchState State => _hot.One.Session!.Mirror.State;

    // Lets the bot send up to `commands` commands (both seats), so the table fills. Returns how many it sent.
    public async Task<int> BotAsync(int commands)
    {
        var sent = 0;
        while (sent < commands && State.Phase != Phase.Ended)
        {
            await Settle();
            var proposed = _bot.Propose(State).ToList();
            if (proposed.Count == 0)
            {
                break;
            }
            foreach (var command in proposed)
            {
                if (sent >= commands)
                {
                    break;
                }
                var seat = CommandSeats.Of(command) ?? Seat.One;
                _hot.Switch(seat);
                var controller = seat == Seat.One ? _hot.One : _hot.Two;
                if ((await controller.SendAsync(command, "bot", CancellationToken.None)).Kind != FeedbackKind.Accepted)
                {
                    break;
                }
                sent++;
                await Settle();
            }
        }
        await Settle();
        return sent;
    }

    // The board as the client draws it, from the seat shown now.
    public string SceneJson() => JsonSerializer.Serialize(_hot.Controller.Snapshot().Board, Options);

    private async Task Settle()
    {
        var count = _server.Lobby.LogOf(_code)!.Count;
        foreach (var session in new[] { _hot.One.Session!, _hot.Two.Session! })
        {
            await session.WaitForAsync(c => c.Mirror.Events == count || c.IsClosed, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    // Reflection JSON needs options in the browser build (docs/web.md): camelCase, enums as words, ids as strings.
    internal static readonly JsonSerializerOptions Options = Make();

    private static JsonSerializerOptions Make()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new ModelIdConverter());
        return options;
    }

    private sealed class ModelIdConverter : JsonConverter<ModelId>
    {
        public override ModelId Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => new(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, ModelId value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }
}
