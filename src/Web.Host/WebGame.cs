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
    private readonly InPageServer? _server;
    private readonly PeerPageServer? _peer;
    private readonly PeerRecorder? _peerRecorder;
    private readonly DeferredDice? _dice;
    private readonly HotSeat _hot;
    private readonly Bot _bot;
    private readonly string _code;
    private SmartBot? _computer;

    private WebGame(InPageServer? server, HotSeat hot, Bot bot, string code, PeerPageServer? peer = null, PeerRecorder? peerRecorder = null, DeferredDice? dice = null)
    {
        _server = server;
        _peer = peer;
        _peerRecorder = peerRecorder;
        _dice = dice;
        _hot = hot;
        _bot = bot;
        _code = code;
    }

    // Online (P8): one seat of a match on a hosted server. Hosting (no code) creates it and waits for the opponent; with a
    // code it joins. The match screen works once the match has begun (`Started`).
    public static async Task<WebGame> StartOnlineAsync(string url, string scenario, string? map, string? roster, string? code, int limitDucats = 0, int limitGlory = 0)
    {
        var controller = Controller(url);
        try
        {
            var answer = code is { Length: > 0 }
                ? await (roster is null ? controller.JoinAsync(code, CancellationToken.None) : controller.JoinAsync(code, roster, CancellationToken.None))
                : roster is null
                    ? await controller.CreateAsync(scenario, map, CancellationToken.None)
                    : await controller.CreateWithRosterAsync(roster, MapChoices.RosterMap(scenario, map), limitDucats > 0 ? limitDucats : null, limitDucats > 0 ? limitGlory : null, CancellationToken.None);
            if (answer is not Welcome welcome)
            {
                throw new LocalServerException(answer is Rejected no ? no.Text : "The server did not take the request.");
            }
            return new WebGame(null, HotSeat.Online(controller), new Bot(new Random(0)), welcome.Code);
        }
        catch
        {
            await controller.DisposeAsync();
            throw;
        }
    }

    // The seats are kept by the page (localStorage), through trenchSeat: the WebAssembly file system is not kept.
    private static MatchController Controller(string url) => new(new MatchControllerOptions
    {
        Endpoint = new Uri(url),
        LogLines = 100_000,
        SaveSeat = seat => Seats.Save(seat),
        ForgetSavedSeat = (matchId, seat) => Seats.Forget(matchId, seat),
    });

    // Takes a seat saved by the page back (the page was closed or reloaded). Words when the server no longer has it.
    public static async Task<WebGame> RejoinOnlineAsync(string url, string server, string code, string matchId, string seat, string token)
    {
        var controller = Controller(url);
        try
        {
            var saved = new SavedSeat(server, code, matchId, Enum.Parse<Seat>(seat), token);
            var answer = await controller.RejoinSavedAsync(saved, CancellationToken.None);
            if (answer is not Welcome welcome)
            {
                throw new LocalServerException(answer is Rejected no ? RejoinWords(no) : "The server did not take the request.");
            }
            return new WebGame(null, HotSeat.Online(controller), new Bot(new Random(0)), welcome.Code);
        }
        catch
        {
            await controller.DisposeAsync();
            throw;
        }
    }

    private static string RejoinWords(Rejected no) => no.Code == nameof(ProtocolError.UnknownMatch)
        ? "That match is no longer on the server (it ended, or the server restarted)."
        : no.Text;

    public string Code => _code;

    public ValueTask DisposeAsync() => _hot.DisposeAsync();

    public bool IsOnline => _hot.IsOnline;

    public bool IsPeerHost => _peer is not null;

    public void UseDice(int seed, int skip = 0) => _dice?.Use(seed, skip);

    public string DrainGuest() => _peer?.DrainGuest() ?? "";

    public string GuestReceive(string json)
    {
        if (_peer is null)
        {
            return "";
        }
        _peer.OpenGuest();
        _peer.GuestReceive(json);
        return _peer.DrainGuest();
    }

    public string GuestGone()
    {
        _peer?.DisconnectGuest();
        return _peer?.DrainGuest() ?? "";
    }

    public string PeerTick()
    {
        _peer?.Tick();
        return _peer?.DrainGuest() ?? "";
    }

    // Journal, dice seed and rolls, for the page to keep after every command. Empty when this is not a peer host.
    public string PeerSnapshot()
    {
        if (_peerRecorder is null || _dice is null)
        {
            return "";
        }
        return $"{{\"journal\":\"{_peerRecorder.Snapshot()}\",\"seed\":{_dice.Seed},\"rolls\":{_dice.Rolls},\"code\":\"{_code}\"}}";
    }

    // The host's page runs the Lobby; the host's own seat talks to it over the loopback.
    public static async Task<WebGame> StartPeerHostAsync(string scenario, string? map, string? roster, int limitDucats = 0, int limitGlory = 0)
    {
        var dice = new DeferredDice();
        var recorder = new PeerRecorder();
        var maps = ScenarioCatalog.Maps;
        var peer = new PeerPageServer(outbox => new Lobby(
            ScenarioCatalog.FromContent(), () => dice, outbox, recorder: recorder, maps: maps, rosters: RosterMatches.FromContent(maps)));
        var controller = PeerHostController(peer);
        try
        {
            var answer = roster is null
                ? await controller.CreateAsync(scenario, string.IsNullOrEmpty(map) ? null : map, CancellationToken.None)
                : await controller.CreateWithRosterAsync(roster, MapChoices.RosterMap(scenario, map), limitDucats > 0 ? limitDucats : null, limitDucats > 0 ? limitGlory : null, CancellationToken.None);
            if (answer is not Welcome welcome)
            {
                throw new LocalServerException(answer is Rejected no ? no.Text : "The match did not start.");
            }
            return new WebGame(null, HotSeat.Online(controller), new Bot(new Random(0)), welcome.Code, peer, recorder, dice);
        }
        catch
        {
            await controller.DisposeAsync();
            throw;
        }
    }

    // Puts a journal kept in the page back into a new Lobby, paused until both seats rejoin.
    public static async Task<WebGame> RestorePeerHostAsync(string journal, int seed, int rolls, string server, string code, string matchId, string seat, string token)
    {
        var dice = new DeferredDice();
        dice.Use(seed, rolls);
        var recorder = new PeerRecorder();
        var saved = recorder.RestoreFile(journal, out var problem) ?? throw new LocalServerException(problem.Length == 0 ? "The saved match cannot be read." : problem);
        var maps = ScenarioCatalog.Maps;
        var peer = new PeerPageServer(outbox => new Lobby(
            ScenarioCatalog.FromContent(), () => dice, outbox, recorder: recorder, maps: maps, rosters: RosterMatches.FromContent(maps)));
        peer.Lobby.Restore(saved, recorder.Reopen(saved));
        var controller = PeerHostController(peer);
        try
        {
            var savedSeat = new SavedSeat(server, code, matchId, Enum.Parse<Seat>(seat), token);
            var answer = await controller.RejoinSavedAsync(savedSeat, CancellationToken.None);
            if (answer is not Welcome welcome)
            {
                throw new LocalServerException(answer is Rejected no ? RejoinWords(no) : "The match did not take the seat back.");
            }
            return new WebGame(null, HotSeat.Online(controller), new Bot(new Random(0)), welcome.Code, peer, recorder, dice);
        }
        catch
        {
            await controller.DisposeAsync();
            throw;
        }
    }

    private static MatchController PeerHostController(PeerPageServer peer) => new(new MatchControllerOptions
    {
        Endpoint = new Uri("peer://host"),
        Connect = (_, mirror, _) => Task.FromResult(ClientSession.Attach(peer.ConnectHost(), mirror)),
        LogLines = 100_000,
        SaveSeat = seat => Seats.Save(seat),
        ForgetSavedSeat = (matchId, seat) => Seats.Forget(matchId, seat),
    });

    // The guest: the same online client, over the data channel instead of a hosted server's WebSocket.
    public static async Task<WebGame> StartPeerGuestAsync(string roster, string? code, SavedSeat? saved)
    {
        await PeerLink.Open();
        var controller = new MatchController(new MatchControllerOptions
        {
            Endpoint = new Uri("peer://guest"),
            Connect = async (_, mirror, _) =>
            {
                await PeerLink.Open();
                return ClientSession.Attach(ChannelSocket.Attach(), mirror);
            },
            LogLines = 100_000,
            SaveSeat = seat => Seats.Save(seat),
            ForgetSavedSeat = (matchId, seat) => Seats.Forget(matchId, seat),
        });
        try
        {
            ServerMessage answer;
            if (saved is not null)
            {
                answer = await controller.RejoinSavedAsync(saved, CancellationToken.None);
            }
            else if (code is { Length: > 0 })
            {
                answer = roster.Length == 0
                    ? await controller.JoinAsync(code, CancellationToken.None)
                    : await controller.JoinAsync(code, roster, CancellationToken.None);
            }
            else
            {
                throw new LocalServerException("Type the match code first.");
            }
            if (answer is not Welcome welcome)
            {
                throw new LocalServerException(answer is Rejected no ? RejoinWords(no) : "The host did not take the request.");
            }
            return new WebGame(null, HotSeat.Online(controller), new Bot(new Random(0)), welcome.Code);
        }
        catch
        {
            await controller.DisposeAsync();
            throw;
        }
    }

    // True once both seats are in and the match has begun.
    public bool Started => State.Phase is not (Phase.None or Phase.PreGame);

    public string StatusJson()
    {
        var snap = _hot.Controller.Snapshot();
        return JsonSerializer.Serialize(new OnlineStatus
        {
            Started = Started,
            Code = _code,
            Connection = snap.Connection.ToString(),
            Text = snap.ConnectionText,
            Away = snap.OpponentAway,
            Seat = snap.Seat is { } seat ? Words.Seat(seat) : "",
        }, Options);
    }

    public static async Task<WebGame> StartAsync(LocalRecorder recorder, string scenario, int seed, string? map = null, string? rosterOne = null, string? rosterTwo = null, int limitDucats = 0, int limitGlory = 0)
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
            ? await HotSeat.StartWithRostersAsync(Controller, rosterOne, rosterTwo, MapChoices.RosterMap(scenario, map), limitDucats > 0 ? limitDucats : null, limitDucats > 0 ? limitGlory : null, CancellationToken.None)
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

    public string ScenarioCardJson() => Screen.ScenarioCardJson(Options);

    public static string KeySheetJson() => PlayScreen.KeySheetJson(Options);

    public static string RulesGapsJson() => JsonSerializer.Serialize(new
    {
        title = RulesGaps.Title,
        gaps = RulesGaps.All.Select(g => new { gap = g.Gap, effect = g.Effect }),
    }, Options);

    // The match screen's logic (Client.Core/PlayScreen): what to draw, and the player's actions as clicks, keys and buttons.
    public PlayScreen Screen => _screen ??= new PlayScreen(_hot);

    // Animation (web P5): the beats the new events of an update play, from the client's own Choreography. Sent once with the
    // view that first shows those events; hover and tick views carry none. Display only.
    private int _lastSeq = -1;
    private BoardScene? _drawnBefore;

    public AnimationSpeed Speed { get; set; } = AnimationSpeed.Full;

    // A new match remembers nothing of the last one (as BoardView.NewMatch does).
    public void ForgetPlayback()
    {
        _lastSeq = -1;
        _drawnBefore = null;
    }

    public string ViewJson()
    {
        Screen.Sync();
        var view = Screen.View();
        var anim = PlanAnimation();
        var json = JsonSerializer.Serialize(view, Options);
        // The animation rides along as one more key, so the view's own shape is unchanged.
        return anim is null ? json : json[..^1] + ",\"anim\":" + JsonSerializer.Serialize(anim, Options) + "}";
    }

    private AnimView? PlanAnimation()
    {
        var snap = _hot.Controller.Snapshot();
        var log = snap.Log;
        var newest = log.Count == 0 ? 0 : log[^1].Seq;
        var before = _drawnBefore;
        if (_lastSeq >= 0 && newest < _lastSeq)
        {
            return null;
        }
        var first = _lastSeq < 0;
        var jump = newest - _lastSeq > 20;
        var from = _lastSeq;
        _lastSeq = newest;
        _drawnBefore = snap.Board;
        if (first || jump || newest == from)
        {
            // A long update (a blast with many injuries) plays no beats, but its rolls still show over the models.
            return first || jump ? new AnimView { Skip = true, Rolls = first ? [] : RollsOf(log.Where(l => l.Seq > from && !l.Replayed).TakeLast(12).Select(l => new LineCue(l, 0))) } : null;
        }
        var fresh = log.Where(l => l.Seq > from).ToList();
        if (fresh.Count == 0)
        {
            return null;
        }
        var plan = Choreography.Of(fresh, id => before?.Find(id) is { } was ? new TablePoint(was.X, was.Y) : null, Speed, (id, start, path) => PathHeights.Of(State, id, start, path));
        // Each model's last hit, so a fall is thrown the way the hit sent it (Client.Core/RagdollImpacts).
        var impacts = RagdollImpacts.Of(plan, id => before?.Find(id) is { } was ? new TablePoint(was.X, was.Y) : null);
        var lines = fresh.ToDictionary(l => l.Seq);
        var table = State;
        var beats = plan.Beats.Select(b => new BeatView
        {
            Kind = b.Kind.ToString(),
            Start = b.Start,
            Seconds = b.Seconds,
            Model = b.Model.Value,
            Other = b.Other?.Value,
            Hit = b.Hit,
            Path = b.Motion is { } m ? [.. m.Path.Select(p => new PointView(p.X, p.Y))] : null,
            Heights = b is { Motion: { } way, From: { } start } && PathHeights.Of(table, b.Model, start, way.Path) is { Count: > 0 } heights ? [.. heights.Select(h => new PointView(h.Along, h.Height))] : null,
            Charging = b.Motion?.Charging?.Value,
            From = b.From is { } f ? new PointView(f.X, f.Y) : null,
            At = b.At is { } a ? new PointView(a.X, a.Y) : null,
            Size = b.Size,
            Impact = b.Kind is BeatKind.Fall or BeatKind.Casualty && impacts.TryGetValue(b.Model, out var hit)
                ? new ImpactView { Dx = hit.DirX, Dy = hit.DirY, Strength = hit.Strength, Lift = hit.Lift, Hit = hit.Hit } : null,
            Act = lines[b.Seq].Stage.FirstOrDefault(c => c.Model == b.Model)?.Act.ToString(),
            Weapon = lines[b.Seq].Weapon?.ToString(),
        }).ToList();
        // Something a model does that has no beat of its own (a spell, a reload, a warband's nerve): one of no length, as its line comes.
        var played = plan.Beats.Select(b => (b.Seq, b.Model)).ToHashSet();
        beats.AddRange(plan.Lines.SelectMany(l => l.Line.Replayed ? [] : l.Line.Stage.Where(c => !played.Contains((l.Line.Seq, c.Model))).Select(c => new BeatView
        {
            Kind = "Act", Start = l.At, Model = c.Model.Value, Other = c.Other?.Value, Hit = true, Act = c.Act.ToString(), Weapon = l.Line.Weapon?.ToString(),
        })));
        return new AnimView { Length = plan.Length, Beats = beats, Rolls = RollsOf(plan.Lines) };
    }

    // The new events' rolls, each at the moment its line plays, for the words and dice over the models. Display only.
    private static List<RollView> RollsOf(IEnumerable<LineCue> lines) =>
    [
        .. lines.Where(l => !l.Line.Replayed && l.Line.Step?.Roll is not null).Select(l =>
        {
            var roll = l.Line.Step!.Roll!;
            return new RollView(roll.Model?.Value, l.At, roll.Word, roll.Tone, [.. roll.Dice.Select(d => d.Kept ? d.Value : -d.Value)]);
        }),
    ];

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
            case "terrain": await screen.TerrainAsync(Text("w"), Text("p")); break;
            case "mine": screen.MineAction(Text("w")); break;
            case "select": screen.Select(Text("m") is { Length: > 0 } id ? new ModelId(id) : null); break;
            case "switch": screen.SwitchSeat(); break;
            case "tick": await screen.TickAsync(Num("t")); break;
            case "poll": break;
            case "rejoin": await screen.RejoinAsync(); break;
        }
        await Settle();
        return ViewJson();
    }

    // Play against the computer: the player has Seat One, SmartBot Seat Two, which sees only what its own seat is sent.
    public void AgainstComputer(int seed)
    {
        _computer = new SmartBot(Seat.Two, seed);
        _hot.GiveToComputer(Seat.Two);
    }

    // One command of the computer's when it is its turn: "sent", "wait" (not its turn) or why it could not go on.
    public async Task<string> ComputerAsync()
    {
        await Settle();
        var state = _hot.Two.Session!.Mirror.State;
        if (_computer is null || state.Phase == Phase.Ended || SmartBot.Turn(state) != Seat.Two)
        {
            return "wait";
        }
        var refused = "The computer has nothing to do.";
        foreach (var command in _computer.Propose(state).Where(c => (CommandSeats.Of(c) ?? Seat.Two) == Seat.Two))
        {
            var feedback = await _hot.Two.SendAsync(command, "computer", CancellationToken.None);
            if (feedback.Kind == FeedbackKind.Accepted)
            {
                await Settle();
                return "sent";
            }
            refused = $"{command.GetType().Name}: {feedback.Text}";
        }
        return refused;
    }

    public MatchState State => _hot.One.Session!.Mirror.State;

    // What the bot's last refused command was (empty when none): the setup stops there instead of asking again for ever.
    public string BotNote { get; private set; } = "";

    // Lets the bot send up to `commands` commands (both seats), so the table fills. Returns how many it sent.
    public async Task<int> BotAsync(int commands)
    {
        if (_hot.IsOnline)
        {
            return 0;
        }
        var sent = 0;
        while (sent < commands && State.Phase != Phase.Ended)
        {
            await Settle();
            if (_computer is not null && await ComputerAsync() == "sent")
            {
                sent++;
                continue;
            }
            var proposed = _bot.Propose(State).ToList();
            if (proposed.Count == 0)
            {
                break;
            }
            // The bot's proposals are candidates in order of preference (the simulator's Runner does the same): the first the
            // match accepts is played, then the bot is asked again. When none is accepted the setup stops there.
            var played = false;
            string? lastRefusal = null;
            foreach (var command in proposed)
            {
                var seat = CommandSeats.Of(command) ?? Seat.One;
                _hot.Switch(seat);
                var controller = seat == Seat.One ? _hot.One : _hot.Two;
                var feedback = await controller.SendAsync(command, "bot", CancellationToken.None);
                if (feedback.Kind != FeedbackKind.Accepted)
                {
                    lastRefusal = $"{command.GetType().Name}: {feedback.Text}";
                    continue;
                }
                sent++;
                played = true;
                await Settle();
                break;
            }
            if (!played)
            {
                BotNote = lastRefusal ?? "";
                break;
            }
        }
        await Settle();
        return sent;
    }

    // The board as the client draws it, from the seat shown now.
    public string SceneJson() => JsonSerializer.Serialize(_hot.Controller.Snapshot().Board, Options);

    // A body's fall (Client.Core/Ragdoll): from the joints it stands with now (world inches, 15 x 3 numbers, and 15 x 3 more
    // for how fast each goes, or none), thrown by
    // push (table x, up, table y), on the terrain round it. Returns the frames as flat numbers, frames x 15 x 3, or "" when
    // there is no table. `down` keeps a model Down over its base (Ragdoll.Down).
    public string RagdollJson(string modelId, double[] joints, double ground, double pushX, double pushY, double pushZ, double height, double hit, bool down)
    {
        var scene = _hot.Controller.Snapshot().Board;
        if (scene is null || joints.Length is not (Ragdoll.Joints * 3 or Ragdoll.Joints * 9))
        {
            return "";
        }
        // The joints, and after them (when it is caught on the move) how fast each goes and where each is when it stands at rest.
        Joint3[] Read(int from) => [.. Enumerable.Range(0, Ragdoll.Joints).Select(j => new Joint3(joints[from + j * 3], joints[from + j * 3 + 1], joints[from + j * 3 + 2]))];
        var standing = Read(0);
        var moving = joints.Length > Ragdoll.Joints * 3 ? Read(Ragdoll.Joints * 3) : null;
        var upright = moving is null ? null : Read(Ragdoll.Joints * 6);
        var id = new ModelId(modelId);
        var hips = standing[(int)RagdollJoint.Hips];
        var obstacles = scene.Models.Where(m => m.Id != id && Math.Sqrt((m.X - hips.X) * (m.X - hips.X) + (m.Y - hips.Z) * (m.Y - hips.Z)) < 6)
            // An oval base (U235) as three round ones along it.
            .SelectMany(m => m.Oval is { } o ? new[] { (m.X - o.X, m.Y - o.Y, o.Cap), (m.X, m.Y, o.Cap), (m.X + o.X, m.Y + o.Y, o.Cap) } : [(m.X, m.Y, m.Radius)]).ToArray();
        var land = RagdollGround.Of(scene, hips.X, hips.Z, dressed: true);
        var thrown = new Joint3(pushX, pushY, pushZ);
        var frames = down
            ? Ragdoll.Down(standing, ground, thrown, height, modelId, hit, obstacles, land, moving, upright)
            : Ragdoll.Fall(standing, ground, thrown, height, modelId, hit, obstacles, land, moving: moving, upright: upright);
        var text = new System.Text.StringBuilder("[");
        var first = true;
        foreach (var frame in frames)
        {
            foreach (var joint in frame)
            {
                foreach (var v in new[] { joint.X, joint.Y, joint.Z })
                {
                    text.Append(first ? "" : ",").Append(Math.Round(v, 4).ToString(System.Globalization.CultureInfo.InvariantCulture));
                    first = false;
                }
            }
        }
        return text.Append(']').ToString();
    }

    private async Task Settle()
    {
        if (_peer is not null)
        {
            _peer.Tick();
            var session = _hot.One.Session;
            var events = _peer.Lobby.LogOf(_code)?.Count ?? 0;
            if (session is not null)
            {
                await session.WaitForAsync(c => c.Mirror.Events >= events || c.IsClosed, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
            }
            return;
        }
        if (_server is null)
        {
            // Online: the answer to a command comes with the events it made; give the last ones a moment to land.
            var session = _hot.One.Session;
            for (var i = 0; session is not null && i < 20; i++)
            {
                var seen = session.Mirror.Events;
                await Task.Delay(25);
                if (session.Mirror.Events == seen && i > 0)
                {
                    break;
                }
            }
            return;
        }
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

internal sealed class OnlineStatus
{
    public bool Started { get; set; }
    public string Code { get; set; } = "";
    public string Connection { get; set; } = "";
    public string Text { get; set; } = "";
    public string? Away { get; set; }
    public string Seat { get; set; } = "";
}

internal sealed class AnimView
{
    public bool Skip { get; set; }
    public double Length { get; set; }
    public List<BeatView> Beats { get; set; } = [];
    public List<RollView> Rolls { get; set; } = [];
}

// One roll to show over its model (null: a warband's), at a time on the plan; a die below zero was rolled but not kept.
internal sealed record RollView(string? Model, double At, string Word, string Tone, IReadOnlyList<int> Faces);

internal sealed class BeatView
{
    public string Kind { get; set; } = "";
    public double Start { get; set; }
    public double Seconds { get; set; }
    public string Model { get; set; } = "";
    public string? Other { get; set; }
    public bool Hit { get; set; }
    public List<PointView>? Path { get; set; }
    // The ground's height along the path, where it changes: x inches from the start, y how high.
    public List<PointView>? Heights { get; set; }
    public string? Charging { get; set; }
    public PointView? From { get; set; }
    public PointView? At { get; set; }
    public double Size { get; set; }
    public ImpactView? Impact { get; set; }
    public string? Act { get; set; }
    public string? Weapon { get; set; }
}

internal sealed class ImpactView
{
    public double Dx { get; set; }
    public double Dy { get; set; }
    public double Strength { get; set; }
    public double Lift { get; set; }
    public double Hit { get; set; }
}
