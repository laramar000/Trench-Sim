using Client.Core;
using Godot;

// M7.3 verification only: drives the real screens with real key presses, as a keyboard user would, and reports what
// the screens show. Started by tools/UiCheck (godot --path client -- --ui-check <role> --out <folder> ...), which runs
// the server, a proxy it can cut, a second client and trench-cli. It reads only what is on screen (labels, buttons,
// dialogs, focus); it never touches the match controller, so it checks the UI rather than the code behind it.
// Lines written to <out>/<role>.log: "CHECK <id> PASS|FAIL <detail>", "MARK <name> [value]", "DUMP <tag> <key>=<value>".
// The runner answers by creating files <out>/signal-<name>.
public partial class UiCheck : Node
{
    private readonly string _role;
    private readonly string _out;
    private readonly string _server;
    private readonly string? _code;
    private readonly string _scenario;
    private readonly Control _main;
    private readonly bool _screens;
    private int _failures;
    private int _shots;

    public UiCheck(Control main, string role, string output, string server, string? code, string scenario)
    {
        _main = main;
        _role = role;
        _out = output;
        _server = server;
        _code = code;
        _scenario = scenario;
        _screens = DisplayServer.GetName() != "headless";
        System.IO.Directory.CreateDirectory(output);
        // Stage N2: the driver plays its own fixed sequence, so activations do not end by themselves here, except in
        // the pvp-a check of exactly that (AutoEndStep).
        BoardView.AutoEndActivations = false;
    }

    public override async void _Ready()
    {
        try
        {
            await Frames(3);
            Mark("started", $"{DisplayServer.GetName()} {Engine.GetVersionInfo()["string"]}");
            // Stage M1: the game opens on the main menu. The hot-seat role plays from it (Play); the roles that drive the
            // connect screen open it first through the developer corner button, then do as before.
            if (_role is not ("hotseat" or "abilities" or "tm-a" or "tm-b" or "pvp-a" or "pvp-b" or "pvp-b-rejoin"))
            {
                await OpenDeveloperScreen();
            }
            else if (_role is "pvp-a" or "pvp-b" or "pvp-b-rejoin")
            {
                // Stage M1 retest (2026-10-28): the two-window match is hosted, joined and rejoined from the Play screen,
                // as a player does it (the normal melee roster is on it).
                await Frames(3);
                await Press(ButtonNamed(Main.PlayText), Key.Enter, "pvp-play-enter");
                await Until(() => ((Main)_main).ScreenShown == "play" ? "ok" : null, 5, "pvp-play");
            }
            switch (_role)
            {
                case "host":
                    await Host();
                    break;
                case "guest":
                    await Guest();
                    break;
                case "reopen":
                    await Reopen();
                    break;
                case "hotseat":
                    await HotSeatPlay();
                    break;
                case "hotseat-mines":
                    await HotSeatMines();
                    break;
                case "abilities":
                    await AbilitiesPlay();
                    break;
                case "pvp-a":
                    await PvpCreate();
                    break;
                case "pvp-b":
                    await PvpJoin();
                    break;
                case "pvp-b-rejoin":
                    await PvpRejoin();
                    break;
                case "gvt-a":
                    // M7.5 stage 5c: the same play as pvp-a, against trench-cli --bot.
                    await PvpCreate();
                    break;
                case "dev":
                    // For development only (never run by the checks): a hot-seat match, then the steps named in the
                    // TRENCH_DEV environment variable, with screenshots, to look at one part of the screen quickly.
                    await DevSteps();
                    break;
                case "tm-a" or "tm-b":
                    // The test center's guided test match (tools/TestCenter), played here in place of a person: the
                    // window connected itself (--test-match); this plays the match from there.
                    await TestMatchPlay();
                    break;
                default:
                    Check("role", false, $"unknown role {_role}");
                    break;
            }
        }
        catch (Exception e)
        {
            Check("script", false, $"{e.GetType().Name}: {e.Message}".Replace('\n', ' '));
            // Where it was thrown, for the log only (the report keeps the one-line message).
            Write($"TRACE script {e.ToString().Replace('\n', '|')}");
        }
        Mark("finished", $"failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ---- the roles ----

    private async Task Host()
    {
        var first = Focused();
        Check("focus-start", first is not null, $"focus at start: {Describe(first)}");
        await TabTraversal("connect");
        await TypeInto(Field("ws://"), _server, "type-server");
        await TypeInto(SpinLine(), "10", "set-window", enter: true);
        Check("set-window-value", Spin()?.Value == 10, $"rejoin window spin box = {Spin()?.Value}");
        await ChooseOption(Option("ranged"), _scenario, "choose-scenario");
        await Press(ButtonNamed("Create match"), Key.Enter, "create-enter");
        var code = await Until(() => Label("Match code ") is { } l && l.Text.Contains("Seat One [A]") ? l.Text : null, 20, "create");
        Check("create", code is not null, code ?? "match screen with the code did not appear");
        await Shot("host-created");
        await GapsDialogChecks();
        await TabTraversal("match");
        var matchCode = code?.Split(' ')[2].TrimEnd('.');
        Mark("code", matchCode ?? "");

        await PlayZone();

        // Phase 2: trench-cli takes the seat (and plays); then take it back with the keyboard.
        var takeBack = await Until(() => ButtonNamed("Take the seat back…"), 120, "takeover");
        Check("takeover-shown", takeBack is not null && Banner().Contains("another", StringComparison.OrdinalIgnoreCase),
            Banner());
        await Shot("host-taken-over");
        await Signal("takeback", 300);
        await Press(ButtonNamed("Take the seat back…"), Key.Enter, "takeback-enter");
        var confirm = await Until(() => Dialog<ConfirmationDialog>(), 10, "confirm");
        Check("takeback-confirm-shown", confirm is not null, confirm?.DialogText ?? "no confirmation dialog");
        Check("takeback-confirm-focus", confirm is not null && confirm.GuiGetFocusOwner() is Button b && b == confirm.GetOkButton(),
            $"focus in the dialog: {Describe(confirm?.GuiGetFocusOwner())}");
        await KeyPress(Key.Enter);
        var back = await Until(() => Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) && LogText().Contains("sets up") ? Banner() : null, 30, "takeback");
        Check("takeback", back is not null, Banner());
        // The events arrive one by one after the Welcome; all 8 models were deployed by trench-cli.
        await Until(() => Lines(LogText()).Count(l => l.Contains(" sets up ")) >= 8 ? "ok" : null, 20, "catch-up");
        await Frames(3);
        var deployed = Lines(LogText()).Count(l => l.Contains(" sets up "));
        Check("catch-up-deploys", deployed == 8, $"{deployed} deployment events after taking the seat back");
        Check("catch-up-models", Section("MODELS").Split('\n').All(l => !l.Contains("not deployed")), Section("MODELS").Replace('\n', '|'));
        var away = await Until(() => Banner().Contains("paused", StringComparison.OrdinalIgnoreCase) ? Banner() : null, 10, "opponent-away");
        Check("opponent-away-shown-after-rejoin", away is not null, Banner());
        await Shot("host-took-back");
        Dump("took-back");
        await BoardChecks();
        Mark("took-back");

        await PlayActivations();
        Dump("played");
        Mark("played");

        await Signal("compare", 120);
        await Until(() => Banner().Contains("paused") ? null : "ok", 30, "resume");
        Dump("compare");
        Mark("compared");

        // Phase 3: the connection is cut and new connections are refused until the runner restores them.
        await FocusByTab(ButtonNamed("Leave"), 60);
        var before = Describe(Focused());
        await Signal("cut", 120);
        var reconnecting = await Until(() => Banner().Contains("Reconnecting", StringComparison.OrdinalIgnoreCase) ? Banner() : null, 20, "reconnecting");
        Check("reconnecting-shown", reconnecting is not null, Banner());
        await Frames(3);
        Check("focus-kept-on-redraw", Focused() is Button { Text: "Leave" } kept && !kept.IsQueuedForDeletion(), $"before: {before}; after the screen was redrawn: {Describe(Focused())}");
        await Shot("host-reconnecting");
        var rejoin = await Until(() => Banner().Contains("Could not reconnect") ? ButtonNamed("Rejoin now") : null, 40, "gave-up");
        Check("gave-up-offers-rejoin-now", rejoin is not null, Banner());
        await Shot("host-gave-up");
        Mark("gave-up");
        await Signal("restored", 60);
        await Press(ButtonNamed("Rejoin now"), Key.Enter, "rejoin-now-enter");
        var rejoined = await Until(() => Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) ? Banner() : null, 30, "rejoin-now");
        Check("rejoin-now-works", rejoined is not null, Banner());
        Mark("rejoined");

        await Accessibility();
        await WindowSizeChecks();
        Mark("a11y-done");

        // Phase 4: the server itself stops and starts again.
        await Signal("server-stopped", 120);
        var lost = await Until(() => Banner().Contains("Reconnecting", StringComparison.OrdinalIgnoreCase) || ButtonNamed("Rejoin now") is not null ? Banner() : null, 30, "server-stop");
        Check("server-stop-shown", lost is not null, Banner());
        Mark("server-stop-seen");
        await Signal("server-started", 120);
        await AfterServerRestart();
        await Shot("host-after-server-restart");
    }

    private async Task Guest()
    {
        await TypeInto(Field("ws://"), _server, "type-server");
        await TypeInto(Field("", placeholder: "match code"), _code ?? "", "type-code");
        await Press(ButtonNamed("Join match"), Key.Space, "join-space");
        var joined = await Until(() => Label("Match code ") is { } l && l.Text.Contains("Seat Two [B]") ? l.Text : null, 20, "join");
        Check("join", joined is not null && joined.Contains(_code ?? "?"), joined ?? "no match screen");
        Check("gaps-shown-on-join", GapsDialog()?.Visible == true, "rules dialog at the first match");
        await KeyPress(Key.Escape);
        await PlayZone();
        await Signal("close", 120);
        Mark("closing");
    }

    private async Task Reopen()
    {
        await TypeInto(Field("ws://"), _server, "type-server");
        await Press(ButtonNamed("Refresh saved seats"), Key.Enter, "refresh-enter");
        var saved = await Until(() => ButtonStarting("Rejoin match "), 10, "saved");
        Check("saved-seat-listed", saved is not null && saved.Text.Contains(_code ?? "?") && saved.Text.EndsWith("Seat Two", StringComparison.Ordinal),
            saved?.Text ?? "no saved seat button");
        await Press(saved, Key.Enter, "rejoin-saved-enter");
        var joined = await Until(() => Label("Match code ") is { } l && l.Text.Contains("Seat Two [B]") ? l.Text : null, 20, "reopen");
        Check("reopen-same-seat", joined is not null && joined.Contains(_code ?? "?"), joined ?? "no match screen");
        await KeyPress(Key.Escape);
        await Until(() => Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) && !LogText().EndsWith("…") ? "ok" : null, 20, "synced");
        await Signal("compare", 120);
        await Until(() => Banner().Contains("paused") ? null : "ok", 30, "resume");
        await Frames(10);
        Dump("compare");
        Mark("compared");
        await Shot("reopen-compare");

        // While the host's connection is cut, this screen shows the match paused, then going on.
        var tabbed = await FocusByTab(ButtonNamed("Leave"), 60);
        var paused = await Until(() => Banner().Contains("paused", StringComparison.OrdinalIgnoreCase) ? Banner() : null, 60, "opponent-away");
        Check("opponent-away-on-cut", paused is not null, Banner());
        await Frames(3);
        Check("focus-kept-on-redraw", Focused() is Button { Text: "Leave" } kept && !kept.IsQueuedForDeletion(), $"Tab reached Leave: {tabbed}; after the screen was redrawn: {Describe(Focused())}");
        await Shot("reopen-opponent-away");
        var resumed = await Until(() => Banner().Contains("paused", StringComparison.OrdinalIgnoreCase) ? null : Banner(), 90, "opponent-back");
        Check("opponent-back-after-rejoin", resumed is not null, Banner());
        await Signal("server-stopped", 300);
        var lost = await Until(() => Banner().Contains("Reconnecting", StringComparison.OrdinalIgnoreCase) ? Banner() : null, 30, "server-stop");
        Check("server-stop-shown", lost is not null, Banner());
        Mark("server-stop-seen");
        await Signal("server-started", 120);
        await AfterServerRestart();
    }

    // Both seats: the deployment-zone choice is made with a hint button. The runner holds the proxy so that the
    // "sent" state can be seen before the server's answer arrives.
    private async Task PlayZone()
    {
        await Until(() => LogText().Contains("must decide: choose a deployment zone") ? "ok" : null, 20, "zone-decision");
        Dump("joined");
        Mark("joined");
        var hint = await Until(() => Hint() ?? (Section("ALL CHOICES").Contains("Nothing to do until the opponent moves") ? (Control)_main : null), 20, "hint-or-wait");
        if (hint is Button)
        {
            await DecisionCardCheck();
            Mark("decider");
            await Signal("hold", 60);
            await Press(Hint(), Key.Enter, "hint-enter");
            var sent = await Until(() => Section("LAST COMMAND").StartsWith("SENT:", StringComparison.Ordinal) ? Section("LAST COMMAND") : null, 10, "sent");
            Check("hint-sent-shown", sent is not null, Section("LAST COMMAND"));
            Check("one-command-at-a-time", Hint() is null && Section("ALL CHOICES").Contains("waiting for the server's answer"), Section("ALL CHOICES").Replace('\n', '|'));
            await Shot($"{_role}-sent");
            Mark("sent");
            var done = await Until(() => Section("LAST COMMAND").StartsWith("DONE:", StringComparison.Ordinal) ? Section("LAST COMMAND") : null, 20, "done");
            Check("hint-done-shown", done is not null, Section("LAST COMMAND"));
        }
        await Until(() => LogText().Contains(" zone.") ? "ok" : null, 20, "zone-chosen");
        await Frames(5);
        Check($"zone-event-shown", LogText().Contains(" zone."), Lines(LogText()).LastOrDefault() ?? "");
        var actions = Section("ALL CHOICES");
        Check("positional-not-offered-explained", actions.Contains("on the battlefield") || actions.Contains("Nothing to do until the opponent moves"), actions.Replace('\n', '|'));
        await Shot($"{_role}-zone");
        Dump("zone");
        await PlacementPreviewChecks();
        Mark("zone-done");
    }

    // Stage N3: a choice that belongs to no model (here the deployment zone) is on a card over the battlefield, titled
    // with what is being chosen, with the same choices as the Menu's list, in the same order; it covers no corner icon.
    private async Task DecisionCardCheck()
    {
        // The card is laid out over a few frames after it shows (its title wraps once it has its width).
        await Frames(4);
        var main = (Main)_main;
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        var card = main.DecisionCard;
        var shown = Controls<Button>().Where(b => b.HasMeta("decision") && b.IsVisibleInTree() && !b.IsQueuedForDeletion()).Select(b => b.Text).ToList();
        var listed = main.MenuChoices.Select(b => b.Text).ToList();
        var title = Controls<Godot.Label>().FirstOrDefault(l => card.IsAncestorOf(l) && l.IsVisibleInTree())?.Text ?? "";
        var rect = card.GetGlobalRect();
        var field = board?.GetGlobalRect();
        var icons = main.CornerIcons.GetGlobalRect();
        var onField = field is { } f && f.Encloses(rect) && rect.Position.Y >= f.Position.Y + board!.TopInset - 1;
        Check("decision-card", card.IsVisibleInTree() && onField && !rect.Intersects(icons) && shown.Count > 0 && shown.SequenceEqual(listed)
            && title.StartsWith("YOUR CHOICE: which deployment zone", StringComparison.Ordinal) && Hint() is { } first && card.IsAncestorOf(first),
            $"card {rect} (needs {card.GetCombinedMinimumSize()}; {string.Join(", ", All(card).OfType<Control>().Where(c => c.Visible).Select(c => $"{c.GetType().Name} {c.Size} min {c.GetCombinedMinimumSize()}"))}) on the battlefield {field}: {onField}; title \"{title}\"; choices {string.Join(" / ", shown)}; the Menu lists {string.Join(" / ", listed)}; corner icons {icons}");
    }

    // An event line by the opponent of the host (the host is always Seat One): "[22] Two activates b1." or "[23] b1 moves …".
    // "Two activates first." is left out: the initiative holder, possibly the host, chooses it.
    private static bool IsOpponentEvent(string line)
    {
        var text = line[(line.IndexOf("] ", StringComparison.Ordinal) + 2)..];
        return (text.StartsWith("Two ", StringComparison.Ordinal) && text != "Two activates first.")
            || (text.Length > 2 && text[0] == 'b' && char.IsAsciiDigit(text[1]) && text[2] == ' ');
    }

    // The host activates and ends activations with hint buttons while trench-cli plays the other seat, until the first
    // turn is scored. The other seat's events arrive without a reconnect. Focus must survive the redraws they cause.
    private async Task PlayActivations()
    {
        var connections = 0;
        var presses = 0;
        var liveEvents = 0;
        var focusChecked = false;
        var previewsChecked = false;
        var meleeTried = new HashSet<string>();
        // The opponent's events (Seat Two and its models b1..b4) seen arriving while connected, whenever they arrive:
        // while the host waits for the opponent, and while it waits for the answer to its own command.
        var seen = Lines(LogText()).Count;
        void CountOpponentEvents()
        {
            var lines = Lines(LogText());
            if (Banner().StartsWith("Connection: Connected", StringComparison.Ordinal))
            {
                liveEvents += lines.Skip(seen).Count(IsOpponentEvent);
            }
            seen = Math.Max(seen, lines.Count);
        }
        // Play until a turn is scored after taking the seat back. trench-cli may already have finished the turn it played
        // for this seat (it is stopped from outside, so how far it gets depends on the machine); then the next turn counts.
        var start = seen;
        bool TurnScoredSinceStart() => Lines(LogText()).Skip(start).Any(l => l.Contains("scoring") || l.Contains("MATCH ENDED"));
        bool MatchEnded() => Lines(LogText()).Skip(start).Any(l => l.Contains("MATCH ENDED"));
        var earlier = Lines(LogText()).Count(IsOpponentEvent);
        // On a fast machine trench-cli can finish the opponent's activations of this turn before the host takes its seat
        // back; then the turn is scored with no opponent event to see, so play on into the next turn until one arrives.
        var deadline = Time.GetTicksMsec() + 240_000;
        // The previews also need one fresh activation of the host's (see below), so play on until it has had one. The
        // hint buttons too: when trench-cli played most of the turn, the host may get a single activation in it (Windows
        // run at ba86efb: 1 press), so play on until two have been pressed and the focus after one was checked.
        bool HintsDone() => presses >= 2 && focusChecked;
        while (Time.GetTicksMsec() < deadline && !(TurnScoredSinceStart() && (liveEvents > 0 || MatchEnded()) && (previewsChecked || MatchEnded()) && (HintsDone() || MatchEnded())) && presses < 60)
        {
            var before = Lines(LogText()).Count;
            // The previews need an activation that has done nothing yet: when the host takes its seat back in the middle
            // of an activation trench-cli started (it already moved or shot), they wait for the host's next activation.
            if (!previewsChecked && Hint() is not null && Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { } board
                && board.Interaction.Available.Contains(InteractionMode.Move)
                && Section("MATCH").Contains("is activating. Done so far: nothing yet", StringComparison.Ordinal))
            {
                previewsChecked = true;
                await ActionPreviewChecks(board);
                CountOpponentEvents();
                continue;
            }
            if (previewsChecked && Hint() is not null && Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { } later)
            {
                if (later.Interaction.Available.Contains(InteractionMode.Charge) && !(_shootSent && _chargeSent && _fightSent) && !meleeTried.Contains(later.Interaction.Available.Count + ":" + Section("MATCH")))
                {
                    meleeTried.Add(later.Interaction.Available.Count + ":" + Section("MATCH"));
                    await MeleeFromTheBattlefield(later);
                    CountOpponentEvents();
                    continue;
                }
            }
            // A on the battlefield activates the selected model, at the first chance (before or after the previews).
            if (!_activateChecked && Hint() is { } activate && activate.Text.StartsWith("Activate ", StringComparison.Ordinal)
                && Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { } chooser && await ActivateByKey(chooser))
            {
                presses++;
                CountOpponentEvents();
                continue;
            }
            if (Hint() is { } hint)
            {
                await Press(hint, Key.Enter, null);
                presses++;
                await Until(() => Section("LAST COMMAND").StartsWith("SENT:", StringComparison.Ordinal) ? null : "answered", 20, "answer");
                CountOpponentEvents();
                if (!Section("LAST COMMAND").StartsWith("DONE:", StringComparison.Ordinal))
                {
                    Check("activation-hint-done", false, Section("LAST COMMAND"));
                }
                if (!focusChecked)
                {
                    // The pressed button is gone after the answer; the focus must land on another control, not vanish.
                    focusChecked = true;
                    await Frames(3);
                    Check("focus-after-hint-answered", Focused() is Button { Visible: true } next && !next.IsQueuedForDeletion(), $"focus after the answer: {Describe(Focused())}");
                }
                continue;
            }
            var changed = await Until(() => Lines(LogText()).Count > before || Hint() is not null ? "changed" : null, 30, "opponent");
            CountOpponentEvents();
            if (changed is null)
            {
                break;
            }
            if (!Banner().StartsWith("Connection: Connected", StringComparison.Ordinal))
            {
                connections++;
            }
        }
        Check("activation-hints-used", presses >= 2, $"{presses} hint buttons pressed (activate / end activation)");
        Check("live-opponent-events", liveEvents > 0 && connections == 0, $"{liveEvents} opponent event lines arrived while connected; {connections} times not connected; {earlier} opponent event lines before the host played");
        Check("turn-scored", TurnScoredSinceStart(), Lines(LogText()).LastOrDefault() ?? "");
        Check("vp-shown", Section("MATCH").Contains("VP "), Section("MATCH").Replace('\n', '|'));
        // Stage N3: the combat log is a drawer; opened, it shows the newest row.
        ((Main)_main).OpenLog(true);
        await Frames(4);
        Check("event-list-shows-newest", EventListAtBottom(), $"event list scrolled to {EventList()?.ScrollVertical} of {EventList()?.GetVScrollBar().MaxValue}");
        await Shot("host-played");
        ((Main)_main).OpenLog(false);
    }

    private async Task GapsDialogChecks()
    {
        var gaps = GapsDialog();
        Check("gaps-shown-at-first-match", gaps?.Visible == true, gaps is null ? "no rules dialog" : $"visible={gaps.Visible}");
        Check("gaps-lists-rules", gaps is not null && gaps.DialogText.Split('\n').Length >= 8, $"{gaps?.DialogText.Split('\n').Length} lines");
        await Shot("host-gaps");
        await KeyPress(Key.Escape);
        Check("gaps-escape-closes", gaps?.Visible == false, $"visible={gaps?.Visible}");
        await KeyPress(Key.F1);
        Check("gaps-f1-opens", gaps?.Visible == true, $"visible={gaps?.Visible}");
        await KeyPress(Key.Enter);
        Check("gaps-enter-closes", gaps?.Visible == false, $"visible={gaps?.Visible} (Enter on the OK button)");
        // Proposal G3: the Menu is folded at first (the match code, settings and keys are not on screen), and a click on
        // Menu shows them; the rules button is pressed from there.
        var main = (Main)_main;
        var code = Controls<Godot.Label>().FirstOrDefault(l => l.Text.StartsWith("Match code ", StringComparison.Ordinal));
        Check("hud-menu-folded", !main.MenuOpen && code is not null && !code.IsVisibleInTree() && Option("Text 100%") is null && Strip().Length > 0,
            $"menu open {main.MenuOpen}; code line shown {code?.IsVisibleInTree()}; HUD: {Strip()}");
        await ClickButton(main.MenuButton);
        await Frames(2);
        var opened = main.MenuOpen && code?.IsVisibleInTree() == true && Option("Text 100%") is not null && ButtonNamed("Rules in this build (F1)")?.IsVisibleInTree() == true;
        await Press(ButtonNamed("Rules in this build (F1)"), Key.Space, "rules-button-space");
        Check("gaps-button-space-opens", gaps?.Visible == true, $"visible={gaps?.Visible}");
        await KeyPress(Key.Escape);
        Check("gaps-escape-closes-again", gaps?.Visible == false, $"visible={gaps?.Visible}");
        await ClickButton(main.MenuButton);
        await Frames(2);
        Check("hud-menu-opens-and-closes", opened && !main.MenuOpen && code?.IsVisibleInTree() == false, $"opened with everything shown: {opened}; closed again: {!main.MenuOpen}");
    }

    // M7.4 stage 4a: the 3D battlefield shows the deployed match, its camera keeps the table in view, screen points map
    // back to the right inches, and models can be selected with keys and the mouse. Read-only: nothing is sent.
    private async Task BoardChecks()
    {
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        var scene = board?.Scene;
        // Every model the MODELS column lists as on the table (deployed, not out of action) is on the battlefield.
        var onTable = Section("MODELS").Split('\n').Where(l => l.StartsWith('[') && !l.Contains("not deployed") && !l.Contains("Out of action")).ToList();
        Check("board-shown", scene is { Terrain.Count: 9, Zones.Count: 2 } && scene.Models.Count == onTable.Count && onTable.Count > 0
            && onTable.All(l => scene.Models.Any(m => l.StartsWith($"[{m.SeatLetter}] {m.Name}:", StringComparison.Ordinal)))
            && BoardInfo().Contains("Table 36.0\" x 36.0\""),
            scene is null ? "no battlefield" : $"{scene.Models.Count} models ({onTable.Count} on the table in MODELS), {scene.Terrain.Count} terrain pieces, {scene.Zones.Count} zones; {BoardInfo().Split('\n')[0]}");
        if (board is null || scene is null)
        {
            return;
        }
        // Proposal G: every model carries its short id ("A2") on the battlefield; the full name is in the panel.
        var unlabelled = scene.Models.Where(m => board.IdLabelOf(m.Id)?.StartsWith(UnitPanel.ShortId(m.Id), StringComparison.Ordinal) != true).Select(m => m.Name).ToList();
        Check("board-models-labelled", unlabelled.Count == 0 && scene.Models.All(m => m.Label.StartsWith($"[{m.SeatLetter}] ", StringComparison.Ordinal)),
            unlabelled.Count == 0 ? string.Join(" | ", scene.Models.Select(m => board.IdLabelOf(m.Id))) : $"no short id for {string.Join(", ", unlabelled)}");
        await LabelLayoutChecks(board, "board");
        await LayoutChecks(board);
        await SeeThroughChecks(board, scene);
        var reached = await FocusByTab(board, 80);
        Check("board-tab-focus", reached, $"focus on {Describe(Focused())}");
        if (!reached)
        {
            return;
        }

        await KeyPress(Key.F);
        await Frames(3);
        Check("board-fit-angled", !board.TopDown && board.TableInView(0.01f) && AllModelsInView(board, scene), $"camera {board.CameraText}");
        await Shot("board-angled");
        Check("board-pick-roundtrip", PickRoundTrip(board, scene, out var angled), angled);

        var before = board.Camera.Position;
        await KeyPress(Key.Equal);
        await Frames(2);
        var zoomed = board.Camera.Position.DistanceTo(new Vector3(18, 0, 18)) < before.DistanceTo(new Vector3(18, 0, 18));
        await KeyPress(Key.Left);
        await Frames(2);
        var panned = board.Camera.Position.X < before.X - 0.5f;
        await KeyPress(Key.F);
        await Frames(3);
        Check("board-zoom-pan-fit-keys", zoomed && panned && board.TableInView(0.01f), $"zoomed in: {zoomed}; panned left: {panned}; F fits again: {board.TableInView(0.01f)}");

        await KeyPress(Key.E);
        await Frames(3);
        var turned = board.Yaw == 90 && board.CameraText.Contains("facing west", StringComparison.Ordinal) && board.TableInView(0.01f) && AllModelsInView(board, scene);
        await KeyPress(Key.Q);
        await Frames(3);
        Check("board-turn-keys", turned && board.Yaw == 0, $"E turned to 90 and kept the table in view: {turned}; Q back to {board.Yaw}");

        await KeyPress(Key.T);
        await Frames(3);
        var top = board.TopDown && board.TableInView(0.01f) && AllModelsInView(board, scene) && BoardInfo().Contains("camera top-down", StringComparison.Ordinal);
        Check("board-top-down", top, $"camera {board.CameraText}");
        await Shot("board-top-down");
        Check("board-pick-roundtrip-top-down", PickRoundTrip(board, scene, out var flat), flat);
        await KeyPress(Key.T);
        await Frames(3);

        // Start from no selection: when the seat is taken back during one of its activations, the activating model is
        // already selected (so its bar shows), and N would go on from it, possibly past the last model of this seat.
        board.Select(null);
        await Frames(2);
        await KeyPress(Key.N);
        await Frames(2);
        var first = board.Selected;
        await UnitTabCheck(board);
        await UnitCardCollapsedCheck(board);
        await ArtFallbackCheck(board);
        await ReadableCheck(board);
        UnitFiguresCheck(board);
        GroundDecorCheck(board);
        TerrainModelsCheck(board);
        UiThemeCheck();
        var info = PanelText;
        Check("board-select-key", first is { Yours: true }
            && Section("MODELS").Contains($"[{first.SeatLetter}] {first.Name}:", StringComparison.Ordinal)
            && ((Main)_main).PanelView?.Title == UnitPanel.Heading(first),
            first is null ? "nothing selected" : $"N selected {first.Name}; {info.Split('\n')[0]}");
        await KeyPress(Key.P);
        await Frames(2);
        Check("board-previous-key", board.Selected?.Id == scene.Next(first?.Id, forward: false)?.Id && board.Selected?.Id != first?.Id, $"P selected {board.Selected?.Name}");

        // A real mouse click (left button) on an opponent's model selects it.
        var target = scene.Models.First(m => !m.Yours);
        var clicked = false;
        await MouseOn(board);
        var local = await ClickableSpotOf(board, target.Id);
        if (local is { } at)
        {
            var global = board.GetGlobalTransformWithCanvas() * at;
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = global, GlobalPosition = global });
                await Frames(2);
            }
            clicked = board.Selected?.Id == target.Id;
        }
        Check("board-click-selects", clicked, $"clicked at {local} for {target.Name}; selected {board.Selected?.Name ?? "nothing"}");
        await Frames(2);
        var panel = ((Main)_main).PanelView;
        Check("panel-unit", panel is not null && panel.Title == UnitPanel.Heading(target) && PanelHas(Words.Status(target.Status))
            && (panel.Unavailable is null || panel.Unavailable.StartsWith("— Opponent's unit", StringComparison.Ordinal)),
            $"panel: {PanelText.Replace('\n', '|')}");
        await CameraChecks(board, scene);
        Dump("board");
    }

    // QoL stage E: Home centres on the selected model; the wheel zooms towards the pointer (the table point under it stays
    // under it); a right-click that shakes a few pixels does not move the camera. F fits the table again after each.
    private async Task CameraChecks(BoardView board, BoardScene scene)
    {
        await MouseOn(board);
        var selected = board.Selected;
        await FocusByTab(board, 60);
        await KeyPress(Key.Home);
        await Frames(3);
        var centred = selected is not null && Math.Abs(board.CameraTarget.X - selected.X) < 0.01 && Math.Abs(board.CameraTarget.Z - selected.Y) < 0.01
            && board.ScreenOf(selected.X, selected.Y, selected.Standing) is { } onScreen && onScreen.DistanceTo(board.Size / 2) < board.Size.Y * 0.1f;
        Check("board-home-centres", centred, $"selected {selected?.Name} at ({selected?.X:0.0}, {selected?.Y:0.0}); camera looks at ({board.CameraTarget.X:0.0}, {board.CameraTarget.Z:0.0})");
        await Shot("board-home-centred");
        await KeyPress(Key.F);
        await Frames(3);

        // The wheel, a quarter of the way in from the top-left: the table point there stays there.
        var at = board.Size * 0.3f + new Vector2(board.Size.X * 0.1f, 0);
        var before = board.TableAt(at);
        var distance = board.Camera.Position.DistanceTo(board.CameraTarget);
        var global = board.GetGlobalTransformWithCanvas() * at;
        // A real wheel notch is a press and a release; a press left unreleased would keep later clicks on the battlefield.
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = pressed, Position = global, GlobalPosition = global });
            await Frames(2);
        }
        await Frames(1);
        var after = board.TableAt(at);
        var closer = board.Camera.Position.DistanceTo(board.CameraTarget) < distance - 0.01f;
        var kept = before is { } a && after is { } b && Math.Abs(a.X - b.X) < 0.3 && Math.Abs(a.Y - b.Y) < 0.3;
        Check("board-wheel-zooms-to-pointer", closer && kept, $"zoomed in: {closer}; table point under the pointer {before} -> {after}");
        await KeyPress(Key.F);
        await Frames(3);

        // A shaky right-click (3 pixels) does not pan.
        var camera = board.Camera.Position;
        var press = board.GetGlobalTransformWithCanvas() * (board.Size * 0.5f + new Vector2(0, board.Size.Y * 0.35f));
        var shake = press + new Vector2(3, 2);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = press, GlobalPosition = press });
        await Frames(2);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = shake, GlobalPosition = shake, Relative = new Vector2(3, 2), ButtonMask = MouseButtonMask.Right });
        await Frames(2);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = false, Position = shake, GlobalPosition = shake });
        await Frames(3);
        Check("board-shaky-right-click-no-pan", board.Camera.Position.IsEqualApprox(camera), $"camera {camera} -> {board.Camera.Position}");
        // The battlefield keeps taking the mouse, as it did after the click check before these camera checks.
        await KeyPress(Key.F);
        await Frames(3);
    }

    // M7.4 stage 4b, on the deploying seat's turn: placing a model is previewed with the keyboard cursor, inside and
    // outside the deployment zone, with the rule's reason when refused; getting it ready sends nothing.
    private async Task PlacementPreviewChecks()
    {
        // Who deploys first is settled by a roll-off after the zone is chosen; wait until this client has seen it.
        await Until(() => LogText().Contains(" deploys first.", StringComparison.Ordinal) ? "ok" : null, 20, "deployment-order");
        await Frames(3);
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        if (board is null || !board.Interaction.Available.Contains(InteractionMode.Place))
        {
            Mark("not-deploying");
            return;
        }
        Mark("deploying");
        var lastCommand = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        if (!await FocusByTab(board, 80))
        {
            Check("board-place-preview", false, $"Tab never reached the battlefield; focus on {Describe(Focused())}");
            return;
        }
        var interaction = board.Interaction;
        await MouseOff(board);
        await KeyPress(Key.L);
        var preview = interaction.Preview;
        Check("board-place-preview", interaction.Mode == InteractionMode.Place && preview is { Legal: true } && PanelHas($"PLACE {UnitPanel.ShortId(preview.Model)} → ")
            && InPanel(board, UnitPanelView.PreviewLine) && OffField(board, Preview.Caveat) && PanelHas($"→ {preview.Path[0].At}"),
            $"cursor {interaction.Cursor}; {preview?.Headline}; panel: {PanelText.Replace('\n', '|')}; labels: {string.Join(" / ", board.OverlayTexts)}");
        await Shot($"{_role}-place-preview");

        var start = interaction.Cursor;
        await KeyPress(Key.Right);
        var half = interaction.Cursor;
        await KeyPress(Key.Right, shift: true);
        var two = interaction.Cursor;
        Check("board-cursor-steps", Near(half, start.X + 0.5, start.Y) && Near(two, start.X + 2.5, start.Y) && PanelHas($"→ {two}"),
            $"start {start}; Right {half}; Shift+Right {two}");

        // Towards the middle of the table, 2" at a time, until the preview refuses (outside the zone).
        var (towards, back) = Math.Abs(18 - start.X) > Math.Abs(18 - start.Y)
            ? (start.X < 18 ? (Key.Right, Key.Left) : (Key.Left, Key.Right))
            : (start.Y < 18 ? (Key.Down, Key.Up) : (Key.Up, Key.Down));
        var steps = 0;
        while (steps < 14 && interaction.Preview is { Legal: true })
        {
            await KeyPress(towards, shift: true);
            steps++;
        }
        var refused = interaction.Preview;
        Check("board-place-refused-reason", refused?.Refusal is { } r && InPanel(board, $"REFUSED: {r.Text}")
            && ((Main)_main).PanelView?.Details.Contains($"Rule: {r.RuleRef}") == true,
            $"after {steps} steps of 2\" to {interaction.Cursor}: {refused?.Headline}");
        await Shot($"{_role}-place-refused");
        // Stage 4c: a refusing preview is not sent on the first confirmation.
        await KeyPress(Key.Space);
        Check("board-refused-preview-not-sent", interaction.Pending is null && interaction.Answer is null
            && (interaction.Notice ?? "").StartsWith("Not sent: the preview says the server would refuse.", StringComparison.Ordinal)
            && Section("LAST COMMAND") == lastCommand && Lines(LogText()).Count == events,
            $"notice: {interaction.Notice}; last command unchanged: {Section("LAST COMMAND") == lastCommand}; events {events} -> {Lines(LogText()).Count}");
        await KeyPress(Key.Escape);
        Check("board-escape-cancels", interaction.Mode == InteractionMode.None && board.OverlayTexts.Count == 0 && !All(board).OfType<Label3D>().Any(l => !l.IsQueuedForDeletion() && l.Text.Contains(Preview.Caveat, StringComparison.Ordinal)),
            $"mode {interaction.Mode}; {board.OverlayTexts.Count} preview labels left");

        // Confirmed twice, it is sent anyway, and the server's refusal is shown (the server decides, not the preview).
        await MouseOff(board);
        await KeyPress(Key.L);
        steps = 0;
        while (steps < 14 && interaction.Preview is { Legal: true })
        {
            await KeyPress(towards, shift: true);
            steps++;
        }
        await KeyPress(Key.Space);
        await KeyPress(Key.Space);
        var refusedAnswer = await Answered(lastCommand);
        Check("board-send-refused-shown", refusedAnswer.StartsWith("REFUSED BY THE RULES:", StringComparison.Ordinal)
            && (interaction.Notice ?? "").StartsWith("REFUSED BY THE RULES:", StringComparison.Ordinal) && PanelHas(interaction.Notice!)
            && InPanel(board, "REFUSED BY THE RULES:") && interaction.Mode == InteractionMode.Place && Lines(LogText()).Count == events,
            $"last command: {refusedAnswer}; battlefield: {interaction.Notice}; events {events} -> {Lines(LogText()).Count}");
        await Shot($"{_role}-place-refused-by-server");

        // Back to the zone centre: one confirmation sends the legal placement once, and the server's events place it.
        await MouseOff(board);
        for (var i = 0; i < steps; i++)
        {
            await KeyPress(back, shift: true);
        }
        var placing = interaction.Preview;
        var before = Section("LAST COMMAND");
        await KeyPress(Key.Space);
        var placed = await Answered(before);
        var deployedLine = await Until(() => Lines(LogText()).Skip(events).FirstOrDefault(l => l.Contains(" sets up ", StringComparison.Ordinal)), 10, "placed");
        await Frames(3);
        var shape = placing is null ? null : board.Scene?.Find(placing.Model);
        Check("board-send-place", placing is { Legal: true } && placed.StartsWith("DONE:", StringComparison.Ordinal) && placed.Contains(Interaction.Describe(placing), StringComparison.Ordinal) && deployedLine is not null
            && shape is not null && Near(new TablePoint(shape.X, shape.Y), placing.Path[0].At.X, placing.Path[0].At.Y)
            && (interaction.Notice ?? "").StartsWith("DONE: Place ", StringComparison.Ordinal) && Lines(LogText()).Skip(events).Count(l => l.Contains(" sets up ", StringComparison.Ordinal)) == 1,
            $"last command: {placed}; event: {deployedLine}; on the battlefield: {shape?.Text ?? "missing"}; notice: {interaction.Notice}");
        await Shot($"{_role}-placed");
    }

    // The server's answer to the command just sent: the LAST COMMAND text once it is neither the old text nor SENT.
    private async Task<string> Answered(string before) =>
        await Until(() => Section("LAST COMMAND") is var now && now != before && !now.StartsWith("SENT:", StringComparison.Ordinal) ? now : null, 20, "answer") ?? Section("LAST COMMAND");

    // M7.4 stage 4b, during the host's own activation: Move with waypoints (keys and mouse), Shoot with the rules' sight
    // rays and target cycling (keys and mouse), and Charge with its reach. Nothing is sent.
    private async Task ActionPreviewChecks(BoardView board)
    {
        var lastCommand = Section("LAST COMMAND");
        var interaction = board.Interaction;
        // Proposal P1: the card is opened, and laid out, before anything on it is read or measured.
        _ = Opened;
        await Frames(3);
        if (!await FocusByTab(board, 80) || board.Scene is not { } scene)
        {
            Check("board-move-preview", false, $"Tab never reached the battlefield; focus on {Describe(Focused())}");
            return;
        }
        await MouseOff(board);
        await KeyPress(Key.M);
        var actor = scene.Find(interaction.Actor);
        var startOk = actor is not null && Near(interaction.Cursor, actor.X, actor.Y);
        await KeyPress(Key.Right);
        await KeyPress(Key.Right);
        await KeyPress(Key.Enter);
        await KeyPress(Key.Down);
        await KeyPress(Key.Down);
        var move = interaction.Preview;
        var verdict = move is { Legal: true } ? "LOOKS LEGAL" : "REFUSED";
        Check("board-move-preview", startOk && move is { Kind: PreviewKind.Move } && move.Path.Count == 3 && interaction.Waypoints.Count == 1
            && InPanel(board, $"MOVE → {move.Path[^1].At}") && InPanel(board, $"{BoardScene.Inch(move.Path[^1].Inches)} used") && (move.Legal || PanelHas("REFUSED: "))
            && board.OverlayTexts.Contains(BoardScene.Inch(move.Path[1].Inches)),
            $"from {actor?.Text}; {move?.Headline}; path {string.Join(" -> ", move?.Path.Select(p => $"{p.At} {BoardScene.Inch(p.Inches)}") ?? [])}; labels: {string.Join(" / ", board.OverlayTexts)}");
        // Line-of-sight stage L6: from the end of an accepted path every enemy has the icon the rules give from there.
        var fromThere = interaction.DestinationSights();
        var iconsDrawn = board.SightIconsDrawn;
        Check("board-move-sight-icons", move is { Legal: false } ? iconsDrawn.Count == 0
                : fromThere.Count > 0 && iconsDrawn.Count == fromThere.Count && fromThere.All(f => iconsDrawn.TryGetValue(f.Model, out var d) && d == f),
            $"{(move is { Legal: true } ? "accepted" : "refused")} path; {fromThere.Count} enemies, {iconsDrawn.Count} icons: {string.Join(", ", fromThere.Select(f => $"{f.Model.Value} {TargetSights.Words(f)}"))}");
        // Stage B: the card says how far (the rules' path cost), of how much, what is left and the straight line; a
        // see-through ghost marks the end while the real model has not moved.
        IReadOnlyList<string> card = move is null ? [] : PreviewCard.Lines(move);
        var ghost = board.GhostAt is { } g && move is not null && Near(g, move.Path[^1].At.X, move.Path[^1].At.Y, 0.01);
        var still = actor is not null && board.Scene?.Find(actor.Id) is { } real && Near(new TablePoint(real.X, real.Y), actor.X, actor.Y, 0.001);
        Check("board-preview-card-move", move is not null && move.Left is not null && InPanel(board, $"used of {BoardScene.Inch(move.Allowance!.Value)} ({BoardScene.Inch(move.Left.Value)} left)")
            && InPanel(board, "straight line ") && card.Skip(1).Where(l => move.Refusal is not { } r || l != $"{r.Text} ({r.RuleRef})").All(l => InPanel(board, l)) && ghost && still,
            $"card: {string.Join(" | ", card)}; panel: {PanelText.Replace('\n', '|')}; ghost at {board.GhostAt}; real model unmoved: {still}");
        await PanelDetailsChecks(board);
        _ = Opened;
        await Frames(2);
        var confirmAtMove = Opened.PanelConfirm.GetGlobalRect();
        await CloseShot(board, actor?.Id, "host-move-preview");
        await KeyPress(Key.Backspace);
        var removed = interaction.Waypoints.Count == 0;

        // The mouse: moving over the table moves the cursor (throttled), and Shift+click fixes a waypoint there (a plain
        // click on a spot the preview accepts would send the move).
        var hoverAt = (X: Math.Clamp((actor?.X ?? 18) + 1.5, 1, 35), Y: Math.Clamp((actor?.Y ?? 18) - 1.0, 1, 35));
        var hovered = false;
        var clickedPoint = false;
        await MouseOn(board);
        if (actor is not null && (board.ScreenOf(hoverAt.X, hoverAt.Y) is not { } seen || !Clickable(board, seen)))
        {
            board.CentreOn(actor.Id);
            await Frames(8);
        }
        if (board.ScreenOf(hoverAt.X, hoverAt.Y) is { } local)
        {
            var global = board.GetGlobalTransformWithCanvas() * local;
            Input.ParseInputEvent(new InputEventMouseMotion { Position = global, GlobalPosition = global });
            hovered = await Until(() => Near(interaction.Cursor, hoverAt.X, hoverAt.Y, 0.15) ? "ok" : null, 3, "hover") is not null;
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, ShiftPressed = true, Position = global, GlobalPosition = global });
                await Frames(2);
            }
            clickedPoint = interaction.Waypoints.Count == 1 && Near(interaction.Waypoints[0], hoverAt.X, hoverAt.Y, 0.15) && interaction.Pending is null;
        }
        Check("board-mouse-path", removed && hovered && clickedPoint, $"Backspace removed the waypoint: {removed}; hover moved the cursor to {interaction.Cursor} (wanted ({hoverAt.X:0.0}, {hoverAt.Y:0.0})): {hovered}; Shift+click fixed a waypoint and sent nothing: {clickedPoint}");
        var hadGhost = board.GhostAt is not null;
        await KeyPress(Key.Escape);
        await Frames(2);
        Check("board-preview-cancel-clears", hadGhost && board.GhostAt is null && board.OverlayTexts.Count == 0 && interaction.Mode == InteractionMode.None
            && interaction.Pending is null && Section("LAST COMMAND") == lastCommand,
            $"ghost before Esc: {hadGhost}, after: {board.GhostAt}; labels: {board.OverlayTexts.Count}; mode {interaction.Mode}; last command unchanged: {Section("LAST COMMAND") == lastCommand}");
        await HoverInspectCheck(board, scene, lastCommand);
        await DoubleClickChecks(board, scene, lastCommand);
        await ObjectiveChecks(board, lastCommand);
        await ScenarioCardChecks(board, lastCommand);
        await MouseOff(board);

        // Shoot: the rules' own sight rays, distance and cover, on the battlefield and in the text.
        await KeyPress(Key.S);
        // Stage N1: starting Shoot (S) or Combat (C) chooses no target and sends nothing.
        await NoAutoTargetCheck(board, lastCommand);
        await KeyPress(Key.N);
        var targets = interaction.Targets();
        Preview? shot = null;
        for (var i = 0; i < targets.Count; i++)
        {
            shot = interaction.Preview;
            if (shot is { Rays.Count: > 0 })
            {
                break;
            }
            await KeyPress(Key.N);
        }
        // The preview shown now (when no target had sight rays, the last N moved on from the one read above: Windows run
        // at 099dbc8, where the line drawn was the next target's), once the battlefield has drawn it.
        await Frames(2);
        shot = interaction.Preview;
        var early = shot?.Refusal?.Code is Rules.Core.ReasonCode.AttackerEngaged or Rules.Core.ReasonCode.NoRangedWeapon;
        var sightShown = shot is { Rays.Count: > 0 } && InPanel(board, "SHOOT → ") && (shot.Legal || InPanel(board, $"REFUSED: {shot.Refusal!.Text}"))
            && InPanel(board, $"of {shot.Rays.Count} sight rays clear") && InPanel(board, "Distance ");
        Check("board-shoot-preview", sightShown || (early && InPanel(board, shot!.Refusal!.Text)),
            $"{shot?.Headline}; {shot?.Rays.Count} rays, {shot?.Rays.Count(r => r.Clear)} clear; labels: {string.Join(" / ", board.OverlayTexts)}");
        TargetLineCheck(board, shot);
        // Line-of-sight stage L5: the chosen target's shot guide is drawn, the piece giving cover is the one outlined, and
        // the panel says the rules and the guide apart. Visual pass Stage 2: no 3 x 3 picture or GUIDE tag on the
        // battlefield; the target's eye and shield are drawn larger with the caption the rules' sight and cover give.
        var guideWords = shot is null ? null : ShotGuide.Words(shot.Rays);
        var wantedCaption = shot?.Target is { } aimedAt && board.SightIconsDrawn.TryGetValue(aimedAt, out var aimedSight) ? TargetSights.Caption(aimedSight) : null;
        Check("board-shot-guide", early || (shot?.Target is { } guided && guideWords is not null && board.GuideDrawnFor == guided
                && wantedCaption is not null && board.GuideCaption == wantedCaption && board.OverlayTexts.Contains(wantedCaption)
                && !board.OverlayTexts.Contains(ShotGuide.Label.ToUpperInvariant()) && board.GuideOutline == shot.CoverId
                // Run 321's picture: the larger eye was drawn over its caption. It must sit wholly above it.
                && board.GuideEyeBox is { } eyeBox && board.GuideCaptionBox is { } captionBox && eyeBox.End.Y <= captionBox.Position.Y + 1
                && InPanel(board, guideWords) && InPanel(board, PreviewCard.RulesHeading)),
            $"guide for {board.GuideDrawnFor?.Value ?? "none"} (target {shot?.Target?.Value}), caption {board.GuideCaption ?? "none"} (rules: {wantedCaption ?? "none"}) at {board.GuideCaptionBox}, eye at {board.GuideEyeBox}, outline {board.GuideOutline ?? "none"} (cover {shot?.CoverId ?? "none"}); {guideWords}");
        await CloseShot(board, shot?.Target, "host-shot-guide");
        var aimed = interaction.Target is { } t && scene.Find(t) is { } targetShape ? targetShape : null;
        IReadOnlyList<string> targetCard = shot is null || aimed is null ? [] : PreviewCard.Lines(shot, aimed);
        Check("board-preview-card-target", early || (aimed is not null && InPanel(board, $"SHOOT → {UnitPanel.Heading(aimed)}") && InPanel(board, "Line of sight: ")
            && (InPanel(board, "Target in cover (") || InPanel(board, "Target not in cover"))
            && targetCard.Skip(1).Where(l => !l.StartsWith("target ", StringComparison.Ordinal) && (shot!.Refusal is not { } r || l != $"{r.Text} ({r.RuleRef})")).All(l => InPanel(board, l))),
            $"card: {string.Join(" | ", targetCard)}; panel: {PanelText.Replace('\n', '|')}");
        _ = Opened;
        await Frames(2);
        var confirmAtShoot = Opened.PanelConfirm.GetGlobalRect();
        Check("panel-confirm-cancel-fixed", confirmAtShoot.IsEqualApprox(confirmAtMove) && ((Main)_main).PanelCancel.GetGlobalRect().Position.Y == confirmAtShoot.Position.Y,
            $"Confirm at {confirmAtMove} for Move, {confirmAtShoot} for Shoot; Cancel at {((Main)_main).PanelCancel.GetGlobalRect()}");
        await CloseShot(board, interaction.Target, "host-shoot-preview");
        var current = interaction.Target;
        await KeyPress(Key.N);
        var expected = current is { } c && targets.IndexOf(c) is var at && at >= 0 ? targets[(at + 1) % targets.Count] : (Rules.Core.State.ModelId?)null;
        var cycled = targets.Count < 2 || interaction.Target == expected;
        var other = targets.Where(t => t != interaction.Target).Select(t => scene.Find(t)).FirstOrDefault(m => m is not null && board.ScreenOf(m.X, m.Y, m.Standing) is not null);
        var picked = targets.Count < 2;
        await MouseOn(board);
        if (other is not null && await ClickableSpotOf(board, other.Id) is not null)
        {
            await HoverTargetCheck(board, other, lastCommand);
            // The spot is read after pointing: pointing may have centred the camera on the model.
            var global = board.GetGlobalTransformWithCanvas() * (board.ScreenOf(other.X, other.Y, other.Standing) ?? Vector2.Zero);
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = global, GlobalPosition = global });
                await Frames(2);
            }
            picked = interaction.Target == other.Id;
        }
        await MouseOff(board);
        Check("board-target-cycle-and-click", targets.Count > 0 && cycled && picked, $"{targets.Count} enemy targets; N went to the next: {cycled}; a click picked {other?.Name ?? "nobody"}: {picked}");
        await DoubleClickTargetCheck(board, lastCommand);
        await CameraKeysCheck(board, lastCommand);

        await ActionKey(Key.C);
        var charge = interaction.Preview;
        var chargeShown = charge is not null && InPanel(board, "CHARGE → ") && OffField(board, Preview.Caveat)
            && (charge.Legal ? (charge.ChargePath.Count < 2 || board.OverlayTexts.Any(t => t is "ANY" or "SHORT" || t.EndsWith('+')))
                && (charge.ChargePath.Count < 2 || InPanel(board, "Charge roll") || InPanel(board, "stops short")) : InPanel(board, $"REFUSED: {charge.Refusal!.Text}"));
        // Stage K7: a charger without a Melee Weapon is told before it charges that it cannot Fight after it (p. 45).
        var unarmed = charge is not null && ((Main)_main).ServerState?.Setup?.ProfileOf(charge.Model) is { CanMakeMeleeAttack: false };
        var warned = InPanel(board, Previews.NoMeleeWeaponFact.TrimEnd('.'));
        Check("charge-warns-no-melee-weapon", charge is not null && warned == unarmed && charge.Facts.Contains(Previews.NoMeleeWeaponFact) == unarmed,
            $"{charge?.Model.Value}: no Melee Weapon {unarmed}; the panel says it cannot Fight: {warned}; panel: {PanelText.Replace('\n', '|')}");
        Check("board-charge-preview", chargeShown, $"{charge?.Headline}; {string.Join(" ", charge?.Facts ?? [])}; labels: {string.Join(" / ", board.OverlayTexts)}");
        await Shot("host-charge-preview");
        // The panel's Cancel, clicked with the mouse, stops choosing and sends nothing (as Esc does).
        await ClickButton(Opened.PanelCancel);
        Check("board-previews-send-nothing", interaction.Mode == InteractionMode.None && board.OverlayTexts.Count == 0 && Section("LAST COMMAND") == lastCommand && Hint() is not null,
            $"mode {interaction.Mode}; last command unchanged: {Section("LAST COMMAND") == lastCommand}; hint still offered: {Hint()?.Text}");
        Dump("previews");
        await ActionBarChecks(board);
        await ControlsChecks(board, lastCommand);

        // Stage 4c: a Move with the keyboard cursor, sent once with Space; the server's events move the model.
        var moved = await SendFirstLegalMove(board);
        Check("board-send-move", moved.Pass, moved.Detail);
        await Shot("host-moved");
        await LogClickChecks(board);
        await KeySheetCheck(board);

        // Then a Shoot at the first target the preview says is legal (if any), sent with Space.
        _shootSent = await SendFirstLegalTarget(board, Key.S, "board-send-shoot");

        // Then a Dash with the mouse alone, if the activation still offers one.
        await ClickDash(board);
    }

    // Proposal G: Details opens and closes in place and changes nothing else: the selection, the action, the preview,
    // LAST COMMAND and the event list stay as they were, and nothing is sent.
    private async Task PanelDetailsChecks(BoardView board)
    {
        var main = (Main)_main;
        var interaction = board.Interaction;
        var before = (board.Selected?.Id, interaction.Mode, interaction.Preview?.Command, Section("LAST COMMAND"), Lines(LogText()).Count);
        var button = All(main).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text.StartsWith("Details ", StringComparison.Ordinal));
        var opened = false;
        var closed = false;
        if (button is not null)
        {
            await ClickButton(button);
            opened = main.DetailsOpen && main.PanelView is { Details.Count: > 0 } view && view.Details.All(PanelHas);
            await ClickButton(button);
            closed = !main.DetailsOpen;
        }
        var after = (board.Selected?.Id, interaction.Mode, interaction.Preview?.Command, Section("LAST COMMAND"), Lines(LogText()).Count);
        Check("panel-details-keeps-preview", opened && closed && before == after && interaction.Pending is null,
            $"details button: {button?.Text}; opened with every detail shown: {opened}; closed: {closed}; before {before}; after {after}");
    }

    // The action bar next to the acting model: it shows exactly the actions the interaction offers plus End activation;
    // a real mouse click on Move starts choosing a move; a right-click on the battlefield cancels it and sends nothing.
    private async Task ActionBarChecks(BoardView board)
    {
        var interaction = board.Interaction;
        var lastCommand = Section("LAST COMMAND");
        await UnitCardClosedBarButtonsCheck(board);
        _ = Opened;
        await Frames(3);
        // Stage K6: Shoot, Charge and Fight are one Combat button (BarOffered).
        var offered = interaction.BarOffered.Select(Interaction.Words).ToList();
        var labels = board.BarLabels;
        Check("board-action-bar-shown", labels.Count > 0 && labels.Take(offered.Count).SequenceEqual(offered) && labels.Contains("End activation")
            && interaction.Available.Except(interaction.BarOffered).All(m => !labels.Contains(Interaction.Words(m))),
            $"bar: {string.Join(" / ", labels)}; offered: {string.Join(" / ", offered)}; available: {string.Join(" / ", interaction.Available)}");
        await Shot("host-action-bar");

        var started = false;
        if (board.BarButtonAt(Interaction.Words(InteractionMode.Move)) is { } at)
        {
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at });
                await Frames(2);
            }
            await Frames(2);
            // Proposal G: the bar next to the unit goes away while choosing; Confirm and Cancel are in the panel.
            started = interaction.Mode == InteractionMode.Move && board.BarLabels.Count == 0
                && ((Main)_main).PanelConfirm.Text == "Move here" && !((Main)_main).PanelCancel.Disabled;
        }
        Check("board-bar-click-starts-action", started, $"Move offered: {offered.Contains(Interaction.Words(InteractionMode.Move))}; mode {interaction.Mode}; bar: {string.Join(" / ", board.BarLabels)}");

        // The area the move can reach is drawn, and it is the rules' area (Interaction.ReachArea).
        await Frames(3);
        var area = interaction.ReachArea();
        Check("board-move-area-shown", started && area.Count > 0 && board.AreaPoints == area.Count, $"{board.AreaPoints} points drawn of {area.Count} in the area; reach {interaction.Reach()}\"");

        // A click beyond the model's movement is not sent: the mode stays, and a note above the model says why.
        var refusedShown = false;
        var refusedDetail = "no spot beyond the reach";
        await MouseOn(board);
        if (started && board.Scene is { } shown && shown.Find(interaction.Actor) is { } me && interaction.Reach() is { } reach
            && FarSpot(board, shown, me, reach + 1.5) is { } far)
        {
            var global = board.GetGlobalTransformWithCanvas() * far;
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = global, GlobalPosition = global });
                await Frames(2);
            }
            await Frames(2);
            refusedShown = interaction.Mode == InteractionMode.Move && interaction.Pending is null && Section("LAST COMMAND") == lastCommand
                && board.NoteTexts.Contains($"{me.Id.Value}: TOO FAR");
            refusedDetail = $"mode {interaction.Mode}; pending {interaction.Pending}; notes: {string.Join(" / ", board.NoteTexts)}; last command unchanged: {Section("LAST COMMAND") == lastCommand}";
        }
        Check("board-click-too-far-not-sent", refusedShown, refusedDetail);
        await Shot("host-too-far");

        var cancelled = false;
        await MouseOn(board);
        var free = board.Scene is { } scene ? FreeSpot(board, scene) : null;
        if (started && free is { } spot)
        {
            var global = board.GetGlobalTransformWithCanvas() * spot;
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = pressed, Position = global, GlobalPosition = global });
                await Frames(2);
            }
            cancelled = interaction.Mode == InteractionMode.None && interaction.Pending is null && board.OverlayTexts.Count == 0 && Section("LAST COMMAND") == lastCommand;
        }
        await MouseOff(board);
        if (interaction.Mode != InteractionMode.None)
        {
            await KeyPress(Key.Escape);
        }
        Check("board-right-click-cancels", cancelled, $"mode {interaction.Mode}; pending {interaction.Pending}; labels: {string.Join(" / ", board.OverlayTexts)}; last command unchanged: {Section("LAST COMMAND") == lastCommand}");
    }

    // A spot on the battlefield at least this far from the model and away from every model (board-local).
    private static Vector2? FarSpot(BoardView board, BoardScene scene, ModelShape from, double distance)
    {
        for (var x = 1.0; x <= 35; x += 2)
        {
            for (var y = 1.0; y <= 35; y += 2)
            {
                if ((from.X - x) * (from.X - x) + (from.Y - y) * (from.Y - y) > distance * distance
                    && scene.Models.All(m => (m.X - x) * (m.X - x) + (m.Y - y) * (m.Y - y) > 9) && board.ScreenOf(x, y) is { } spot && Clickable(board, spot))
                {
                    return spot;
                }
            }
        }
        return null;
    }

    // Dash with the mouse alone: the bar's Dash button, then one click on a spot of the area; the server's answer and the
    // Dash roll's note above the model follow. Reported only when the match offers a Dash then (optional).
    private async Task ClickDash(BoardView board)
    {
        var interaction = board.Interaction;
        if (!interaction.Offered.Contains(InteractionMode.Dash) || board.BarButtonAt("Dash") is not { } button)
        {
            return;
        }
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = button, GlobalPosition = button });
            await Frames(2);
        }
        await Frames(3);
        var area = interaction.ReachArea();
        var actor = interaction.Actor;
        if (interaction.Mode != InteractionMode.Dash || board.Scene?.Find(actor) is not { } me || area.Count == 0)
        {
            Check("board-click-dash", false, $"mode {interaction.Mode}; area {area.Count} points");
            return;
        }
        // A spot about 2" away that no model stands on.
        var spot = area.Where(p => board.Scene!.Models.All(m => (m.X - p.X) * (m.X - p.X) + (m.Y - p.Y) * (m.Y - p.Y) > 2.25)
                && board.ScreenOf(p.X, p.Y) is { } screen && Clickable(board, screen))
            .OrderBy(p => Math.Abs(Math.Sqrt((p.X - me.X) * (p.X - me.X) + (p.Y - me.Y) * (p.Y - me.Y)) - 2)).Select(p => (TablePoint?)p).FirstOrDefault();
        await MouseOn(board);
        var before = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        if (spot is { } chosen && board.ScreenOf(chosen.X, chosen.Y) is { } local)
        {
            var global = board.GetGlobalTransformWithCanvas() * local;
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = global, GlobalPosition = global });
                await Frames(2);
            }
        }
        await MouseOff(board);
        var answer = await Answered(before);
        var rolled = await Until(() => Lines(LogText()).Skip(events).FirstOrDefault(l => l.Contains(" Dash roll ", StringComparison.Ordinal)), 10, "dash rolled");
        var note = await Until(() => board.NoteTexts.FirstOrDefault(n => n.StartsWith($"{me.Id.Value}: DASH", StringComparison.Ordinal)), 3, "dash note");
        Check("board-click-dash", answer.StartsWith("DONE:", StringComparison.Ordinal) && answer.Contains("Dash", StringComparison.Ordinal) && rolled is not null,
            $"clicked {spot}; last command: {answer}; event: {rolled}");
        Check("board-note-shown", note is not null, $"notes: {string.Join(" / ", board.NoteTexts)} (wanted a DASH note above {me.Id.Value})");
        await Shot("host-dash-note");
    }

    // A point on the battlefield away from every model (board-local), for a click that must not pick a model.
    private static Vector2? FreeSpot(BoardView board, BoardScene scene)
    {
        for (var x = 2.0; x <= 34; x += 4)
        {
            for (var y = 2.0; y <= 34; y += 4)
            {
                if (scene.Models.All(m => (m.X - x) * (m.X - x) + (m.Y - y) * (m.Y - y) > 9) && board.ScreenOf(x, y) is { } spot && Clickable(board, spot))
                {
                    return spot;
                }
            }
        }
        return null;
    }

    // M (Move), then half-inch steps towards the nearest enemy for as long as the preview looks legal (so a shot may come
    // into range), or else a short step in any direction that looks legal; Space sends it.
    private async Task<(bool Pass, string Detail)> SendFirstLegalMove(BoardView board)
    {
        var interaction = board.Interaction;
        var tries = new List<(Key Key, int Presses, bool Furthest)>();
        if (board.Scene is { } scene && scene.Models.FirstOrDefault(m => m.Active) is { } me
            && scene.Models.Where(m => !m.Yours).OrderBy(m => (m.X - me.X) * (m.X - me.X) + (m.Y - me.Y) * (m.Y - me.Y)).FirstOrDefault() is { } enemy)
        {
            // The camera faces north (yaw 0): Right is +x and Up is -y on the table.
            var key = Math.Abs(enemy.X - me.X) >= Math.Abs(enemy.Y - me.Y) ? (enemy.X > me.X ? Key.Right : Key.Left) : (enemy.Y > me.Y ? Key.Down : Key.Up);
            tries.Add((key, 16, true));
        }
        tries.AddRange(new[] { (Key.Right, 2, false), (Key.Left, 2, false), (Key.Up, 2, false), (Key.Down, 2, false), (Key.Right, 4, false), (Key.Left, 4, false), (Key.Up, 4, false), (Key.Down, 4, false) });
        await MouseOff(board);
        foreach (var (key, presses, furthest) in tries)
        {
            await KeyPress(Key.M);
            var legal = 0;
            for (var i = 0; i < presses; i++)
            {
                await KeyPress(key);
                if (furthest)
                {
                    if (interaction.Preview is not { Legal: true })
                    {
                        break;
                    }
                    legal++;
                }
            }
            if (furthest && legal > 0 && interaction.Preview is not { Legal: true })
            {
                // One step back to the last point the preview called legal.
                await KeyPress(key switch { Key.Right => Key.Left, Key.Left => Key.Right, Key.Up => Key.Down, _ => Key.Up });
            }
            if (interaction.Preview is not { Legal: true } preview)
            {
                await KeyPress(Key.Escape);
                continue;
            }
            var events = Lines(LogText()).Count;
            var before = Section("LAST COMMAND");
            var glides = board.GlidesStarted;
            var followed = board.FollowedMoves;
            // Performance: what the battlefield draws again for the move (the terrain layer never; a model only when it
            // changed), with the farthest enemy as the model that should keep its nodes.
            var terrainBuilds = board.TerrainBuilds;
            var farShape = board.Scene?.Models.Where(m => m.Seat != board.Scene.Find(preview.Model)?.Seat)
                .OrderByDescending(m => Math.Pow(m.X - preview.Path[0].At.X, 2) + Math.Pow(m.Y - preview.Path[0].At.Y, 2)).FirstOrDefault();
            var farNode = farShape is null ? null : board.ModelNodeId(farShape.Id);
            var end0 = preview.Path[^1].At;
            var standing0 = board.Scene?.Find(preview.Model)?.Standing ?? 0;
            var checkFollow = _role == "pvp-a" && !_followChecked;
            int? closedCardSent = null;
            var closedCardBar = "";
            var closedCardOnBar = false;
            var endOffScreen = false;
            if (checkFollow)
            {
                // Improvement 3: look away from where the move ends (zoomed in on the model furthest from it), so the
                // camera has to follow the move there.
                _followChecked = true;
                var far = board.Scene?.Models.OrderByDescending(m => (m.X - end0.X) * (m.X - end0.X) + (m.Y - end0.Y) * (m.Y - end0.Y)).FirstOrDefault();
                board.CentreOn(far?.Id, 5);
                await Frames(2);
                endOffScreen = !OnBoardScreen(board, end0.X, end0.Y, standing0);
            }
            if (_role == "host")
            {
                // The panel's Confirm, clicked with the mouse, sends the previewed move (as Space does).
                var confirm = Opened.PanelConfirm;
                Check("panel-confirm-shows-action", !confirm.Disabled && confirm.Text == "Move here", $"Confirm \"{confirm.Text}\", disabled: {confirm.Disabled}");
                // QoL H5: confirming again at once (Space, then Confirm again) while the move waits for its answer sends
                // nothing more.
                var sent = interaction.SentCount;
                var once = interaction.Chosen is null ? 1 : 2;
                await ClickButton(confirm);
                await KeyPress(Key.Space);
                await ClickButton(confirm);
                await Answered(before);
                Check("board-no-double-send", interaction.SentCount - sent == once,
                    $"Confirm, then Space and Confirm again while waiting: {interaction.SentCount - sent} command(s) sent (one confirmation sends {once})");
            }
            else if (_role == "pvp-a" && !_closedCardSendTried)
            {
                // Proposal P1 (unit-card-closed-send): with the unit card closed, the Confirm on the action bar beside the
                // unit sends the previewed move, once.
                _closedCardSendTried = true;
                var main = (Main)_main;
                main.SetUnitCard(false);
                await Frames(3);
                var label = main.PanelView?.ConfirmLabel ?? "";
                closedCardSent = interaction.SentCount;
                closedCardBar = $"bar: {string.Join(" / ", board.BarLabels)}; card shows {string.Join(",", main.UnitCardShownParts)}";
                closedCardOnBar = label.Length > 0 && board.BarButtonAt(label) is not null && main.UnitCardShownParts.SequenceEqual(["tab"]);
                board.PressBar(label);
            }
            else
            {
                await KeyPress(Key.Space);
            }
            var answer = await Answered(before);
            var line = await Until(() => Lines(LogText()).Skip(events).FirstOrDefault(l => l.Contains(" moves ", StringComparison.Ordinal)), 10, "moved");
            await Frames(3);
            var end = preview.Path[^1].At;
            var shape = board.Scene?.Find(preview.Model);
            if (!_glideChecked && shape is not null && line is not null)
            {
                // Improvement 3: the move was shown travelling from where the model stood to where the server put it,
                // briefly, and the model is drawn at the server's position once it stops.
                _glideChecked = true;
                var last = board.LastGlide;
                var drawn = board.DrawnAt(preview.Model);
                Check("board-move-glides", board.GlidesStarted > glides && last is { } g && g.Model == preview.Model
                    && Near(new TablePoint(g.To.X, g.To.Y), shape.X, shape.Y) && Near(new TablePoint(g.From.X, g.From.Y), preview.Path[0].At.X, preview.Path[0].At.Y)
                    && g.Seconds is >= BoardView.GlideMinSeconds and <= BoardView.GlideMaxSeconds && !board.Gliding && drawn is { } d && Near(new TablePoint(d.X, d.Y), shape.X, shape.Y),
                    $"glides {glides} -> {board.GlidesStarted}; last {last}; drawn at {drawn}; server ({shape.X}, {shape.Y})");
                if (_role == "gvt-a")
                {
                    await AnimationResilienceCheck(board);
                    await CasualtyResilienceCheck(board);
                    await CasualtyMidMoveCheck(board);
                    await BlastEffectsCheck(board);
                    await FastEffectsCheck(board);
                }
                // Performance: the move redrew the models that changed, not the terrain; every model is drawn where the
                // server has it, and an enemy that did not change kept the nodes it was drawn with.
                var drawnScene = board.Scene!;
                var misplaced = drawnScene.Models.Where(m => board.DrawnAt(m.Id) is not { } at || !Near(new TablePoint(at.X, at.Y), m.X, m.Y)).Select(m => m.Id.Value).ToList();
                var farAfter = farShape is null ? null : drawnScene.Find(farShape.Id);
                var farKept = farShape is null || farAfter != farShape || board.ModelNodeId(farShape.Id) == farNode;
                Check("board-redraws-changed-parts", board.TerrainBuilds == terrainBuilds && terrainBuilds > 0 && misplaced.Count == 0 && farKept && farShape is not null,
                    $"terrain drawn {terrainBuilds} -> {board.TerrainBuilds} times; models not at the server's position: [{string.Join(",", misplaced)}]; "
                    + $"far enemy {farShape?.Id.Value} unchanged: {farAfter == farShape}, kept its nodes: {farKept}");
            }
            if (checkFollow)
            {
                Check("pvp-move-followed", endOffScreen && board.FollowedMoves > followed && OnBoardScreen(board, end.X, end.Y, standing0),
                    $"end {end} off screen before: {endOffScreen}; followed {followed} -> {board.FollowedMoves}; camera on {board.CameraTarget}");
                board.Fit();
                await Frames(3);
            }
            var pass = answer.StartsWith("DONE:", StringComparison.Ordinal) && answer.Contains(Interaction.Describe(preview), StringComparison.Ordinal) && line is not null && shape is not null && Near(new TablePoint(shape.X, shape.Y), end.X, end.Y)
                && (interaction.Notice ?? "").StartsWith("DONE: Move ", StringComparison.Ordinal) && interaction.Mode == InteractionMode.None;
            if (closedCardSent is { } sentBefore)
            {
                Check("unit-card-closed-send", closedCardOnBar && pass && interaction.SentCount - sentBefore == 1,
                    $"{closedCardBar}; Confirm on the bar: {closedCardOnBar}; {interaction.SentCount - sentBefore} command(s) sent; move done: {pass} ({answer})");
                // The checks after this one expect the card open, laid out as before.
                ((Main)_main).SetUnitCard(true);
                await Frames(3);
            }
            return (pass, $"{preview.Headline}; last command: {answer}; event: {line}; now {shape?.Text}; notice: {interaction.Notice}");
        }
        return (false, "no direction gave a legal Move preview within 2\"");
    }

    // The action key, then N through the targets until the preview looks legal; Space sends it. Reports the check only
    // when some target is legal (otherwise the scenario offers nothing to send, and the check stays NOT TESTED).
    private async Task<bool> SendFirstLegalTarget(BoardView board, Key action, string id)
    {
        var interaction = board.Interaction;
        await MouseOff(board);
        await ActionKey(action);
        var count = interaction.Targets().Count;
        for (var i = 0; i < count && interaction.Preview is not { Legal: true }; i++)
        {
            await KeyPress(Key.N);
        }
        if (interaction.Preview is not { Legal: true } preview)
        {
            Mark($"{id}-nothing-legal", interaction.Preview?.Headline ?? "no target");
            await KeyPress(Key.Escape);
            return false;
        }
        var events = Lines(LogText()).Count;
        var before = Section("LAST COMMAND");
        await KeyPress(Key.Space);
        var answer = await Answered(before);
        await Until(() => Lines(LogText()).Count > events ? "ok" : null, 10, "events");
        var word = $"DONE: {Interaction.Describe(preview)}";
        Check(id, answer.StartsWith("DONE:", StringComparison.Ordinal) && answer.Contains(Interaction.Describe(preview), StringComparison.Ordinal)
            && (interaction.Notice ?? "").StartsWith(word, StringComparison.Ordinal) && Lines(LogText()).Count > events,
            $"{preview.Headline}; last command: {answer}; new events: {string.Join(" / ", Lines(LogText()).Skip(events).Take(4))}");
        await Shot($"host-{id}");
        return true;
    }

    // Stage 4c, in later activations of the host: A activates the selected model (once), and a Charge or a Fight is sent
    // when the preview says one is legal (only when the match offers one).
    private bool _activateChecked;
    private bool _shootSent;
    private bool _chargeSent;
    private bool _fightSent;

    // The hint that activates that model: "Activate Sharpshooter (a1)", alone or with more words after it.
    private static bool IsActivateHint(string hint, string name) =>
        hint == $"Activate {name}" || hint.StartsWith($"Activate {name} ", StringComparison.Ordinal);

    private async Task<bool> ActivateByKey(BoardView board)
    {
        if (_activateChecked || board.Scene is not { } scene || !await FocusByTab(board, 80))
        {
            Mark("activate-key-skipped", $"no scene or Tab never reached the battlefield; focus on {Describe(Focused())}");
            return false;
        }
        // Stage N3: the Activate choices are listed in the Menu (All choices), shown or folded.
        var hints = ((Main)_main).MenuChoices.Where(b => b.Visible).Concat(Controls<Button>().Where(b => b.IsVisibleInTree()))
            .Select(b => b.Text).Where(t => t.StartsWith("Activate ", StringComparison.Ordinal)).Distinct().ToList();
        for (var i = 0; i < scene.Models.Count && !(board.Selected is { Yours: true } m && hints.Any(h => IsActivateHint(h, m.Name))); i++)
        {
            await KeyPress(Key.N);
        }
        if (board.Selected is not { Yours: true } chosen || !hints.Any(h => IsActivateHint(h, chosen.Name)))
        {
            Mark("activate-key-skipped", $"selected {board.Selected?.Name} (yours: {board.Selected?.Yours}); hints {string.Join(" / ", hints)}; focus on {Describe(Focused())}; mode {board.Interaction.Mode}");
            return false;
        }
        _activateChecked = true;
        var before = Section("LAST COMMAND");
        await KeyPress(Key.A);
        var answer = await Answered(before);
        await Until(() => board.Interaction.Available.Contains(InteractionMode.Move) ? "ok" : null, 10, "active");
        Check("board-activate-key", answer.StartsWith("DONE:", StringComparison.Ordinal) && answer.Contains($"Activate {chosen.Id.Value}", StringComparison.Ordinal) && board.Interaction.Available.Contains(InteractionMode.Move),
            $"N selected {chosen.Name}; A: {answer}");
        return true;
    }

    private async Task MeleeFromTheBattlefield(BoardView board)
    {
        if (!await FocusByTab(board, 80))
        {
            return;
        }
        if (!_shootSent)
        {
            // A Shoot excludes a Charge or a Fight in the same activation, so the melee actions wait for another one.
            _shootSent = await SendFirstLegalTarget(board, Key.S, "board-send-shoot");
            if (_shootSent)
            {
                return;
            }
        }
        if (!_chargeSent)
        {
            _chargeSent = await SendFirstLegalTarget(board, Key.C, "board-send-charge");
            if (_chargeSent)
            {
                // The charge is resolved by the server (rolls, then the move); wait for it before fighting.
                await Until(() => (LogText().Contains(" charges to ", StringComparison.Ordinal) || LogText().Contains("the charge fails", StringComparison.Ordinal)) && Hint() is not null ? "ok" : null, 20, "charge-resolved");
            }
        }
        if (!_fightSent && board.Interaction.Available.Contains(InteractionMode.Fight))
        {
            _fightSent = await SendFirstLegalTarget(board, Key.X, "board-send-fight");
        }
    }

    private static bool Near(TablePoint p, double x, double y, double within = 0.001) => Math.Abs(p.X - x) <= within && Math.Abs(p.Y - y) <= within;

    // Stage N3: the battlefield fills the window under anything above it, edge to edge; the unit card is on it, at its
    // bottom-left; the combat log is a drawer on its right edge, closed at first, opened and closed by the log icon and
    // closed by Esc, sending nothing (log-drawer).
    private async Task LayoutChecks(BoardView board)
    {
        await Frames(3);
        var main = (Main)_main;
        var row = main.BattlefieldRow.GetGlobalRect();
        var view = _main.GetViewportRect().Size;
        // Stage K2: exactly the room under the HUD, with no minimum (nothing below the window).
        var want = Math.Max(0f, view.Y - 2 * main.PageMargin.Y - main.BattlefieldTop);
        var field = board.GetGlobalRect();
        var panel = Controls<PanelContainer>().FirstOrDefault(p => p.Name == "UnitPanel");
        var card = panel?.GetGlobalRect();
        Check("layout-battlefield-fills-window", Math.Abs(row.Size.Y - want) <= 2 && field.Size.Y >= row.Size.Y - 2 && field.Size.X >= view.X - 1 && field.Position.X <= 1 && field.End.Y >= view.Y - 1
            && panel is not null && board.IsAncestorOf(panel) && card is { } c && field.Encloses(c) && c.Position.X - field.Position.X < 12 && field.End.Y - c.End.Y < 12,
            $"window {view}; row starts {main.BattlefieldTop}px down the page, {row.Size.Y}px tall (wanted {want}); battlefield {field}; unit card {card} (on the battlefield: {panel is not null && board.IsAncestorOf(panel)})");
        var lastCommand = Section("LAST COMMAND");
        var closedFirst = !main.LogOpen && !main.LogDrawer.Visible;
        await ClickButton(main.LogButton);
        await Frames(3);
        var drawer = main.LogDrawer.GetGlobalRect();
        var opened = main.LogOpen && main.LogDrawer.IsVisibleInTree() && main.CombatLog.IsVisibleInTree() && field.Encloses(drawer)
            && field.End.X - drawer.End.X < 12 && drawer.Position.Y >= field.Position.Y + board.TopInset - 1 && drawer.Size.Y >= 100 && main.LogRows.Count > 0
            && main.LogRowRect(main.LogSounds[^1].Seq) is { } newest && drawer.Encloses(newest);
        await ClickButton(main.LogButton);
        await Frames(2);
        var closedByIcon = !main.LogOpen && !main.LogDrawer.Visible;
        await ClickButton(main.LogButton);
        await Frames(2);
        await KeyPress(Key.Escape);
        await Frames(2);
        var closedByEsc = !main.LogOpen && !main.LogDrawer.Visible;
        Check("log-drawer", closedFirst && opened && closedByIcon && closedByEsc && Section("LAST COMMAND") == lastCommand && board.Interaction.Pending is null,
            $"closed at first: {closedFirst}; the icon opened it along the right edge {drawer} of the battlefield {field} with the newest row in view: {opened}; the icon closed it: {closedByIcon}; Esc closed it: {closedByEsc}; nothing sent: {Section("LAST COMMAND") == lastCommand}");
        await CornerIconChecks(board);
    }

    // Stage N3: the corner icons sit inside the battlefield's top-right corner; Menu, log, keys and scenario each open
    // with a click and close with a second one; centre, fit and reset only move the camera; nothing is sent.
    private async Task CornerIconChecks(BoardView board)
    {
        var main = (Main)_main;
        var field = board.GetGlobalRect();
        var icons = main.CornerIcons.GetChildren().OfType<IconButton>().ToList();
        var lastCommand = Section("LAST COMMAND");
        var problems = new List<string>();
        foreach (var icon in icons)
        {
            var rect = icon.GetGlobalRect();
            if (!icon.IsVisibleInTree() || !field.Encloses(rect) || rect.Position.Y > field.Position.Y + board.TopInset || rect.End.X < field.End.X - 420 * main.CurrentScale
                || string.IsNullOrEmpty(icon.TooltipText) || rect.Size.X < 20)
            {
                problems.Add($"{icon.Name} at {rect} (battlefield {field})");
            }
        }
        // The Menu and the log drawer close with a second click on their icon; the key sheet and the scenario card are
        // dialogs over the window, closed with Esc.
        async Task<bool> Toggles(IconButton icon, Func<bool> isOpen, bool dialog)
        {
            var before = isOpen();
            await ClickButton(icon);
            await Frames(3);
            var open = isOpen();
            if (dialog)
            {
                await KeyPress(Key.Escape);
            }
            else
            {
                await ClickButton(icon);
            }
            await Frames(3);
            if (!open || isOpen())
            {
                problems.Add($"{icon.Name}: open before {before}, after a click {open}, after {(dialog ? "Esc" : "a second click")} {isOpen()}");
            }
            return !before && open && !isOpen();
        }
        foreach (var (name, open, dialog) in new (string, Func<bool>, bool)[]
        {
            ("IconMenu", () => main.MenuOpen, false), ("LogButton", () => main.LogOpen, false),
            ("KeysButton", () => main.KeySheetText.Length > 0, true), ("ScenarioButton", () => main.ScenarioOpen, true),
        })
        {
            var icon = icons.FirstOrDefault(i => i.Name == name || (name == "IconMenu" && i == main.MenuButton));
            if (icon is null || !await Toggles(icon, open, dialog))
            {
                problems.Add($"{name} did not open and close");
            }
        }
        foreach (var name in new[] { "CentreButton", "FitButton", "ResetView" })
        {
            if (icons.FirstOrDefault(i => i.Name == name) is { } icon)
            {
                await ClickButton(icon);
                await Frames(3);
            }
            else
            {
                problems.Add($"no {name}");
            }
        }
        if (Section("LAST COMMAND") != lastCommand || board.Interaction.Pending is not null)
        {
            problems.Add("something was sent");
        }
        Check("corner-icons", icons.Count == 7 && problems.Count == 0,
            $"{string.Join(", ", icons.Select(i => $"{i.Name} \"{i.TooltipText.Split(':')[0]}\""))}; {(problems.Count == 0 ? "inside the top-right corner; Menu, log, keys and scenario open and close; nothing sent" : string.Join("; ", problems))}");
        board.Fit();
        await Frames(3);
    }

    // See-through walls: the camera is moved until a tall piece stands between it and a model; that piece (and only the
    // pieces hiding a model) is drawn faint, every other piece solid; top-down nothing is faint. The camera is put back
    // as it was (angled, facing the same way, the table fitted).
    private async Task SeeThroughChecks(BoardView board, BoardScene scene)
    {
        var yaw = board.Yaw;
        var wasTopDown = board.TopDown;
        if (wasTopDown)
        {
            board.ToggleTopDown();
        }
        // Deployment is rolled, so where models stand varies: put the camera just behind the tallest piece, on the
        // line from a model through the piece's middle, so that piece must hide that model.
        IReadOnlySet<string> hiding = new HashSet<string>();
        var where = "";
        var piece = scene.Terrain.Where(t => t.Height >= SeeThrough.MinHeight).OrderByDescending(t => t.Height).FirstOrDefault();
        var model = scene.Models.FirstOrDefault(m => board.BodyAt(m.Id) is not null);
        if (piece is not null && model is not null && board.BodyAt(model.Id) is { } body)
        {
            var middle = new Vector3((float)(piece.Area.X0 + piece.Area.X1) / 2, (float)piece.Height / 2, (float)(piece.Area.Y0 + piece.Area.Y1) / 2);
            var half = (float)Math.Sqrt(Math.Pow(piece.Area.X1 - piece.Area.X0, 2) + Math.Pow(piece.Area.Y1 - piece.Area.Y0, 2)) / 2;
            var camera = middle + (middle - body).Normalized() * (half + 1.5f);
            board.PlaceCameraAt(camera);
            await Frames(2);
            hiding = board.HidingTerrain();
            where = $"camera behind {piece.Id} from {model.Id.Value}, facing {board.CameraText}";
        }
        var tall = scene.Terrain.Where(t => t.Height >= SeeThrough.MinHeight).Select(t => t.Id).ToList();
        string Alphas() => string.Join(", ", tall.Select(id => $"{id} {board.TerrainAlpha(id):0.0}"));
        var faded = board.FadedTerrain.ToHashSet();
        var fadeOk = piece is not null && hiding.Contains(piece.Id) && faded.SetEquals(hiding)
            && tall.All(id => board.TerrainAlpha(id) is { } a && (hiding.Contains(id) ? Math.Abs(a - BoardView.FadedAlpha) < 0.01f : a == 1f));
        var fadedText = $"{where}; hiding {string.Join(",", hiding)}; drawn {Alphas()}";
        // QoL H2: exactly the faded pieces are outlined; the set is not worked out again while nothing moves, and it is
        // after a zoom.
        var outlined = board.OutlinedTerrain;
        var outlineOk = outlined.Count > 0 && outlined.SequenceEqual(faded.Order(StringComparer.Ordinal));
        var updates = board.SeeThroughUpdates;
        var glides = board.GlidesStarted;
        await Frames(10);
        // Not every frame: at most a redraw or two in 10 frames while the camera stands still (a server event redraws).
        var still = board.Gliding || board.GlidesStarted != glides || board.SeeThroughUpdates - updates <= 2;
        board.Zoom(1.6f);
        await Frames(3);
        var afterZoom = board.FadedTerrain.ToHashSet().SetEquals(board.HidingTerrain()) && board.OutlinedTerrain.SequenceEqual(board.FadedTerrain.Order(StringComparer.Ordinal));
        board.ToggleTopDown();
        await Frames(3);
        var topDownSolid = board.FadedTerrain.Count == 0 && tall.All(id => board.TerrainAlpha(id) == 1f);
        var noOutlineTop = board.OutlinedTerrain.Count == 0;
        Check("board-see-through-outlines", fadeOk && outlineOk && still && afterZoom && noOutlineTop,
            $"outlined {string.Join(",", outlined)} (faded {string.Join(",", faded)}); not worked out again while still: {still} ({updates} -> {board.SeeThroughUpdates}); after a zoom faded = hiding and outlined: {afterZoom}; none outlined top-down: {noOutlineTop}");
        var topText = Alphas();
        board.ToggleTopDown();
        board.Turn(((yaw - board.Yaw) / 90 % 4 + 4) % 4);
        if (wasTopDown)
        {
            board.ToggleTopDown();
        }
        board.Fit();
        await Frames(3);
        Check("board-see-through-walls", fadeOk && topDownSolid && board.Yaw == yaw && board.TopDown == wasTopDown,
            $"{fadedText}; top-down: {topText}; camera back to {board.CameraText}");
    }

    // Proposal G: the words over the battlefield are short (ids, zones, objectives, notes of a word or two, inches), and
    // the model ids and the zone and objective labels do not cover each other on screen.
    private async Task LabelLayoutChecks(BoardView board, string prefix)
    {
        await Frames(3);
        var texts = All(board).OfType<Label3D>().Where(l => !l.IsQueuedForDeletion() && l.Visible).Select(l => l.Text).ToList();
        var long_ = texts.Where(t => t.Length > 18 || t.Contains(':') || t.Contains('\n')).ToList();
        Check($"{prefix}-labels-short", texts.Count > 0 && long_.Count == 0,
            long_.Count == 0 ? $"{texts.Count} labels: {string.Join(" / ", texts.Take(30))}" : $"long: {string.Join(" / ", long_)}");
        var boxes = board.ScreenLabelBoxes();
        var overlaps = new List<string>();
        for (var i = 0; i < boxes.Count; i++)
        {
            for (var j = i + 1; j < boxes.Count; j++)
            {
                if (boxes[i].Box.Grow(-1).Intersects(boxes[j].Box.Grow(-1)))
                {
                    overlaps.Add($"{boxes[i].Text} {boxes[i].Box} x {boxes[j].Text} {boxes[j].Box}");
                }
            }
        }
        Check($"{prefix}-labels-no-overlap", boxes.Count > 0 && overlaps.Count == 0,
            overlaps.Count == 0 ? $"{boxes.Count} id, zone, objective and note labels apart" : string.Join("; ", overlaps));
    }

    // Battlefield UI 3, stage U4 (unit-tab): the unit card is a small tab at first, naming the selected unit, its state
    // and Blood Markers; a click on it opens the full card (every unit line, Details) and another closes it, changing
    // neither the selection nor anything sent; U does the same.
    private async Task UnitTabCheck(BoardView board)
    {
        var main = (Main)_main;
        var problems = new List<string>();
        var selected = board.Selected;
        var lastCommand = Section("LAST COMMAND");
        var closedAtFirst = _unitCardClosedAtFirstRead ?? (!main.UnitCardOpen && !main.UnitCardEverOpened);
        main.SetUnitCard(false);
        await Frames(3);
        var view = main.PanelView;
        var closedRect = main.UnitCardRect;
        if (view is null || selected is null || main.UnitTab.Text != $"▸ {view.Tab}" || !view.Tab.StartsWith(UnitPanel.Heading(selected), StringComparison.Ordinal)
            || !view.Tab.Contains(Words.Status(selected.Status), StringComparison.Ordinal) || (selected.BloodMarkers > 0) != view.Tab.Contains($"BM {selected.BloodMarkers}", StringComparison.Ordinal))
        {
            problems.Add($"tab \"{main.UnitTab.Text}\" for {selected?.Name}");
        }
        if (view is not null && main.PanelText.Split('\n').Any(l => view.Unit.Contains(l) && l.Length > 0))
        {
            problems.Add("unit lines shown while closed");
        }
        await ClickButton(main.UnitTab);
        await Frames(3);
        view = main.PanelView;
        var openRect = main.UnitCardRect;
        var opened = main.UnitCardOpen && view is not null && view.Unit.All(l => main.PanelText.Contains(l, StringComparison.Ordinal)) && main.UnitTab.Text.StartsWith('▾');
        await ClickButton(main.UnitTab);
        await Frames(3);
        var closed = !main.UnitCardOpen;
        await KeyPress(Key.U);
        await Frames(3);
        var byKey = main.UnitCardOpen;
        if (!opened || !closed || !byKey || openRect.Size.Y <= closedRect.Size.Y)
        {
            problems.Add($"opened {opened}, closed {closed}, U opened {byKey}; card {closedRect.Size.Y:0}px closed, {openRect.Size.Y:0}px open");
        }
        if (board.Selected?.Id != selected?.Id || Section("LAST COMMAND") != lastCommand)
        {
            problems.Add("the selection or the last command changed");
        }
        Check("unit-tab", closedAtFirst && problems.Count == 0,
            problems.Count == 0 ? $"closed at first: {closedAtFirst}; tab \"{main.UnitTab.Text}\"; {closedRect.Size.Y:0}px closed, {openRect.Size.Y:0}px open" : $"closed at first: {closedAtFirst}; {string.Join("; ", problems)}");
    }

    private bool? _unitCardClosedAtFirstRead;

    // Proposal P1 (unit-card-collapsed): closed, the unit card is only its tab: no box, no words, no Details, no buttons,
    // no keys line; the tab is one button high, on the battlefield, and the card opens again from it.
    private async Task UnitCardCollapsedCheck(BoardView board)
    {
        var main = (Main)_main;
        main.SetUnitCard(true);
        await Frames(3);
        var openRect = main.UnitCardRect;
        main.SetUnitCard(false);
        await Frames(3);
        var problems = CollapsedProblems(main, board);
        var closedRect = main.UnitCardRect;
        await ClickButton(main.UnitTab);
        await Frames(3);
        if (!main.UnitCardOpen || !main.UnitCardBoxShown || !main.UnitCardShownParts.Contains("words") || !main.UnitCardShownParts.Contains("buttons"))
        {
            problems.Add($"reopened {main.UnitCardOpen}, box {main.UnitCardBoxShown}, parts {string.Join(",", main.UnitCardShownParts)}");
        }
        Check("unit-card-collapsed", problems.Count == 0, problems.Count == 0
            ? $"closed: only the tab \"{main.UnitTab.Text}\" at {closedRect} (open card {openRect}); no box, words, buttons or keys; it opens again"
            : string.Join("; ", problems));
    }

    // Graphics stage G0 (art-fallback): with an art catalog whose files are missing, every model and the ground are drawn
    // with the plain shapes, the missing files are noted, nothing stops; the real catalog is then put back.
    private async Task ArtFallbackCheck(BoardView board)
    {
        var real = board.Visuals.Catalog;
        var before = board.ArtDrawn;
        var models = board.Scene?.Models.Count ?? 0;
        board.UseArt(VisualCatalog.Parse("{ \"entries\": { \"unit:default\": \"units/missing-for-ui-check.glb\", \"ground\": \"ground/missing-for-ui-check.png\" } }"));
        await Frames(3);
        var broken = board.ArtDrawn;
        var failures = board.Visuals.Failures.ToList();
        board.UseArt(real);
        await Frames(3);
        var after = board.ArtDrawn;
        var pass = models > 0 && broken.FromArt == 0 && broken.Plain == models && !broken.Ground
            && failures.Count == 2 && failures.All(f => f.EndsWith("file not found", StringComparison.Ordinal)) && after == before;
        Check("art-fallback", pass,
            $"{models} models; real catalog: {before.FromArt} from art, {before.Plain} plain, ground from art {before.Ground}; missing files: {broken.FromArt} from art, {broken.Plain} plain, ground from art {broken.Ground}, noted: {string.Join(" / ", failures)}; put back: {after}");
    }

    // Graphics stage G3 (unit-figures): every model is drawn with its figure from the art catalog; the figure stands on
    // the model's spot, inside its base, as tall as its catalog entry says (lying no higher than 0.3" while Down), its accent painted with the
    // model's body colour (seat, grey wash once activated), on a base drawn at the rules' exact radius.
    private void UnitFiguresCheck(BoardView board)
    {
        var problems = new List<string>();
        var models = board.Scene?.Models ?? [];
        foreach (var m in models)
        {
            if (board.FigureOf(m.Id) is not { } f)
            {
                problems.Add($"{m.Id.Value} has no figure");
                continue;
            }
            var centre = f.Box.GetCenter();
            var half = f.Box.Size / 2;
            var standing = m.Status == Rules.Core.State.ModelStatus.Standing;
            if (Math.Abs(centre.X - m.X) > 0.15 || Math.Abs(centre.Z - m.Y) > 0.15 || half.X > m.Radius + 0.01 || half.Z > m.Radius + 0.01)
            {
                problems.Add($"{m.Id.Value} outside its base: centre ({centre.X:0.00}, {centre.Z:0.00}) for ({m.X:0.00}, {m.Y:0.00}), half {half.X:0.00} x {half.Z:0.00}, radius {m.Radius:0.00}");
            }
            // its catalog height (every unit entry gives one since the dynamic poses, 2026-11-13; 1.2" without one)
            var tall = board.Visuals.Catalog.HeightFor(m.Type is { } type ? Client.Core.VisualCatalog.UnitKey(type) : Client.Core.VisualCatalog.DefaultUnitKey, Client.Core.VisualCatalog.DefaultUnitKey);
            if (Math.Abs(f.Box.Position.Y - m.Standing) > 0.02 || (standing ? Math.Abs(f.Box.Size.Y - tall) > 0.02 : f.Box.Size.Y > 0.31))
            {
                problems.Add($"{m.Id.Value} height {f.Box.Size.Y:0.00} from {f.Box.Position.Y:0.00} ({m.Status} at {m.Standing:0.00})");
            }
            // Visual pass Stage 1: the base's top is the dark mud-stone, its thin rim the body colour muted
            // (UnitPalette), and the figure is outlined and in the unit light.
            var top = Client.Core.UnitPalette.BaseTop;
            var muted = board.BodyColourOf(m.Id) is { } shade ? Client.Core.UnitPalette.Rim((shade.R, shade.G, shade.B)) : default;
            if (f.Accent is not { } accent || f.Base is not { } baseTop || f.Edge is not { } edge || board.BodyColourOf(m.Id) is not { } body || !accent.IsEqualApprox(body)
                || !baseTop.IsEqualApprox(new Color(top.R, top.G, top.B)) || !edge.IsEqualApprox(new Color(muted.R, muted.G, muted.B)) || !f.Outlined || !f.UnitLit)
            {
                problems.Add($"{m.Id.Value} accent {f.Accent?.ToHtml(false)}, base {f.Base?.ToHtml(false)}, rim {f.Edge?.ToHtml(false)} for body {board.BodyColourOf(m.Id)?.ToHtml(false)}; outlined {f.Outlined}, unit light {f.UnitLit}");
            }
            if (f.Rim is not { } rim || Math.Abs(rim - m.Radius) > 0.001)
            {
                problems.Add($"{m.Id.Value} base drawn at {f.Rim} for radius {m.Radius:0.000}");
            }
        }
        var drawn = board.ArtDrawn;
        Check("unit-figures", models.Count > 0 && problems.Count == 0 && drawn.FromArt == models.Count && drawn.Plain == 0,
            $"{models.Count} models, {drawn.FromArt} figures, {drawn.Plain} plain; {(problems.Count == 0 ? "each inside its base, at its height, accent = body colour, muted sandstone base top with a muted body-colour rim, outlined and in the unit light, base at the rules' radius" : string.Join("; ", problems))}; catalog {board.Visuals.Catalog.Entries.Count} entries; art problems: {string.Join(" / ", board.Visuals.Failures)}");
    }

    // PSX look (psx-shader): every textured figure surface uses the PSX shader, and close, mid and far shots of a figure are
    // saved (psx-close, psx-mid, psx-far) for a look at the vertex snap, texture warp and colour steps. Run it before any new
    // figure goes in: TRENCH_DEV=deploy,psx with `--ui-check dev`.
    private async Task PsxCheck(BoardView board)
    {
        var (shaded, textured) = board.PsxSurfaces();
        Check("psx-shader", textured > 0 && shaded == textured, $"{shaded} of {textured} textured figure surfaces use psx_figure.gdshader");
        board.Select(null);
        var models = board.Scene?.Models.Where(m => m.X > 0).ToList() ?? [];
        if (models.Count == 0)
        {
            return;
        }
        foreach (var (name, distance) in new[] { ("psx-portrait", 1.8f), ("psx-close", 3f), ("psx-mid", 7f), ("psx-far", 16f) })
        {
            board.CentreOn(models[0].Id, distance);
            await Frames(10);
            await Shot(name);
        }
    }

    // Graphics stage G2 (ground-decor): every terrain piece has its texture, and the ground decals are the ones the layout
    // gives (GroundDecor), each flat (no higher than 0.1") and clear of every terrain piece's footprint.
    private void GroundDecorCheck(BoardView board)
    {
        var problems = new List<string>();
        if (board.Scene is not { } scene)
        {
            Check("ground-decor", false, "no battlefield");
            return;
        }
        var wanted = GroundDecor.For(scene).Count;
        var decals = board.Decals;
        foreach (var (name, box) in decals)
        {
            if (box.End.Y > GroundDecor.MaxHeight)
            {
                problems.Add($"{name} reaches {box.End.Y:0.000}\"");
            }
            foreach (var piece in scene.Terrain)
            {
                var a = piece.Area;
                if (box.Position.X < a.X1 && box.End.X > a.X0 && box.Position.Z < a.Y1 && box.End.Z > a.Y0)
                {
                    problems.Add($"{name} overlaps {piece.Id}");
                }
            }
        }
        // Trenches are drawn as pits in the ground, not dressed (trench-maps stage S3).
        var dressed = scene.Terrain.Count(t => !t.Trench);
        if (board.TerrainFromArt != dressed)
        {
            problems.Add($"{board.TerrainFromArt} of {dressed} terrain pieces textured");
        }
        Check("ground-decor", wanted > 0 && decals.Count == wanted && problems.Count == 0,
            $"{decals.Count} decals drawn of {wanted} for this layout; {scene.Terrain.Count} terrain pieces, {board.TerrainFromArt} textured; ground textured {board.ArtDrawn.Ground}; {(problems.Count == 0 ? "all flat and clear of terrain" : string.Join("; ", problems))}");
    }

    // Graphics stage G4 (terrain-models): every terrain piece is drawn with its models (sandbags, wire and rubble, ruined
    // wall, timber tower), and what is drawn stays inside the rules' footprint and under the piece's height.
    // Graphics stage G6: iron and parchment colours and the heading font, with every box and button keeping its size.
    private void UiThemeCheck()
    {
        var problems = new List<string>();
        if (UiLook.Heading is not { } heading)
        {
            Check("ui-theme", false, $"the heading font {UiLook.HeadingFontPath} did not load");
            return;
        }
        var background = Controls<ColorRect>().FirstOrDefault()?.Color;
        if (background != UiLook.Background || _main.Theme?.GetColor("font_color", "Label") != UiLook.Text)
        {
            problems.Add($"background {background}, text {_main.Theme?.GetColor("font_color", "Label")}");
        }
        var titles = Controls<Godot.Label>().Where(l => l.Name == "SectionTitle").ToList();
        foreach (var title in titles)
        {
            var size = title.GetThemeFontSize("font_size");
            if (title.GetThemeFont("font") != heading || size != UiLook.HeadingSize(_main.Theme!.DefaultFontSize) || title.GetThemeColor("font_color") != UiLook.Gold)
            {
                problems.Add($"{Describe(title)} not in the heading font at {UiLook.HeadingSize(_main.Theme!.DefaultFontSize)}px in gold");
            }
            else if (title.IsVisibleInTree() && heading.GetStringSize(title.Text, HorizontalAlignment.Left, -1, size).X > title.Size.X + 1)
            {
                problems.Add($"{Describe(title)} does not fit");
            }
        }
        var fallback = ThemeDB.GetDefaultTheme();
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            var box = _main.Theme?.HasStylebox(state, "Button") == true ? _main.Theme.GetStylebox(state, "Button") : null;
            var plain = fallback.GetStylebox(state, "Button");
            if (box is not StyleBoxFlat flat || flat.BorderColor != UiLook.Iron
                || new[] { Side.Left, Side.Top, Side.Right, Side.Bottom }.Any(s => !Mathf.IsEqualApprox(box.GetMargin(s), plain.GetMargin(s))))
            {
                problems.Add($"button {state}: {box?.GetType().Name ?? "Godot's own"}");
            }
        }
        Check("ui-theme", titles.Count > 0 && problems.Count == 0,
            $"heading font {heading.GetFontName()}; {titles.Count} section titles in it at {UiLook.HeadingSize(_main.Theme!.DefaultFontSize)}px, gold, fitting; " +
            $"iron and parchment buttons with Godot's margins; {(problems.Count == 0 ? "all as wanted" : string.Join("; ", problems))}");
    }

    private void TerrainModelsCheck(BoardView board)
    {
        var problems = new List<string>();
        var terrain = (board.Scene?.Terrain ?? []).Where(t => !t.Trench).ToList();
        foreach (var piece in terrain)
        {
            if (board.TerrainDrawn(piece.Id) is not { } box)
            {
                problems.Add($"{piece.Id} is a plain box");
                continue;
            }
            var a = piece.Area;
            if (box.Position.X < a.X0 - 0.01 || box.End.X > a.X1 + 0.01 || box.Position.Z < a.Y0 - 0.01 || box.End.Z > a.Y1 + 0.01
                || box.Position.Y < -0.01 || box.End.Y > piece.Height + 0.01)
            {
                problems.Add($"{piece.Id} drawn {box.Position.X:0.00}..{box.End.X:0.00} x {box.Position.Z:0.00}..{box.End.Z:0.00}, up to {box.End.Y:0.00}, for {a.X0:0.00}..{a.X1:0.00} x {a.Y0:0.00}..{a.Y1:0.00} and {piece.Height:0.00}");
            }
        }
        Check("terrain-models", terrain.Count > 0 && problems.Count == 0,
            $"{terrain.Count} pieces; {(problems.Count == 0 ? "each drawn with its models, inside its footprint and under its height" : string.Join("; ", problems))}");
    }

    // Graphics stage G1 (battlefield-readable): under the overcast light, each standing model's body stands out from the
    // ground right beside it (in brightness or colour), the two seats' bodies differ clearly, and there is no fog and no
    // dynamic shadow (PS1-style cheap lighting). Measured on the rendered picture with the camera fitted to the battlefield.
    private async Task ReadableCheck(BoardView board)
    {
        var selected = board.Selected?.Id;
        board.Select(null);
        board.Fit();
        // The id labels float over the bodies at this zoom; hidden while the picture is taken, so a body is sampled and
        // not its label. The icons drawn over the scene like the labels (a model's Blood Marker row of drops under its
        // label, target icons) are hidden too: run 340 sampled b1's pale empty drops as its ground.
        // (A redraw may make new labels meanwhile, so this repeats until a frame passes with none shown.)
        await Frames(8);
        var labels = new List<Node3D>();
        for (var tries = 0; tries < 20; tries++)
        {
            var shown = board.FindChildren("*", "Label3D", true, false).OfType<Node3D>()
                .Concat(board.FindChildren("*", "Sprite3D", true, false).OfType<Sprite3D>().Where(i => i.NoDepthTest))
                .Where(l => IsInstanceValid(l) && l.Visible).ToList();
            if (shown.Count == 0 && tries > 0)
            {
                break;
            }
            shown.ForEach(l => l.Visible = false);
            labels.AddRange(shown);
            await Frames(2);
        }
        var image = _main.GetViewport().GetTexture().GetImage();
        labels.Where(IsInstanceValid).ToList().ForEach(l => l.Visible = true);
        var origin = board.GetGlobalRect().Position;
        Color Sample(Vector2 local)
        {
            var at = origin + local;
            float r = 0, g = 0, b = 0;
            var n = 0;
            for (var dx = -1; dx <= 1; dx++)
            {
                for (var dy = -1; dy <= 1; dy++)
                {
                    var x = Math.Clamp((int)at.X + dx, 0, image.GetWidth() - 1);
                    var y = Math.Clamp((int)at.Y + dy, 0, image.GetHeight() - 1);
                    var c = image.GetPixel(x, y);
                    (r, g, b, n) = (r + c.R, g + c.G, b + c.B, n + 1);
                }
            }
            return new Color(r / n, g / n, b / n);
        }
        static float Distance(Color a, Color b) => new Vector3(a.R - b.R, a.G - b.G, a.B - b.B).Length();
        // A spot (board-local) the picture shows the battlefield at: not under the HUD strip or a box the screen keeps
        // there (Clickable), nor under any other drawn 2D control (a card, a note, a button), so the colour sampled is the
        // 3D scene's and not a panel's. Sampling under a dark panel made a body and its ground look the same. Only controls
        // after the battlefield in tree order count: those are drawn over it (the backdrop before it is drawn behind).
        var all = _main.FindChildren("*", "Control", true, false).OfType<Control>().ToList();
        var drawn = all.Skip(all.IndexOf(board) + 1)
            .Where(c => IsInstanceValid(c) && c.IsVisibleInTree()
                && c is PanelContainer or Panel or BaseButton or Godot.Label or RichTextLabel or TextureRect or ColorRect)
            .Select(c => c.GetGlobalRect()).ToList();
        bool Shown(Vector2 local) => Clickable(board, local) && !drawn.Any(r => r.Grow(2).HasPoint(origin + local));
        static double Channel(float v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        var scene = board.Scene;
        var problems = new List<string>();
        var samples = new List<string>();
        var bodies = new Dictionary<Rules.Core.State.Seat, List<Color>>();
        var fresh = new Dictionary<Rules.Core.State.Seat, List<Color>>();
        foreach (var m in scene?.Models.Where(m => m.Status == Rules.Core.State.ModelStatus.Standing) ?? [])
        {
            if (board.ScreenOf(m.X, m.Y, m.Standing + 0.6) is not { } body || body.X < 0 || body.Y < 0 || body.X > board.Size.X || body.Y > board.Size.Y)
            {
                continue;
            }
            Vector2? ground = null;
            (double X, double Y)? groundAt = null;
            for (var i = 0; i < 8 && ground is null; i++)
            {
                var angle = i * Math.PI / 4;
                var (gx, gy) = (m.X + Math.Cos(angle) * (m.Radius + 0.9), m.Y + Math.Sin(angle) * (m.Radius + 0.9));
                var free = gx > 0.5 && gy > 0.5 && gx < scene!.Width - 0.5 && gy < scene.Depth - 0.5 && m.Standing == 0
                    // No other body near enough to stand in front of the spot on screen.
                && !scene.Models.Any(o => o.Id != m.Id && Math.Sqrt((o.X - gx) * (o.X - gx) + (o.Y - gy) * (o.Y - gy)) < o.Radius + 1.6)
                    && !scene.Terrain.Any(t => gx > t.Area.X0 - 0.3 && gx < t.Area.X1 + 0.3 && gy > t.Area.Y0 - 0.3 && gy < t.Area.Y1 + 0.3);
                // Only a spot below the model on screen (in front of it), so the body never hides the ground sampled.
                if (free && board.ScreenOf(gx, gy) is { } spot && spot.Y > body.Y)
                {
                    ground = spot;
                    groundAt = (gx, gy);
                }
            }
            if (ground is not { } g || !Shown(g))
            {
                continue;
            }
            // Graphics stage G3: a figure is not one colour (a rifle or a shield may cover its sash from this camera), so the
            // body is sampled at several heights up its middle and the point that stands out most is the one compared.
            var gc = Sample(g);
            // The base counts too: a point of its top, on the side of the ground sampled (in front). Visual pass Stage 1:
            // the top now ends where the coloured rim starts (UnitPalette.RimWidth in from the edge), so the point is 0.7 of
            // the way to there, clear of the figure's feet and of the rim (run 320 sampled the rim's border instead).
            // Run 327: one point of the top could land under the figure's legs or rifle (b2 and b4 were then judged by their
            // dark figure and red rim alone), so the top is sampled at several points on the front half of the base, and,
            // like the body's heights, the one that stands out most counts.
            var front = new Vector2((float)(groundAt!.Value.X - m.X), (float)(groundAt.Value.Y - m.Y)).Normalized();
            var tops = new[] { -0.7f, 0f, 0.7f }
                .SelectMany(turn => new[] { 0.55, 0.85 }.Select(f => front.Rotated(turn) * (float)((m.Radius - Client.Core.UnitPalette.RimWidth) * f)))
                .Select(t => board.ScreenOf(m.X + t.X, m.Y + t.Y, m.Standing + 0.06))
                .OfType<Vector2>()
                .Where(Shown)
                .ToList();
            // Visual pass Stage 1: the seat's colour is on the base's rim, so the rim is sampled too (the middle of its band,
            // on the same side), and the seats are told apart by it.
            var rimOut = new Vector2((float)(groundAt.Value.X - m.X), (float)(groundAt.Value.Y - m.Y)).Normalized()
                * (float)(m.Radius - 0.03 - (Client.Core.UnitPalette.RimWidth - 0.03) / 2);
            var rimSpot = board.ScreenOf(m.X + rimOut.X, m.Y + rimOut.Y, m.Standing + 0.055);
            var spots = new[] { 0.35, 0.5, 0.6, 0.7, 0.85 }
                .Select(h => board.ScreenOf(m.X, m.Y, m.Standing + h))
                .Concat(tops.Select(t => (Vector2?)t))
                .Append(rimSpot)
                .OfType<Vector2>()
                .Append(body)
                .ToList();
            if (!spots.All(Shown) || rimSpot is not { } rim)
            {
                continue;
            }
            var rc = Sample(rim);
            var bc = spots.Take(spots.Count - 1)
                .Select(Sample)
                .DefaultIfEmpty(Sample(body))
                .MaxBy(c => Distance(c, gc));
            var ratio = (Math.Max(Luminance(bc), Luminance(gc)) + 0.05) / (Math.Min(Luminance(bc), Luminance(gc)) + 0.05);
            var distance = Distance(bc, gc);
            samples.Add($"{m.Id.Value} body {bc.ToHtml(false)} ground {gc.ToHtml(false)} ratio {ratio:0.00} distance {distance:0.00}");
            if (ratio < 1.6 && distance < 0.25)
            {
                // Every point sampled, so a failure says what each part of the model looked like.
                problems.Add($"{m.Id.Value} hard to see: ratio {ratio:0.00}, colour distance {distance:0.00} (points: "
                    + string.Join(" ", spots.Take(spots.Count - 1).Select(p => Sample(p).ToHtml(false))) + $"; {tops.Count} top points)");
            }
            samples[^1] += $" rim {rc.ToHtml(false)}";
            (bodies.TryGetValue(m.Seat, out var list) ? list : bodies[m.Seat] = []).Add(rc);
            if (!m.Activated)
            {
                (fresh.TryGetValue(m.Seat, out var freshList) ? freshList : fresh[m.Seat] = []).Add(rc);
            }
        }
        Color Mean(List<Color> c) => new(c.Average(x => x.R), c.Average(x => x.G), c.Average(x => x.B));
        // The seats are compared by their bases' rims, on models not yet activated (an activated one is greyed on purpose),
        // when each seat has one.
        var compare = fresh.Count == 2 ? fresh : bodies;
        var seatsApart = compare.Count == 2 ? Distance(Mean(compare[Rules.Core.State.Seat.One]), Mean(compare[Rules.Core.State.Seat.Two])) : 0;
        // The muted rims differ mostly in hue (blue against red), which straight RGB distance undersells: Windows at 17a9099
        // measured 0.30 and Linux runs 0.26 to 0.87 for the same colours. So the seats also count as apart when their hues
        // are at least 60 degrees apart and both rims still carry some colour (saturation 0.12 or more).
        var (hueApart, leastSaturation) = (0.0, 0.0);
        if (compare.Count == 2)
        {
            var (one, two) = (Mean(compare[Rules.Core.State.Seat.One]), Mean(compare[Rules.Core.State.Seat.Two]));
            var turn = Math.Abs(one.H - two.H);
            hueApart = Math.Min(turn, 1 - turn) * 360;
            leastSaturation = Math.Min(one.S, two.S);
        }
        var seatsTold = seatsApart >= 0.3 || (hueApart >= 60 && leastSaturation >= 0.12);
        if (bodies.Count == 2 && !seatsTold)
        {
            problems.Add($"the seats' bodies are only {seatsApart:0.00} apart in colour and {hueApart:0} degrees apart in hue (least saturation {leastSaturation:0.00})");
        }
        var cheap = !board.FogOn && !board.ShadowsOn;
        if (problems.Count > 0)
        {
            // The picture judged, kept with the run's screenshots, so a failure can be looked at.
            image.SavePng(System.IO.Path.Combine(_out, "readable-failed.png"));
        }
        board.Select(selected);
        Check("battlefield-readable", samples.Count >= 2 && bodies.Count == 2 && cheap && problems.Count == 0,
            $"{samples.Count} models sampled; seats {seatsApart:0.00} apart, hue {hueApart:0} degrees, least saturation {leastSaturation:0.00}; fog: {board.FogOn}; shadows: {board.ShadowsOn}; {(problems.Count == 0 ? "" : "problems: " + string.Join("; ", problems) + "; ")}{string.Join(" | ", samples)}");
    }

    // What is wrong with the closed card now (empty when it is only its tab, one button high, inside the battlefield).
    private static List<string> CollapsedProblems(Main main, BoardView board)
    {
        var problems = new List<string>();
        var tab = main.UnitTab.GetGlobalRect();
        var card = main.UnitCardRect;
        if (main.UnitCardOpen || main.UnitCardBoxShown)
        {
            problems.Add($"open {main.UnitCardOpen}, box drawn {main.UnitCardBoxShown}");
        }
        if (!main.UnitCardShownParts.SequenceEqual(["tab"]))
        {
            problems.Add($"shown: {string.Join(",", main.UnitCardShownParts)}");
        }
        if (card.Size.Y > tab.Size.Y + 1 || card.Size.X > tab.Size.X + 1 || tab.Size.Y < 4)
        {
            problems.Add($"card {card} larger than its tab {tab}");
        }
        if (!board.GetGlobalRect().Grow(1).Encloses(tab) || tab.End.X > main.GetViewportRect().Size.X + 1 || tab.End.Y > main.GetViewportRect().Size.Y + 1)
        {
            problems.Add($"tab {tab} not inside the battlefield {board.GetGlobalRect()}");
        }
        return problems;
    }

    // Proposal P1 (unit-card-closed-bar-buttons): with the card closed, choosing an action puts Confirm, Undo and Cancel
    // on the action bar beside the unit; the bar's Cancel stops choosing and sends nothing.
    private async Task UnitCardClosedBarButtonsCheck(BoardView board)
    {
        var main = (Main)_main;
        var interaction = board.Interaction;
        var lastCommand = Section("LAST COMMAND");
        var sent = interaction.SentCount;
        main.SetUnitCard(false);
        await Frames(3);
        var idle = board.BarLabels.ToList();
        var move = Interaction.Words(InteractionMode.Move);
        board.PressBar(move);
        await Frames(3);
        var choosing = board.BarLabels.ToList();
        var confirmLabel = main.PanelView?.ConfirmLabel;
        var onBar = interaction.Mode == InteractionMode.Move && confirmLabel is not null && choosing.Contains(confirmLabel) && choosing.Contains("Cancel")
            && !idle.Contains("Cancel") && main.UnitCardShownParts.SequenceEqual(["tab"]) && board.BarButtonAt("Cancel") is not null;
        board.PressBar("Cancel");
        await Frames(3);
        var cancelled = interaction.Mode == InteractionMode.None && interaction.SentCount == sent && Section("LAST COMMAND") == lastCommand;
        Check("unit-card-closed-bar-buttons", onBar && cancelled,
            $"bar before: {string.Join(" / ", idle)}; choosing a move: {string.Join(" / ", choosing)} (Confirm \"{confirmLabel}\"); card shows {string.Join(",", main.UnitCardShownParts)}; "
            + $"the bar's Cancel stopped choosing and sent nothing: {cancelled}");
    }

    // Stage U4: the checks that read the unit card read it opened, as a player would open it (the card's tab or U).
    private string PanelText => Opened.PanelText;

    // Proposal P1: the checks that use the card's own Confirm, Undo and Cancel open it first (closed, it is only its tab
    // and those buttons are on the action bar; unit-card-collapsed and unit-card-closed-bar-buttons check that).
    private Main Opened
    {
        get
        {
            var main = (Main)_main;
            if (!main.UnitCardOpen)
            {
                // The first time a check opens it, the card was closed until then (unit-tab reports it).
                _unitCardClosedAtFirstRead ??= !main.UnitCardEverOpened;
                main.SetUnitCard(true);
            }
            return main;
        }
    }

    private bool PanelHas(string text) => PanelText.Contains(text, StringComparison.Ordinal);

    // No label floating over the battlefield carries this text (the panel says it instead).
    private static bool OffField(BoardView board, string text) =>
        !All(board).OfType<Label3D>().Any(l => !l.IsQueuedForDeletion() && l.Text.Contains(text, StringComparison.Ordinal));

    // In the panel, and not over the battlefield.
    private bool InPanel(BoardView board, string text) => PanelHas(text) && OffField(board, text);

    // A real mouse click on a button; the keyboard focus goes back where it was, so later key presses still reach the
    // battlefield, as they would for a player who clicks a panel button and then uses the keys again on the battlefield.
    private async Task ClickButton(Button button)
    {
        var owner = GetViewport().GuiGetFocusOwner();
        var at = button.GetGlobalRect().GetCenter();
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at });
            await Frames(2);
        }
        // Give the keyboard focus back, as a mouse click does not move it, unless that control is now hidden.
        if (owner is not null && GodotObject.IsInstanceValid(owner) && !owner.IsQueuedForDeletion() && owner.IsVisibleInTree())
        {
            owner.GrabFocus();
        }
        await Frames(1);
    }

    private bool OverlayHas(BoardView board, string text) =>
        board.OverlayTexts.Any(t => t.Contains(text, StringComparison.Ordinal))
        && All(board).OfType<Label3D>().Any(l => !l.IsQueuedForDeletion() && l.Text.Contains(text, StringComparison.Ordinal));

    private static bool AllModelsInView(BoardView board, BoardScene scene) => scene.Models.All(m => board.InView(board.ScreenOf(m.X, m.Y, m.Standing)));

    // Each model's centre, shown on screen and turned back into a table point, lands within 0.05" and picks that model.
    private static bool PickRoundTrip(BoardView board, BoardScene scene, out string detail)
    {
        var worst = 0.0;
        var wrong = new List<string>();
        foreach (var m in scene.Models)
        {
            if (board.ScreenOf(m.X, m.Y, m.Standing) is not { } screen)
            {
                wrong.Add($"{m.Name} behind the camera");
                continue;
            }
            var back = board.TableAt(screen, m.Standing);
            worst = Math.Max(worst, back is { } p ? Math.Sqrt((p.X - m.X) * (p.X - m.X) + (p.Y - m.Y) * (p.Y - m.Y)) : 99);
            if (board.ModelAt(screen)?.Id != m.Id)
            {
                wrong.Add($"{m.Name} picked {board.ModelAt(screen)?.Name ?? "nothing"}");
            }
        }
        detail = $"{scene.Models.Count} models; largest error {worst.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}\"{(wrong.Count == 0 ? "" : "; " + string.Join(", ", wrong))}";
        return worst <= 0.05 && wrong.Count == 0;
    }

    private async Task Accessibility()
    {
        // Text size and high contrast are in the Menu (proposal G3).
        await OpenMenu(true);
        await ChooseOption(Option("Text 100%"), "Text 150%", "text-150");
        await Frames(5);
        Check("text-150-applied", _main.Theme?.DefaultFontSize == 27, $"default font size {_main.Theme?.DefaultFontSize}");
        var width = _main.GetViewportRect().Size.X;
        var overflow = Controls<Control>().Where(c => (c is Button or Godot.Label or OptionButton) && c.IsVisibleInTree() && c.GetGlobalRect().End.X > width + 1)
            .Select(Describe).ToList();
        Check("text-150-fits-width", overflow.Count == 0, overflow.Count == 0 ? $"all text within {width}px" : string.Join("; ", overflow));
        await Shot("host-text-150");
        _ = Opened;
        await Frames(3);
        Check("layout-text-150", PanelButtonsFit(out var buttons) && Strip().Length > 0 && Opened.PanelConfirm.IsVisibleInTree(), buttons);
        await Press(Controls<CheckButton>().FirstOrDefault(c => c.Text == "High contrast"), Key.Space, "contrast-space");
        var background = Controls<ColorRect>().FirstOrDefault()?.Color;
        Check("high-contrast-applied", background == Colors.Black && _main.Theme?.GetColor("font_color", "Label") == Colors.White,
            $"background {background}, text {_main.Theme?.GetColor("font_color", "Label")}");
        var plainHeadings = Controls<Godot.Label>().Where(l => l.Name == "SectionTitle" && l.HasThemeFontOverride("font")).Select(Describe).ToList();
        var plainButtons = _main.Theme?.HasStylebox("normal", "Button") != true;
        Check("ui-theme-high-contrast", plainHeadings.Count == 0 && plainButtons,
            $"section titles in the heading font: {(plainHeadings.Count == 0 ? "none" : string.Join("; ", plainHeadings))}; buttons Godot's own: {plainButtons}");
        await Shot("host-high-contrast");
        // Stage N3: the combat log's drawer is opened with its icon, then Tab reaches the list.
        await ClickButton(((Main)_main).LogButton);
        await Frames(4);
        var log = EventList();
        var reached = await FocusByTab(log, 60);
        await KeyPress(Key.Home);
        var top = log?.ScrollVertical;
        await KeyPress(Key.End);
        await Frames(3);
        var bottom = log?.ScrollVertical;
        await KeyPress(Key.Pageup);
        var paged = log?.ScrollVertical;
        Check("event-list-scrolls-with-keys", reached && top == 0 && bottom > 0 && paged < bottom, $"Tab reached the event list: {reached}; Home {top}, End {bottom}, Page Up {paged}");
        await KeyPress(Key.End);
        await Frames(3);
        Check("event-list-end-returns-to-newest", EventListAtBottom(), $"after End: {log?.ScrollVertical} of {log?.GetVScrollBar().MaxValue}");
        ((Main)_main).OpenLog(false);
        await Frames(2);
        var models = Section("MODELS").Split('\n');
        Check("seats-by-letter-not-colour", models.All(l => l.StartsWith("[A] ", StringComparison.Ordinal) || l.StartsWith("[B] ", StringComparison.Ordinal))
            && Section("MATCH").Contains("[A]") && Section("MATCH").Contains("[B]"), $"{models.Length} model lines, all with [A]/[B]");
        Check("feedback-in-words", Section("LAST COMMAND").Split(':')[0] is "DONE" or "SENT" or "REFUSED BY THE RULES" or "NOT TAKEN" or "OUT OF DATE" or "UNKNOWN" or "None yet.",
            Section("LAST COMMAND"));
        await ConnectionIndicatorCheck();
        // QoL I2: what was just chosen is in this window's settings file.
        var saved = ClientSettings.Parse(SettingsFile());
        // Turn the settings back so later screenshots are comparable.
        await Press(Controls<CheckButton>().FirstOrDefault(c => c.Text == "High contrast"), Key.Space, null);
        await ChooseOption(Option("Text 150%"), "Text 100%", null);
        await SettingsChecks(saved);
        await OpenMenu(false);
    }

    private string? SettingsFile() => ((Main)_main).SettingsPath is { } path && File.Exists(path) ? File.ReadAllText(path) : null;

    // QoL I2: every Menu choice is written to the settings file when it is made, and the file read again shows what it
    // holds (text size, contrast, scale, dice, camera); then the defaults are put back.
    private async Task SettingsChecks(ClientSettings whileChanged)
    {
        var main = (Main)_main;
        var board = Controls<BoardView>().First();
        var afterReset = ClientSettings.Parse(SettingsFile());
        var wanted = new ClientSettings(TextSize: 1, HighContrast: true, Dice: 3, TopDown: !board.TopDown, InterfaceScale: 0);
        File.WriteAllText(main.SettingsPath!, wanted.Format());
        main.LoadSettings();
        await Frames(5);
        var shown = Option("Text 125%") is not null && main.CurrentSettings == wanted && board.TopDown == wanted.TopDown
            && Controls<CheckButton>().FirstOrDefault(c => c.Text == "High contrast")?.ButtonPressed == true && _main.Theme?.DefaultFontSize == 22
            && Controls<OptionButton>().Any(o => o.Text == "Dice: Off");
        File.WriteAllText(main.SettingsPath!, ClientSettings.Default.Format());
        main.LoadSettings();
        await Frames(5);
        var back = main.CurrentSettings == ClientSettings.Default && Option("Text 100%") is not null && !board.TopDown && _main.Theme?.DefaultFontSize == 18;
        Check("settings-remembered", whileChanged.TextSize == 2 && whileChanged.HighContrast && afterReset == ClientSettings.Default && shown && back,
            $"file while changed: {whileChanged.Format().Trim().Replace('\n', ' ')}; after turning back: {afterReset.Format().Trim().Replace('\n', ' ')}; "
            + $"a file with {wanted.Format().Trim().Replace('\n', ' ')} read again and shown: {shown}; defaults back: {back}; file {main.SettingsPath}");
    }

    // Proposal G5: at 1280 x 800 the panel and log sit beside the battlefield; under 1100 pixels of width (1000 x 700) they
    // move under it, side by side, and the battlefield keeps the full width. Either way Confirm and Cancel are on the
    // first screen, their words fit, and nothing runs off the right edge.
    private async Task WindowSizeChecks()
    {
        var main = Opened;
        // Through the window itself: without a window manager (xvfb-run) DisplayServer.WindowSetSize does not resize the view.
        var window = _main.GetWindow();
        var original = window.Size;
        foreach (var (w, h) in new[] { (1000, 700), (1280, 800) })
        {
            window.Size = new Vector2I(w, h);
            for (var i = 0; i < 60 && _main.GetViewportRect().Size != new Vector2(w, h); i++)
            {
                await Frames(1);
            }
            await Frames(6);
            var size = _main.GetViewportRect().Size;
            var board = Controls<BoardView>().First(b => b.IsVisibleInTree()).GetGlobalRect();
            var panel = Controls<PanelContainer>().First(p => p.Name == "UnitPanel").GetGlobalRect();
            bool OnFirstScreen(Control c) => c.IsVisibleInTree() && main.PageY(c) + c.Size.Y <= size.Y - 2 * main.PageMargin.Y + 2;
            var fits = PanelButtonsFit(out var words);
            var buttonsShown = OnFirstScreen(main.PanelConfirm) && OnFirstScreen(main.PanelCancel) && fits;
            var overflow = Controls<Control>().Where(c => (c is Button or Godot.Label or OptionButton) && c.IsVisibleInTree() && c.GetGlobalRect().End.X > size.X + 1)
                .Select(Describe).ToList();
            // Stage N3: the battlefield has the whole width at every size, and the unit card is on it, at its bottom-left.
            var placed = board.Size.X >= size.X - 1 && board.Encloses(panel) && panel.Position.X - board.Position.X < 12 && board.End.Y - panel.End.Y < 12;
            Check($"layout-{w}x{h}", size == new Vector2(w, h) && placed && buttonsShown && overflow.Count == 0,
                $"window {size}; battlefield {board}; unit card {panel}; Confirm and Cancel on the first screen and fit: {buttonsShown} ({words}); "
                + (overflow.Count == 0 ? "nothing past the right edge" : "past the right edge: " + string.Join("; ", overflow)));
            await Shot($"host-layout-{w}x{h}");
        }
        // QoL I2: the interface scale makes buttons and panels larger; at 125% and 150% in 1280 x 800, and 125% in
        // 1000 x 700, Confirm and Cancel are still on the first screen, their words fit and nothing runs off the edge.
        foreach (var (w, h, index) in new[] { (1280, 800, 1), (1280, 800, 2), (1000, 700, 1) })
        {
            window.Size = new Vector2I(w, h);
            main.ChooseScale(index);
            for (var i = 0; i < 60 && window.Size != new Vector2I(w, h); i++)
            {
                await Frames(1);
            }
            await Frames(8);
            var factor = ClientSettings.InterfaceScales[index];
            var size = _main.GetViewportRect().Size;
            bool OnScreen(Control c) => c.IsVisibleInTree() && main.PageY(c) + c.Size.Y <= size.Y - 2 * main.PageMargin.Y + 2;
            var fits = PanelButtonsFit(out var words);
            var overflow = Controls<Control>().Where(c => (c is Button or Godot.Label or OptionButton) && c.IsVisibleInTree() && c.GetGlobalRect().End.X > size.X + 1)
                .Select(Describe).ToList();
            var scaled = Math.Abs(size.X - w / factor) < 2 && Math.Abs(size.Y - h / factor) < 2 && main.CurrentSettings.InterfaceScale == index;
            var shown = OnScreen(main.PanelConfirm) && OnScreen(main.PanelCancel);
            var note = main.ScaleNoteShown;
            Check($"layout-scale-{factor * 100:0}-{w}x{h}", scaled && (shown ? !note : note) && fits && overflow.Count == 0,
                $"window {w}x{h} at {factor * 100:0}%: content {size} (scaled: {scaled}); Confirm and Cancel on the first screen: {shown}; note that they are below: {note}; words fit: {fits} ({words}); "
                + $"battlefield top {main.BattlefieldTop:0}, row {main.BattlefieldRow.GetGlobalRect()}, panel {Controls<PanelContainer>().First(p => p.Name == "UnitPanel").GetGlobalRect()}, Confirm at {main.PageY(main.PanelConfirm):0}+{main.PanelConfirm.Size.Y:0}; "
                + (overflow.Count == 0 ? "nothing past the right edge" : "past the right edge: " + string.Join("; ", overflow)));
        }
        main.ChooseScale(0);
        // Stage K2: in every window size, text size and interface scale tried, the page has nothing to scroll and the HUD,
        // the panel's Confirm and Cancel, the hint buttons, the last command and the combat log are all inside the window.
        var offScreen = new List<string>();
        // Stage N4: one of the host's units chosen (nothing is sent), so its action bar is there for the Menu to keep clear of.
        var chooser = Controls<BoardView>().First(b => b.IsVisibleInTree());
        var selectedBefore = chooser.Selected?.Id;
        if ((chooser.Scene?.Models.FirstOrDefault(m => m.Yours && m.Eligible) ?? chooser.Scene?.Models.FirstOrDefault(m => m.Yours)) is { } mine)
        {
            chooser.Select(mine.Id);
        }
        foreach (var (w, h, text, scale) in new[] { (1280, 800, 0, 0), (1920, 1080, 0, 0), (1280, 800, 2, 0), (1280, 800, 0, 1), (1280, 800, 0, 2), (1000, 700, 0, 0), (1000, 700, 2, 0) })
        {
            window.Size = new Vector2I(w, h);
            main.ChooseTextSize(text);
            main.ChooseScale(scale);
            for (var i = 0; i < 60 && window.Size != new Vector2I(w, h); i++)
            {
                await Frames(1);
            }
            await Frames(10);
            var view = _main.GetViewportRect();
            var where = $"{w}x{h} text {ClientSettings.TextScales[text] * 100:0}% scale {ClientSettings.InterfaceScales[scale] * 100:0}% (content {view.Size})";
            if (main.MatchHeight > view.Size.Y + 1)
            {
                offScreen.Add($"{where}: the match needs {main.MatchHeight:0}px of {view.Size.Y:0}");
            }
            // Proposal P1: closed, the card is only its tab at this size, text size and scale; opened again, it is back.
            var sweepBoard = Controls<BoardView>().First(b => b.IsVisibleInTree());
            main.SetUnitCard(false);
            await Frames(3);
            foreach (var problem in CollapsedProblems(main, sweepBoard))
            {
                _collapseProblems.Add($"{where}: {problem}");
            }
            main.SetUnitCard(true);
            await Frames(3);
            if (!main.UnitCardBoxShown || !sweepBoard.GetGlobalRect().Grow(1).Encloses(main.UnitCardRect))
            {
                _collapseProblems.Add($"{where}: reopened card {main.UnitCardRect} (box {main.UnitCardBoxShown})");
            }
            _collapseSamples++;
            var hud = Controls<Godot.Label>().FirstOrDefault(l => l.Name == "TopHud" && l.IsVisibleInTree());
            // Stage N3: the combat log is a drawer; it is opened here to see it fit, and closed again.
            main.OpenLog(true);
            await Frames(4);
            var shown = new List<(string Name, Control? Control)>
            {
                ("HUD", hud), ("HUD centre", main.HudCentre), ("Confirm", main.PanelConfirm), ("Cancel", main.PanelCancel), ("last command", main.LastCommandLabel), ("combat log", main.CombatLog),
                ("corner icons", main.CornerIcons),
            };
            // A choice shown on the battlefield (the card of choices that belong to no model) is inside the window too.
            foreach (var hint in Controls<Button>().Where(b => b.HasMeta("hint") && b.IsVisibleInTree()))
            {
                shown.Add(($"choice {hint.Text}", hint));
            }
            // Stage N3 (battlefield-fills-window, no-side-column): the battlefield is the window's whole width and height
            // under anything above it, and nothing is beside it.
            var field = Controls<BoardView>().First(b => b.IsVisibleInTree()).GetGlobalRect();
            if (field.Size.X < view.Size.X - 1 || field.End.Y < view.Size.Y - 1 || field.Position.X > 1)
            {
                _fillProblems.Add($"{where}: battlefield {field}");
            }
            if (main.BattlefieldRow.GetChildCount() != 1 || Controls<Control>().Any(c => c.IsVisibleInTree() && c is Button or Godot.Label && !field.Encloses(c.GetGlobalRect()) && main.BattlefieldRow.IsAncestorOf(c)
                && !Controls<BoardView>().Any(b => b.IsAncestorOf(c))))
            {
                _columnProblems.Add($"{where}: something beside the battlefield");
            }
            foreach (var (name, control) in shown)
            {
                if (control is null || !control.IsVisibleInTree())
                {
                    offScreen.Add($"{where}: {name} not shown");
                    continue;
                }
                var rect = control.GetGlobalRect();
                if (rect.Position.X < -1 || rect.Position.Y < -1 || rect.End.X > view.Size.X + 1 || rect.End.Y > view.Size.Y + 1 || rect.Size.Y < 4)
                {
                    offScreen.Add($"{where}: {name} at {rect}");
                }
            }
            if (main.CombatLog.GetGlobalRect().Size.Y < 60)
            {
                offScreen.Add($"{where}: combat log only {main.CombatLog.GetGlobalRect().Size.Y:0}px tall");
            }
            await Shot($"host-on-screen-{w}x{h}-t{text}-s{scale}");
            await MenuCoverCheck(main, where, view.Size);
            main.OpenLog(false);
        }
        main.ChooseTextSize(0);
        main.ChooseScale(0);
        chooser.Select(selectedBefore);
        Check("match-on-screen", offScreen.Count == 0, offScreen.Count == 0
            ? "1280x800, 1920x1080, 1000x700 at text 100/150% and scale 100/125/150%: nothing to scroll; HUD, Confirm, Cancel, the choices shown, last command, corner icons and the open combat log inside the window"
            : string.Join(" | ", offScreen));
        Check("battlefield-fills-window", _fillProblems.Count == 0, _fillProblems.Count == 0 ? "at every size, text size and scale the battlefield is the window's whole width and height under the HUD" : string.Join(" | ", _fillProblems));
        Check("menus-never-cover", _menuSamples > 0 && _menuProblems.Count == 0, _menuProblems.Count == 0
            ? $"{_menuSamples} sizes, text sizes and scales: the Menu, opened with its icon while the log drawer was open, closed the drawer (one open at a time), is opaque with high-contrast text, inside the window, and covers none of: {string.Join(", ", _menuCovered.Order(StringComparer.Ordinal))}"
            : string.Join(" | ", _menuProblems));
        Check("unit-card-collapsed-sizes", _collapseSamples > 0 && _collapseProblems.Count == 0, _collapseProblems.Count == 0
            ? $"{_collapseSamples} window sizes, text sizes and scales: closed, the unit card is only its tab, inside the battlefield; opened, the card is back inside it"
            : string.Join(" | ", _collapseProblems));
        Check("no-side-column", _columnProblems.Count == 0, _columnProblems.Count == 0 ? "nothing beside the battlefield at any size: the unit card, last command and log are on it" : string.Join(" | ", _columnProblems));
        window.Size = original;
        await Frames(6);
    }

    private readonly List<string> _fillProblems = [];
    private readonly List<string> _menuProblems = [];
    private readonly HashSet<string> _menuCovered = [];
    private int _menuSamples;

    // Stage N4: the Menu opened (with the log drawer open: one open at a time) covers no control the screen shows.
    private async Task MenuCoverCheck(Main main, string where, Vector2 view)
    {
        // With the keyboard (Enter on the Menu button): a synthetic click lands elsewhere when the interface is scaled.
        await Press(main.MenuButton, Key.Enter, null);
        await Frames(4);
        _menuSamples++;
        var menu = main.MenuPanel.GetGlobalRect();
        if (!main.MenuOpen || main.LogOpen || main.OpenPanels != 1)
        {
            _menuProblems.Add($"{where}: Menu open {main.MenuOpen}, log drawer open {main.LogOpen}, {main.OpenPanels} open");
        }
        foreach (var (name, rect) in main.MenuMustNotCover())
        {
            _menuCovered.Add(name);
            if (rect.Intersects(menu))
            {
                _menuProblems.Add($"{where}: the Menu {menu} covers the {name} {rect}");
            }
        }
        if (menu.Position.X < -1 || menu.Position.Y < -1 || menu.End.X > view.X + 1 || menu.End.Y > view.Y + 1 || menu.Size.Y < 40)
        {
            _menuProblems.Add($"{where}: the Menu at {menu} in a window of {view}");
        }
        var back = (main.MenuPanel.GetThemeStylebox("panel") as StyleBoxFlat)?.BgColor;
        var ink = Controls<Godot.Label>().FirstOrDefault(l => main.MenuPanel.IsAncestorOf(l) && l.IsVisibleInTree())?.GetThemeColor("font_color");
        if (back is not { } bg || bg.A < 0.999f || ink is not { } fg || ContrastRatio(fg, bg) < 7)
        {
            _menuProblems.Add($"{where}: Menu background {back}, text {ink}{(back is { } b2 && ink is { } f2 ? $" (contrast {ContrastRatio(f2, b2):0.0})" : "")}");
        }
        await Press(main.MenuButton, Key.Enter, null);
        await Frames(2);
        main.OpenLog(true);
        await Frames(2);
    }

    // WCAG contrast ratio of two opaque colours.
    private static double ContrastRatio(Color a, Color b)
    {
        static double Channel(float c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        var (l1, l2) = (Luminance(a), Luminance(b));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }
    private readonly List<string> _columnProblems = [];
    private readonly List<string> _collapseProblems = [];
    private int _collapseSamples;

    // The panel's Confirm, Undo and Cancel show their whole words.
    private bool PanelButtonsFit(out string detail)
    {
        var main = (Main)_main;
        var parts = new List<string>();
        var fit = true;
        foreach (var button in new[] { main.PanelConfirm, main.PanelUndo, main.PanelCancel })
        {
            var font = button.GetThemeFont("font");
            var need = font.GetStringSize(button.Text, HorizontalAlignment.Left, -1, button.GetThemeFontSize("font_size")).X + 8;
            fit &= need <= button.Size.X;
            parts.Add($"{button.Text} {need:0}/{button.Size.X:0}px");
        }
        detail = string.Join(", ", parts);
        return fit;
    }

    private async Task OpenMenu(bool open)
    {
        if (((Main)_main).MenuOpen != open)
        {
            await ClickButton(((Main)_main).MenuButton);
            await Frames(2);
        }
    }

    // After the server restarted: automatic attempts (or Rejoin now, pressed with the keyboard once they stop) reach
    // the new server, and the screen must then say plainly what became of the match.
    private async Task AfterServerRestart()
    {
        var settled = await Until(() => Banner().Contains("Reconnecting", StringComparison.OrdinalIgnoreCase) ? null : Banner(), 90, "server-restart");
        if (ButtonNamed("Rejoin now") is { } rejoin)
        {
            await Press(rejoin, Key.Enter, "rejoin-now-after-restart-enter");
            await Frames(10);
            settled = await Until(() => Banner().Contains("Reconnecting", StringComparison.OrdinalIgnoreCase) ? null : Banner(), 60, "server-restart-rejoin");
        }
        Check("server-restart-clear", settled is not null && !Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) && Hint() is null,
            $"{Banner()} || actions: {Section("ALL CHOICES")}");
        await MatchResultChecks();
        Dump("server-restart");
    }

    // M7.5 stage 5a: once the match is over (here aborted: the server lost it), the screen shows the result, the final
    // state hash and the event count, and "Copy final hash" puts exactly that hash on the clipboard.
    private async Task MatchResultChecks()
    {
        var result = await Until(() => Section("RESULT OF THE MATCH") is { Length: > 0 } r ? r : null, 10, "match-result") ?? "";
        // Plain string parsing: the client's assemblies are limited (ClientAuthorityTest), so no Regex here.
        string? Value(string prefix) => result.Split('\n').FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
        var hash = Value("Final state hash: ") is { Length: 64 } h && h.All(char.IsAsciiHexDigitLower) ? h : null;
        var events = Value("Events: ") is { } e && int.TryParse(e, out var n) ? n : -1;
        var lastLine = Lines(LogText()).LastOrDefault() ?? "";
        var lastSeq = lastLine.IndexOf(']') is > 1 and var close && int.TryParse(lastLine[1..close], out var seq) ? seq : -2;
        var lost = Banner().Contains("no longer on the server", StringComparison.Ordinal);
        Check("match-result-shown", result.StartsWith("Result: ", StringComparison.Ordinal) && result.Contains("No result was recorded as a win or loss.", StringComparison.Ordinal)
            && hash is not null && events == lastSeq
            && (!lost || result.Contains("did not receive the server's abort message", StringComparison.Ordinal)),
            $"{result.Replace('\n', '|')} || last event [{lastSeq}]");
        await ResultOverlayCheck();
        await Shot($"{_role}-match-result");
        // The Windows clipboard can be opened by one program at a time ("Unable to open clipboard" otherwise), so the
        // two windows take turns: the host copies first, then the reopened client.
        if (_role == "reopen")
        {
            await Signal("host-copied", 60);
        }
        DisplayServer.ClipboardSet("");
        await Press(ButtonNamed("Copy final hash"), Key.Enter, "copy-final-hash-enter");
        await Frames(3);
        var copied = DisplayServer.ClipboardGet();
        Check("copy-final-hash", hash is not null && copied == hash, $"clipboard: {copied}; shown: {hash ?? "none"}");
        Write($"DUMP server-restart final_hash={hash ?? ""}");
        if (_role == "host")
        {
            Mark("final-hash-copied");
        }
    }

    // Battlefield UI 3, stage U6 (result-details): at the end the top of the result box says who won as the server's
    // outcome has it ("YOU WON", "YOU LOST" or "DRAW"; "SEAT A WINS" in hot-seat), the final scores by seat letter and
    // the reason; Details is closed at first, and a click on it shows the result line, the final hash with Copy final
    // hash, the event count and the summary.
    private async Task ResultDetailsCheck()
    {
        var main = (Main)_main;
        await Until(() => main.ResultView is not null && main.ResultBox.IsVisibleInTree() ? "ok" : null, 30, "result-view");
        await Frames(3);
        var closedAtFirst = !main.ResultDetailsOpen && main.ResultDetailsText.Length == 0;
        var view = main.ResultView;
        var state = main.ServerState;
        var hotSeat = _role.StartsWith("hotseat", StringComparison.Ordinal);
        var seat = _role is "pvp-a" or "gvt-a" or "tm-a" ? Rules.Core.State.Seat.One : Rules.Core.State.Seat.Two;
        var expected = state is { Outcome: { } outcome }
            ? outcome.Winner is not { } w ? "DRAW" : hotSeat ? $"SEAT {Words.SeatLetter(w)} WINS" : w == seat ? "YOU WON" : "YOU LOST"
            : null;
        var shown = main.ResultHeadlineText;
        var top = view is not null && state is not null && view.Headline == expected && shown.Contains(view.Headline, StringComparison.Ordinal)
            && shown.Contains($"A {state.One.VictoryPoints} – B {state.Two.VictoryPoints}", StringComparison.Ordinal)
            && state.Outcome is { } o && shown.Contains(Words.Reason(o.Reason), StringComparison.OrdinalIgnoreCase);
        await ClickButton(main.ResultDetailsButton);
        await Frames(3);
        var parts = (open: main.ResultDetailsOpen, hash: main.ResultDetailsText.Contains("\nFinal state hash: ", StringComparison.Ordinal), copy: ButtonNamed("Copy final hash") is { } copy && copy.IsVisibleInTree(), summary: main.SummaryText.Length > 0);
        var opened = parts.open && parts.hash && parts.copy && parts.summary;
        Check("result-details", closedAtFirst && top && opened,
            $"closed at first: {closedAtFirst}; top: {shown.Replace('\n', '|')} (wanted {expected}); Details shows the hash, Copy final hash and the summary: {opened} {parts}");
    }

    // Stage N3: the result is a compact box at the top-centre of the battlefield, under the HUD, inside the battlefield,
    // no wider than 620px at this scale, clear of the corner icons.
    private async Task ResultOverlayCheck()
    {
        await Frames(3);
        var main = (Main)_main;
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        var box = main.ResultBox.GetGlobalRect();
        var field = board?.GetGlobalRect();
        var icons = main.CornerIcons.GetGlobalRect();
        var centred = field is { } f && Math.Abs(box.GetCenter().X - f.GetCenter().X) <= 2;
        var inset = board?.TopInset ?? 0;
        var top = field is { } g && box.Position.Y >= g.Position.Y + inset + 2 && box.Position.Y <= g.Position.Y + inset + 14;
        var room = (field?.Size.Y ?? 0) - inset - 16;
        var compact = box.Size.Y <= Math.Max(160 * main.CurrentScale, room * 0.6f) + 2;
        Check("result-overlay", main.ResultBox.IsVisibleInTree() && field is { } inside && inside.Encloses(box) && centred && top && compact
            && box.Size.X <= 620 * main.CurrentScale + 1 && !box.Intersects(icons),
            $"result box {box} in the battlefield {field}: centred {centred}, just under the HUD (inset {inset:0}) {top}, width {box.Size.X:0} (at most {620 * main.CurrentScale:0}), height {box.Size.Y:0} (at most 60% of {room:0}) {compact}; corner icons {icons}");
    }

    // ---- single player (hot-seat) ----

    private const string HotSeatButton = "Hot-seat: play both sides in this window";

    // One window, both seats: the client starts the local server itself, seats you as Seat One and Seat Two, follows
    // the turn through deployment (placements sent from the battlefield for both seats), switches by hand with F2, and
    // stops the server when you leave.
    private async Task DevSteps()
    {
        await ChooseOption(Option("ranged"), _scenario, "dev-choose-scenario");
        await Press(ButtonNamed(HotSeatButton), Key.Enter, "dev-start-enter");
        if (await Until(() => Label("HOT-SEAT:")?.Text, 300, "hotseat") is null)
        {
            Check("dev-started", false, "the hot-seat match screen did not appear");
            return;
        }
        await Frames(10);
        if (Dialog<AcceptDialog>() is not null)
        {
            await KeyPress(Key.Escape);
        }
        var board = Controls<BoardView>().First(b => b.IsVisibleInTree());
        foreach (var step in (System.Environment.GetEnvironmentVariable("TRENCH_DEV") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            switch (step)
            {
                case "keys":
                    await KeySheetCheck(board);
                    break;
                case "shot":
                    await Shot("dev");
                    break;
                case "decision":
                    await DecisionCardCheck();
                    break;
                case "connection":
                    await ConnectionIndicatorCheck();
                    break;
                case "layout":
                    await LayoutChecks(board);
                    await WindowSizeChecks();
                    break;
                case "deploy":
                    await DevDeploy();
                    board = Controls<BoardView>().First(b => b.IsVisibleInTree());
                    break;
                case "perf":
                    await DevPerf(board);
                    break;
                case "views":
                    await DevViews(board);
                    break;
                case "readable":
                    await ReadableCheck(board);
                    break;
                case "figures":
                    UnitFiguresCheck(board);
                    break;
                case "psx":
                    await PsxCheck(board);
                    break;
                case "decor":
                    GroundDecorCheck(board);
                    TerrainModelsCheck(board);
                    break;
                case "effects":
                    await DevEffects(board);
                    break;
                case "anims":
                    await DevAnimations(board);
                    break;
                case "showcase":
                    await DevShowcase(board);
                    break;
                case "ragdolls":
                    await DevRagdolls(board);
                    break;
                case "walks":
                    await DevWalks(board);
                    break;
                case "theme":
                    UiThemeCheck();
                    break;
                default:
                    if (step.StartsWith("size", StringComparison.Ordinal) && step[4..].Split('x') is [var w, var h])
                    {
                        _main.GetWindow().Size = new Vector2I(int.Parse(w, System.Globalization.CultureInfo.InvariantCulture), int.Parse(h, System.Globalization.CultureInfo.InvariantCulture));
                        await Frames(10);
                    }
                    break;
            }
        }
    }

    // Dev only (TRENCH_DEV=deploy,anims; never in the checks): pictures of the animations mid-way, taken on plain frames
    // (Frames waits for animations to end). For three figures of very different heights (the art catalog swapped so every
    // model is drawn with one figure), a fall at 50%, 85% and 97% beside the lying drawing it hands over to, and an
    // Out of Action figure lying, half sunk and 90% gone; then, with the real figures, three explosions with marker bursts
    // at 10% and 50%, and a charge leaning in. Every beat is made up (PlayForCheck) and stretched to 20 s so a slow
    // software frame cannot move it on; nothing is sent.
    private async Task DevAnimations(BoardView board)
    {
        if (board.Scene?.Models is not { Count: > 1 } models)
        {
            return;
        }
        async Task Step(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        async Task Snap(string name)
        {
            await Step(3);
            var path = System.IO.Path.Combine(_out, $"{++_shots:00}-anim-{name}.png");
            GetViewport().GetTexture().GetImage().SavePng(path);
            Write($"SHOT {path}");
        }
        var model = models[0];
        var other = models.FirstOrDefault(m => m.Seat != model.Seat) ?? models[1];
        var real = board.Visuals.Catalog;
        board.Select(null);
        var types = models.Select(m => m.Type).OfType<string>().Distinct().ToList();
        foreach (var (name, file, height) in new[] { ("short", "units/wretched.glb", 1.11), ("mid", "units/holy-warrior.glb", 1.62), ("tall", "units/reliquary-walker.glb", 2.71) })
        {
            var entry = $"{{ \"file\": \"{file}\", \"height\": {height.ToString(System.Globalization.CultureInfo.InvariantCulture)} }}";
            var json = "{ \"entries\": { \"unit:default\": " + entry + string.Concat(types.Select(t => $", \"unit:{t}\": {entry}")) + " } }";
            if (VisualCatalog.TryParse(json, out var problem) is not { } catalog)
            {
                Write($"DEV anims catalog refused: {problem}");
                continue;
            }
            board.UseArt(catalog);
            board.CentreOn(model.Id, 4f + (float)height * 2);
            await Frames(10);
            await Snap($"{name}-standing");
            foreach (var t in new[] { 0.5, 0.85, 0.97 })
            {
                board.PlayForCheck(new Choreography([], [new Beat(0, BeatKind.Fall, -t * 20, 20, model.Id, other.Id)]));
                await Snap($"{name}-fall-{(int)(t * 100)}");
                board.FinishAnimations();
                await Step(2);
            }
            board.ShowStatusForPicture(model.Id, Rules.Core.State.ModelStatus.Down);
            await Snap($"{name}-lying-drawn");
            board.ShowStatusForPicture(model.Id, null);
            // The Out of Action figure: its fall is 45% of the beat, the sink the rest.
            board.HideForPicture(model.Id, true);
            var fall = 20 * Choreography.FallSeconds / (Choreography.FallSeconds + Choreography.SinkSeconds);
            foreach (var (label, at) in new[] { ("lying", fall * 0.999), ("half", fall + (20 - fall) * 0.5), ("ninety", fall + (20 - fall) * 0.9) })
            {
                board.PlayForCheck(new Choreography([], [new Beat(0, BeatKind.Casualty, -at, 20, model.Id, other.Id, Hit: true)]));
                await Snap($"{name}-casualty-{label}");
                board.FinishAnimations();
                await Step(2);
            }
            board.HideForPicture(model.Id, false);
        }
        board.UseArt(real);
        board.CentreOn(model.Id, 9);
        await Frames(10);
        TablePoint Near(double dx, double dy) => new(model.X + dx, model.Y + dy);
        foreach (var t in new[] { 0.1, 0.5 })
        {
            board.PlayForCheck(new Choreography([],
            [
                new Beat(0, BeatKind.Explosion, -t * 9, 9, model.Id, At: Near(1.5, 0), Size: 2),
                new Beat(0, BeatKind.Explosion, -t * 9 + 1.35, 9, model.Id, At: Near(-1.5, 1), Size: 2),
                new Beat(0, BeatKind.MartyrBlast, -t * 9 + 2.7, 9, model.Id, At: Near(0, -2), Size: 3),
                new Beat(0, BeatKind.Gas, -t * 12, 12, models[1].Id),
                new Beat(0, BeatKind.Fire, -t * 7, 7, model.Id),
            ]));
            await Snap($"blasts-{(int)(t * 100)}");
            board.FinishAnimations();
            await Step(4);
        }
        board.PlayForCheck(new Choreography([],
        [
            new Beat(0, BeatKind.Glide, -10, 20, model.Id, Motion: new Motion(model.Id, [new TablePoint(model.X, model.Y)]), From: Near(-3, 0)),
            new Beat(0, BeatKind.Lean, -10, 20, model.Id, other.Id),
        ]));
        await Snap("charge-lean");
        board.FinishAnimations();
        await Step(2);
        Write("DEV anims done");
    }

    // The ragdoll review (TRENCH_DEV=deploy,ragdolls, 2026-11-24): every figure of the catalog, seven to a row, falls from
    // the same chest-high shot; pictures of each row standing, early, mid-fall and at rest go to <out>/ragdolls/. Check
    // dev-ragdolls: every figure has its skeleton (the Reliquary Walker too since 2026-11-25), and each one lies over at the end
    // (or, on all fours, lies down: hips and neck low).
    // Dev only (TRENCH_DEV=deploy,walks, 2026-11-25): six figures of every build (a rifleman, a kneeling marksman, a
    // charging pilgrim, the all-fours beast, the Giant and the Walker) posed at four moments of the walk cycle, a picture
    // of each moment in <out>/walks/; check dev-walks: every one of them has a skeleton to walk with.
    private async Task DevWalks(BoardView board)
    {
        if (board.Scene is not { } scene)
        {
            Check("dev-walks", false, "no battlefield");
            return;
        }
        var dir = System.IO.Path.Combine(_out, "walks");
        System.IO.Directory.CreateDirectory(dir);
        board.Select(null);
        string[] files = ["units/rifleman.glb", "units/blind-marksman.glb", "units/trench-pilgrim.glb", "units/assault-beast.glb", "units/sanctified-giant.glb", "units/reliquary-walker.glb"];
        var at = new Vector3((float)scene.Width / 2 - 5f, 0, (float)scene.Depth / 2);
        var posed = 0;
        foreach (var (phase, name) in new[] { (0f, "a-together"), (Mathf.Pi / 2, "b-left-forward"), (Mathf.Pi, "c-together"), (3 * Mathf.Pi / 2, "d-right-forward") })
        {
            posed = board.WalkLineup(at, files, phase);
            board.LookAtTable(new Vector2(at.X + 4.5f, at.Z), 6f);
            await Frames(4);
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"walk-{name}.png"));
        }
        board.ClearRagdollLineup();
        Check("dev-walks", posed == files.Length, $"{posed} of {files.Length} figures posed walking; pictures in {dir}");
    }

    private async Task DevRagdolls(BoardView board)
    {
        if (board.Scene is not { } scene)
        {
            Check("dev-ragdolls", false, "no battlefield");
            return;
        }
        var dir = System.IO.Path.Combine(_out, "ragdolls");
        System.IO.Directory.CreateDirectory(dir);
        board.Select(null);
        var problems = new List<string>();
        var figures = 0;
        for (var row = 0; ; row++)
        {
            var at = new Vector3((float)scene.Width / 2 - 6f, 0, (float)scene.Depth / 2);
            List<(string File, bool Rigged, float Tilt, float X, bool Low)> seen = [];
            foreach (var t in new[] { 0.0, 0.15, 0.4, 1.0 })
            {
                seen = board.RagdollLineup(at, row * 7, 7, t);
                if (seen.Count == 0)
                {
                    break;
                }
                board.LookAtTable(new Vector2(at.X + 5.5f, at.Z), 9f);
                await Frames(4);
                GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"row{row + 1}-t{(int)(t * 100):000}.png"));
            }
            if (seen.Count == 0)
            {
                break;
            }
            // Close up, mid-fall and at rest, one picture a figure: torn or stretched joints show here.
            foreach (var t in new[] { 0.4, 1.0 })
            {
                var posed = board.RagdollLineup(at, row * 7, 7, t);
                foreach (var (file, _, _, x, _) in posed)
                {
                    board.LookAtTable(new Vector2(x + 0.5f, at.Z), 3.2f);
                    await Frames(3);
                    GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"close-{System.IO.Path.GetFileNameWithoutExtension(file)}-t{(int)(t * 100):000}.png"));
                }
            }
            foreach (var (file, rigged, tilt, _, low) in seen)
            {
                figures++;
                if (!rigged || (tilt < 1.0f && !low))
                {
                    problems.Add($"{file}: skeleton {rigged}, lying over {tilt:0.00} rad");
                }
                Write($"MARK ragdoll {file} skeleton {rigged} tilt {tilt:0.00} down {low}");
            }
        }
        board.ClearRagdollLineup();
        Check("dev-ragdolls", figures > 20 && problems.Count == 0, $"{figures} figures, pictures in {dir}; {string.Join(" | ", problems)}");
    }

    // The animation showcase (TRENCH_DEV=deploy,showcase; Test Center "Animation showcase"; docs/client.md): the staged
    // scenes of Client.Core.AnimationShowcase played through the real battlefield on the deployed models, close up, each
    // with a caption naming what to look for. Nothing is sent and the server's state is untouched. With
    // TRENCH_SHOWCASE=watch the window stays open for a person: F5 plays the scene again, F6 the next, F7 the one before,
    // F8 switches Full and Fast; closing the window ends it. Otherwise (the cloud, a quick look) every scene plays once at
    // real speed and a picture is saved every 0.12 s into <out>/showcase/, for looking through frame by frame.
    private static float? ShowcaseDistance;

    private async Task DevShowcase(BoardView board)
    {
        if (board.Scene is not { } table || AnimationShowcase.Scenes(table) is not { Count: > 0 } scenes)
        {
            Check("dev-showcase", false, $"needs three models on the table: {board.Scene?.Models.Count ?? 0}");
            return;
        }
        var watch = System.Environment.GetEnvironmentVariable("TRENCH_SHOWCASE") == "watch";
        // TRENCH_SHOWCASE_SLOW=4: captures in quarter-speed slow motion (pictures every 0.03 s of animation), and
        // TRENCH_SHOWCASE_ONLY=4,5: only those scenes. Dev only.
        var slow = double.TryParse(System.Environment.GetEnvironmentVariable("TRENCH_SHOWCASE_SLOW"), System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 1 ? s : 1;
        var only = (System.Environment.GetEnvironmentVariable("TRENCH_SHOWCASE_ONLY") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => int.TryParse(x, out var n) ? n : 0).Where(n => n > 0).ToHashSet();
        board.Select(null);
        // TRENCH_SHOWCASE_PITCH=20 and TRENCH_SHOWCASE_DISTANCE=6: a lower, closer camera (dev pictures only).
        if (float.TryParse(System.Environment.GetEnvironmentVariable("TRENCH_SHOWCASE_PITCH"), System.Globalization.CultureInfo.InvariantCulture, out var pitch))
        {
            board.PicturePitch = pitch;
        }
        if (float.TryParse(System.Environment.GetEnvironmentVariable("TRENCH_SHOWCASE_DISTANCE"), System.Globalization.CultureInfo.InvariantCulture, out var near))
        {
            ShowcaseDistance = near;
        }
        // On the moving model, far enough back that a charge's or a move's start (4" behind it) and the blasts are in view.
        var focus = scenes[0].Lines[0].Models![0];
        board.CentreOn(focus, 13f);
        var layer = new CanvasLayer { Layer = 100, Name = "ShowcaseCaption" };
        var panel = new PanelContainer { Position = new Vector2(16, 16) };
        var caption = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(560, 0) };
        caption.AddThemeFontSizeOverride("font_size", 18);
        panel.AddChild(caption);
        layer.AddChild(panel);
        _main.AddChild(layer);
        var hidden = new List<Rules.Core.State.ModelId>();
        var held = new List<Rules.Core.State.ModelId>();
        void Reset()
        {
            board.FinishAnimations();
            foreach (var id in hidden)
            {
                board.HideForPicture(id, false);
            }
            foreach (var id in held)
            {
                board.HoldAfterFall(id, null);
            }
            hidden.Clear();
            held.Clear();
            // Bodies (2026-11-23): a staged casualty's body goes with its scene (its model is still on the table).
            board.ClearStagedBodies();
        }
        void Caption(int i, bool ended) =>
            caption.Text = $"{i + 1} / {scenes.Count}   {scenes[i].Title}{(scenes[i].Speed is { } own ? $" ({own})" : "")}\nLook for: {scenes[i].Watch}\n"
                + (watch ? $"F5 play again · F6 next · F7 previous · F8 Full/Fast (now {board.Animation}){(ended ? "" : "   ...playing")}" : $"Animations: {board.Animation}");
        async Task Play(int i, string? frames)
        {
            Reset();
            await Frames(2);
            var scene = scenes[i];
            Caption(i, false);
            // A scene staged somewhere else on the table (by a terrain piece) looks there; the others at the actors.
            if (scene.Focus is { } spot)
            {
                board.LookAtTable(new Vector2((float)spot.X, (float)spot.Y), scene.FocusDistance);
            }
            else
            {
                board.CentreOn(scene.Watched ?? focus, ShowcaseDistance ?? 13f);
            }
            foreach (var (id, status) in scene.HoldAfter)
            {
                board.HoldAfterFall(id, status);
                held.Add(id);
            }
            board.PlayForCheck(scene.Plan(board.Animation));
            foreach (var id in scene.Hidden)
            {
                board.HideForPicture(id, true);
                hidden.Add(id);
            }
            var started = Time.GetTicksMsec();
            var switched = !scene.SwitchSeat;
            var next = 0UL;
            var shots = 0;
            while (Time.GetTicksMsec() - started < 12_000 * slow)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var at = Time.GetTicksMsec() - started;
                if (!switched && at > 350 * slow)
                {
                    switched = true;
                    Input.ParseInputEvent(new InputEventKey { Keycode = Key.F2, PhysicalKeycode = Key.F2, Pressed = true });
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    Input.ParseInputEvent(new InputEventKey { Keycode = Key.F2, PhysicalKeycode = Key.F2, Pressed = false });
                }
                if (frames is not null && at >= next)
                {
                    next = at + 120;
                    GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(frames, $"f{++shots:00}-{at:0000}ms.png"));
                }
                if (switched && !board.Gliding && board.EffectsShowing == 0 && at > 800 * slow)
                {
                    break;
                }
            }
            // Hold the end a moment (a picture of it too), so the last pose can be looked at.
            for (var wait = Time.GetTicksMsec(); Time.GetTicksMsec() - wait < 700;)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            if (frames is not null)
            {
                GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(frames, $"f{++shots:00}-end.png"));
            }
            Write($"MARK showcase {i + 1} \"{scene.Title}\" played in {(Time.GetTicksMsec() - started) / 1000.0:0.00} s{(frames is null ? "" : $", {shots} pictures in {frames}")}");
            Caption(i, true);
        }
        if (!watch)
        {
            var played = 0;
            if (slow > 1)
            {
                BoardView.SlowMotion(1 / slow);
            }
            for (var i = 0; i < scenes.Count; i++)
            {
                if (only.Count > 0 && !only.Contains(i + 1))
                {
                    played++;
                    continue;
                }
                var frames = System.IO.Path.Combine(_out, "showcase", $"{i + 1:00}");
                System.IO.Directory.CreateDirectory(frames);
                await Play(i, frames);
                played++;
            }
            Reset();
            BoardView.SlowMotion(1);
            layer.QueueFree();
            Check("dev-showcase", played == scenes.Count, $"{played} of {scenes.Count} scenes played, pictures in {System.IO.Path.Combine(_out, "showcase")}");
            return;
        }
        // Watch: until the window is closed.
        var current = 0;
        await Play(current, null);
        var down = new HashSet<Key>();
        bool Pressed(Key key)
        {
            var now = Input.IsPhysicalKeyPressed(key);
            var edge = now && !down.Contains(key);
            if (now)
            {
                down.Add(key);
            }
            else
            {
                down.Remove(key);
            }
            return edge;
        }
        while (IsInstanceValid(board))
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (Pressed(Key.F5))
            {
                await Play(current, null);
            }
            else if (Pressed(Key.F6))
            {
                current = (current + 1) % scenes.Count;
                await Play(current, null);
            }
            else if (Pressed(Key.F7))
            {
                current = (current + scenes.Count - 1) % scenes.Count;
                await Play(current, null);
            }
            else if (Pressed(Key.F8))
            {
                board.Animation = board.Animation == AnimationSpeed.Fast ? AnimationSpeed.Full : AnimationSpeed.Fast;
                await Play(current, null);
            }
        }
    }

    // Dev only: both seats deploy every model and answer who activates first (hints and placements, following the turn),
    // so the battlefield has models and no choice card over it.
    private async Task DevDeploy()
    {
        for (var actions = 0; actions < 80; actions++)
        {
            await Frames(3);
            var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
            if (board is null || ((Main)_main).ServerState is not { } state
                || state.Phase is not (Rules.Core.State.Phase.None or Rules.Core.State.Phase.PreGame or Rules.Core.State.Phase.Deployment or Rules.Core.State.Phase.Initiative))
            {
                break;
            }
            if (Hint() is { } hint)
            {
                var before = Section("LAST COMMAND");
                await Press(hint, Key.Enter, null);
                await Until(() => Section("LAST COMMAND") != before ? "answered" : null, 20, "dev-answer");
            }
            else if (board.Interaction.Available.Contains(InteractionMode.Place))
            {
                if (!await PlaceSomewhere(board))
                {
                    break;
                }
            }
            else
            {
                await Frames(10);
            }
        }
        await Frames(10);
        Check("dev-deployed", true, $"phase {((Main)_main).ServerState?.Phase}; {Controls<BoardView>().First(b => b.IsVisibleInTree()).Scene?.Models.Count(m => m.X > 0)} models on the battlefield");
    }

    // Dev only (graphics stages): frame time, draw calls, objects, primitives and memory with the camera fitted to the
    // battlefield, then close to a model; written to the log for before/after comparisons on the same machine.
    private async Task DevPerf(BoardView board)
    {
        board.Select(null);
        foreach (var (name, place) in new (string, Action)[]
        {
            ("fit", board.Fit),
            ("close", () => board.CentreOn(board.Scene?.Models.FirstOrDefault(m => m.X > 0)?.Id, 8)),
        })
        {
            place();
            await Frames(30);
            var times = new List<double>();
            var last = Time.GetTicksUsec();
            for (var i = 0; i < 240; i++)
            {
                await Frames(1);
                var now = Time.GetTicksUsec();
                times.Add((now - last) / 1000.0);
                last = now;
            }
            times.Sort();
            var info = (RenderingServer.RenderingInfo kind) => RenderingServer.GetRenderingInfo(kind);
            Check($"dev-perf-{name}", true, string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{times.Count} frames: mean {times.Average():0.00} ms ({1000 / times.Average():0.0} fps), median {times[times.Count / 2]:0.00} ms, 95th {times[(int)(times.Count * 0.95)]:0.00} ms; "
                + $"draw calls {info(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}, objects {info(RenderingServer.RenderingInfo.TotalObjectsInFrame)}, primitives {info(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}; "
                + $"video memory {info(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576.0:0.0} MB (textures {info(RenderingServer.RenderingInfo.TextureMemUsed) / 1048576.0:0.0} MB); "
                + $"static memory {OS.GetStaticMemoryUsage() / 1048576.0:0.0} MB; nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}; renderer {RenderingServer.GetCurrentRenderingMethod()}"));
        }
    }

    // Dev only: screenshots of the battlefield from the usual views, for looking at the art.
    // Dev pictures of the event effects (graphics stage G5) on the first two models, close up.
    private async Task DevEffects(BoardView board)
    {
        if (board.Scene?.Models is not { Count: > 1 } models)
        {
            return;
        }
        board.Select(null);
        board.CentreOn(models[0].Id, 6);
        await Frames(10);
        foreach (var (name, kind) in new[] { ("effect-flash", EffectKind.MuzzleFlash), ("effect-dirt", EffectKind.DirtPuff), ("effect-hit", EffectKind.HitPuff) })
        {
            board.ShowEffectForPicture(new EffectCue(kind, models[0].Id));
            await Frames(1);
            await Shot(name);
            await Frames(60);
        }
        Write($"DEV effects showing after: {board.EffectsShowing}");
    }

    private async Task DevViews(BoardView board)
    {
        board.Select(null);
        board.Fit();
        await Frames(10);
        await Shot("view-fit");
        var models = board.Scene?.Models.Where(m => m.X > 0).ToList() ?? [];
        if (models.Count > 0)
        {
            board.CentreOn(models[0].Id, 10);
            await Frames(10);
            await Shot("view-close-a");
            board.CentreOn(models[^1].Id, 10);
            await Frames(10);
            await Shot("view-close-b");
            board.Select(models[0].Id);
            board.CentreOn(models[0].Id, 16);
            await Frames(10);
            await Shot("view-selected");
            board.Select(null);
        }
        await KeyPress(Key.T);
        await Frames(10);
        await Shot("view-top-down");
        await KeyPress(Key.T);
        await Frames(5);
    }

    private async Task HotSeatPlay()
    {
        await MenuNavigationCheck();
        await MenuLookCheck();
        await RosterBuilderCheck();
        _pickerRosters = SaveCheckRosters();
        var pickerRosters = _pickerRosters;
        // Stage M1: from the main menu, Play, then the Play screen's hot-seat.
        await Press(ButtonNamed(Main.PlayText), Key.Enter, "hotseat-play-enter");
        await ConnectFeedbackCheck();
        await RosterPickersCheck(pickerRosters);
        await ChooseOption(Option("ranged"), _scenario, "hotseat-choose-scenario");
        await Press(ButtonNamed(Main.StartHotSeatText), Key.Enter, "hotseat-start-enter");
        // The first start builds the server, which can take a while.
        var line = await Until(() => Label("HOT-SEAT:")?.Text, 300, "hotseat");
        var problem = Controls<Godot.Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text.StartsWith("Could not start hot-seat", StringComparison.Ordinal))?.Text;
        Check("hotseat-started", line is not null && line.Contains("you control Seat One [A]", StringComparison.Ordinal) && line.Contains("Local server ws://127.0.0.1:", StringComparison.Ordinal),
            (line ?? problem ?? "the hot-seat match screen did not appear").Replace('\n', '|'));
        if (line is null)
        {
            return;
        }
        // The local server's address, from the hot-seat line; the runner checks its process separately.
        var urlText = line[(line.IndexOf("Local server ", StringComparison.Ordinal) + 13)..];
        var endpoint = new Uri(urlText[..urlText.IndexOf(' ')]);
        // The connection line follows the first status from the match controller (a moment after the hot-seat line).
        var reachable = await Reachable(endpoint);
        await Until(() => Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) ? "ok" : null, 10, "hotseat-connected");
        Check("hotseat-server-running", reachable && Banner().StartsWith("Connection: Connected", StringComparison.Ordinal), $"local server {endpoint}; {Banner()}");
        await Frames(5);
        if (Dialog<AcceptDialog>() is not null)
        {
            await KeyPress(Key.Escape);
        }
        await Shot("hotseat-started");
        // The window may already follow the turn to Seat Two; the code line and the hot-seat line name the same seat.
        var first = HotControlled();
        var other = first == "Seat One" ? "Seat Two" : "Seat One";
        Check("hotseat-one-window-both-seats", Label("Match code ")?.Text is { } code && code.Contains($"You are {first} [", StringComparison.Ordinal)
            && !code.Contains("Give the code", StringComparison.Ordinal) && Label("HOT-SEAT:")!.Text.Contains($"Switch to {other} with F2", StringComparison.Ordinal),
            $"{Label("Match code ")?.Text ?? "no match code line"} || {Label("HOT-SEAT:")?.Text.Replace('\n', '|')}");

        // Deployment, following the turn: hints (zone, roll-off decisions) and placements on the battlefield, as
        // whichever seat the window shows.
        var controlled = new List<string>();
        var actions = 0;
        var deadline = Time.GetTicksMsec() + 240_000;
        int Placed(string seat) => Lines(LogText()).Count(l => l.Contains($"] {seat} sets up ", StringComparison.Ordinal));
        while (Time.GetTicksMsec() < deadline && actions < 40 && (Placed("One") < 2 || Placed("Two") < 2))
        {
            await Frames(3);
            var seat = HotControlled();
            if (controlled.LastOrDefault() != seat)
            {
                controlled.Add(seat);
            }
            var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
            await TurnBannerStep(board, seat);
            if (Hint() is { } hint)
            {
                var before = Section("LAST COMMAND");
                await Press(hint, Key.Enter, null);
                // The answer, or the window following the turn to the other seat (whose last command is then shown).
                await Until(() => HotControlled() != seat || (Section("LAST COMMAND") is var now && now != before && !now.StartsWith("SENT:", StringComparison.Ordinal)) ? "answered" : null, 20, "hotseat-answer");
                actions++;
            }
            else if (board is not null && board.Interaction.Available.Contains(InteractionMode.Place) && !_deployChecked)
            {
                // Stage K4, once: the battlefield is already placing; a refused spot says why and sends nothing; one
                // click on a legal spot places the model.
                _deployChecked = true;
                if (await DeployDirectChecks(board))
                {
                    actions++;
                }
            }
            else if (board is not null && board.Interaction.Available.Contains(InteractionMode.Place))
            {
                if (!await PlaceSomewhere(board))
                {
                    Check("hotseat-place", false, $"{seat}: {board.Interaction.Notice} {Section("LAST COMMAND")}");
                    break;
                }
                actions++;
            }
            else
            {
                var events = Lines(LogText()).Count;
                await Until(() => Lines(LogText()).Count > events || Hint() is not null || HotControlled() != seat ? "changed" : null, 10, "hotseat-next");
            }
        }
        var one = Placed("One");
        var two = Placed("Two");
        Check("hotseat-both-seats-deploy", one >= 2 && two >= 2, $"{one} placements by Seat One and {two} by Seat Two, all sent from the battlefield of the seat shown");
        Check("hotseat-follows-turn", controlled.Distinct().Count() == 2 && controlled.Count >= 3, $"seats shown in turn: {string.Join(", ", controlled)}");
        Check("hotseat-whose-move-shown", Label("HOT-SEAT:")?.Text is { } now && now.Contains(" to move.", StringComparison.Ordinal), Label("HOT-SEAT:")?.Text.Replace('\n', '|') ?? "");
        await Shot("hotseat-deployed");

        // F2 switches by hand, and the switch is kept (following the turn waits for the match to move on).
        var shown = HotControlled();
        await KeyPress(Key.F2);
        await Frames(5);
        var switched = HotControlled();
        Check("hotseat-f2-switches", switched != shown && Label("Match code ")?.Text.Contains($"You are {switched}", StringComparison.Ordinal) == true,
            $"before F2: {shown}; after: {switched}; {Label("Match code ")?.Text}");
        await Frames(30);
        Check("hotseat-f2-kept", HotControlled() == switched, $"after 30 frames: {HotControlled()}");
        await SwitchMidShotStep();
        await LogBehindStep();
        await SpeedChoiceStep();
        await HitsSeeThroughStep();
        await ActionGesturesStep();
        await BlastsSeeThroughStep();

        await HotSeatFullMatch();

        // 2026-11-02 (Jason: "visually see the dice for the rolls"): every log row with a roll draws its dice.
        var logMain = (Main)_main;
        if (!logMain.LogDrawer.IsVisibleInTree())
        {
            await ClickButton(logMain.LogButton);
            await Frames(3);
        }
        var (rolls, drawn) = logMain.LogDice;
        Check("hotseat-log-draws-dice", rolls > 0 && drawn == rolls && logMain.LogDrawer.IsVisibleInTree(), $"{drawn} of {rolls} log rows with a roll draw its dice; log open: {logMain.LogDrawer.IsVisibleInTree()}");
        logMain.ShowFirstLogDice();
        await Frames(5);
        await Shot("hotseat-log-dice");

        // Leaving ends both seats and stops the local server: no process is left.
        await Press(ButtonNamed("Leave"), Key.Enter, "hotseat-leave-enter");
        var stopped = false;
        for (var i = 0; i < 20 && !stopped; i++)
        {
            stopped = !await Reachable(endpoint);
            if (!stopped)
            {
                await Frames(30);
            }
        }
        // Stage M1: Leave goes back to the main menu, with Play focused.
        await Frames(3);
        var main = (Main)_main;
        Check("hotseat-server-stopped", stopped && main.ScreenShown == "menu" && ButtonNamed(Main.PlayText) is { } play && Focused() == play,
            $"local server {endpoint} {(stopped ? "no longer accepts connections" : "still accepts connections")}; screen after Leave: {main.ScreenShown ?? "none"}, focus {Describe(Focused())}");
        await OnlineRosterCheck();
    }

    // Roster stage 5c (online-roster-match): on a server of its own, this window hosts from the Online page with a saved
    // roster chosen in "You play"; a second player (a client session in this check) joins with another roster. The
    // window then shows the real match: both rosters' names on the seats and the opponent's model by its roster name.
    // Then Leave, and the server is stopped.
    private async Task OnlineRosterCheck()
    {
        var main = (Main)_main;
        var repository = LocalServer.FindRepository(ProjectSettings.GlobalizePath("res://"));
        if (repository is null)
        {
            Check("online-roster-match", false, "the source folder was not found");
            return;
        }
        LocalServer? server = null;
        Match.Client.ClientSession? opponent = null;
        var problems = new List<string>();
        var steps = new List<string>();
        try
        {
            // The local server as hot-seat starts it (already built by the hot-seat match, so the build is quick).
            server = await LocalServer.StartAsync(repository, System.IO.Path.Combine(_out, "online-roster-server"));
            await Press(ButtonNamed(Main.PlayText), Key.Enter, null);
            await Until(() => main.ScreenShown == "play" ? "ok" : null, 5, "online-roster-play");
            await Press(ButtonNamed(Main.OnlineText), Key.Enter, null);
            await Until(() => main.PlayPageShown == "online" ? "ok" : null, 5, "online-roster-online");
            await TypeInto(Field("ws://"), server.Endpoint.ToString(), "online-roster-type-server");
            var online = Controls<OptionButton>().FirstOrDefault(o => o.Name == "RosterOnline" && o.IsVisibleInTree());
            await ChooseOption(online, _pickerRosters.Playable, null);
            if (online is null || ItemName(online, online.Selected) != _pickerRosters.Playable)
            {
                problems.Add("You play: the saved roster could not be chosen");
            }
            // Audit item R1: what the battlefield remembers of the hot-seat match just left, before this new match starts.
            var memoryBoard = Controls<BoardView>().FirstOrDefault();
            var newMatches = memoryBoard?.NewMatches ?? 0;
            var oldShapes = memoryBoard?.RememberedModels.Select(id => memoryBoard.RememberedShape(id)).OfType<ModelShape>().ToList() ?? [];
            await Press(ButtonNamed(Main.HostText), Key.Enter, null);
            var hosted = await Until(() => Label("Match code ") is { } l && l.Text.Contains("Seat One [A]", StringComparison.Ordinal) ? l.Text : null, 30, "online-roster-hosted");
            var code = main.MatchCode;
            if (hosted is null || code is null)
            {
                problems.Add($"hosting with {_pickerRosters.Playable}: {Controls<Godot.Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text.Length > 0)?.Text ?? "no match screen"}");
            }
            else
            {
                steps.Add($"hosted {code} with {_pickerRosters.Playable}");
                var joining = RosterMatch.PrepareOne(main.RosterFolder, _pickerRosters.Second);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                opponent = await Match.Client.ClientSession.ConnectAsync(server.Endpoint, timeout.Token);
                var answer = await opponent.JoinAsync(code, joining.Json, timeout.Token);
                steps.Add($"second player joined with {_pickerRosters.Second}: {answer.GetType().Name}");
                string Seats() => main.LastScreen?.View is { } v ? string.Join(" / ", v.Seats.Select(x => x.Warband)) + " · " + string.Join(", ", v.Models.Select(m => m.Name)) : "no match view";
                var shown = await Until(() => main.LastScreen?.View is { } v && v.Seats.Count == 2 && v.Seats[0].Warband == "Picker Line" && v.Seats[1].Warband == "Picker Saints"
                    && v.Models.Any(m => m.Name == "Lieutenant (b1)") && v.NamesProblem is null ? "ok" : null, 30, "online-roster-names");
                if (shown is null)
                {
                    problems.Add($"the window shows {Seats()} (problem: {main.LastScreen?.View.NamesProblem ?? "none"})");
                }
                else
                {
                    steps.Add($"the window shows {Seats()}");
                }
                await Frames(5);
                NewMatchResetCheck(Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()), newMatches, oldShapes);
                await Press(ButtonNamed("Leave"), Key.Enter, null);
                await Until(() => main.ScreenShown == "menu" ? "ok" : null, 10, "online-roster-left");
            }
        }
        catch (Exception e)
        {
            problems.Add($"{e.GetType().Name}: {e.Message}");
        }
        finally
        {
            if (opponent is not null)
            {
                await opponent.DisposeAsync();
            }
            if (server is not null)
            {
                await server.DisposeAsync();
            }
        }
        Check("online-roster-match", problems.Count == 0, problems.Count == 0 ? string.Join("; ", steps) : string.Join("; ", problems));
    }

    // Audit item R1 (board-new-match-reset): the battlefield starts a new match from nothing the last one left. After the
    // hot-seat match (Leave), this window hosts a match with two saved rosters: other warbands, so other bases, types and
    // places under the same ids (a1, b1, ...). Once it shows, the battlefield started a new match once, remembers only
    // models of this match's table, each with this match's type and base (none of the hot-seat match's), keeps no facing
    // (nothing has turned in this match yet), and plays nothing, with no casualty figure left.
    private void NewMatchResetCheck(BoardView? board, int newMatchesBefore, List<ModelShape> oldShapes)
    {
        if (board?.Scene is not { } scene)
        {
            Check("board-new-match-reset", false, "no battlefield shown for the roster match");
            return;
        }
        var remembered = board.RememberedModels.ToList();
        var stale = remembered.Where(id => scene.Find(id) is not { } now
            || board.RememberedShape(id) is { } shape && (shape.Type != now.Type || shape.Radius != now.Radius || shape.Seat != now.Seat)).Select(id => id.Value).ToList();
        var oldLeft = oldShapes.Where(o => board.RememberedShape(o.Id) is { } shape && shape == o).Select(o => o.Id.Value).ToList();
        var started = board.NewMatches - newMatchesBefore;
        Check("board-new-match-reset", started == 1 && stale.Count == 0 && oldLeft.Count == 0 && board.FacingCount == 0 && !board.Gliding && board.CasualtyNodes == 0,
            $"new matches started {started}; the hot-seat match left {oldShapes.Count} remembered models ({string.Join(", ", oldShapes.Take(4).Select(o => $"{o.Id.Value} {o.Type} r{o.Radius:0.00}"))}); "
            + $"now {remembered.Count} remembered, {scene.Models.Count} on this table ({string.Join(", ", scene.Models.Take(4).Select(m => $"{m.Id.Value} {m.Type} r{m.Radius:0.00}"))}); "
            + $"not of this table or not as it draws them: [{string.Join(", ", stale)}]; the hot-seat match's own still remembered: [{string.Join(", ", oldLeft)}]; "
            + $"facings kept {board.FacingCount}; playing {board.Gliding}; casualty figures {board.CasualtyNodes}");
    }

    // Whether a server answers at the address (a WebSocket connection is accepted).
    private static async Task<bool> Reachable(Uri endpoint)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await using var session = await Match.Client.ClientSession.ConnectAsync(endpoint, timeout.Token);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // "Seat One" or "Seat Two": the seat the hot-seat line says this window controls.
    // Battlefield UI 2, stage N5: what the turn banners and the bar's seat letter showed through the hot-seat match.
    private string _bannerSeat = "";
    private readonly List<string> _bannerProblems = [];
    private readonly List<string> _bannersSeen = [];
    private int _bannerChanges;
    private string? _bannerTiming;
    private bool _bannerTimingBad;
    private ulong _bannerLooked;
    private int _barSeatSamples;
    private readonly List<string> _barSeatProblems = [];

    // Each time the seat shown changes (following the turn or F2), the battlefield shows "SEAT B: YOUR TURN", or "SEAT B
    // DECIDES: ..." when the rules wait for that seat's decision, in the words HotSeat.TurnBanner takes from the server's
    // state; each one whose time runs out is gone after HotSeat.BannerSeconds. The bar, when shown, starts with the
    // shown seat's letter.
    private async Task TurnBannerStep(BoardView? board, string seat)
    {
        if (board is null || seat.Length == 0)
        {
            return;
        }
        var main = (Main)_main;
        var letter = seat == "Seat One" ? "A" : "B";
        if (board.BarRect is not null)
        {
            _barSeatSamples++;
            if (board.BarSeatText != $"[{letter}]" && _barSeatProblems.Count < 5)
            {
                _barSeatProblems.Add($"{seat}: bar starts \"{board.BarSeatText}\" ({string.Join(", ", board.BarTexts)})");
            }
        }
        if (seat == _bannerSeat)
        {
            return;
        }
        var first = _bannerSeat.Length == 0;
        _bannerSeat = seat;
        if (first)
        {
            // The match opens on a seat; the banner is for a change of seat.
            return;
        }
        _bannerChanges++;
        // The banner showing now, else (when the seat changed while the driver waited for an answer and its time has
        // already run out) the newest one the battlefield showed since the last look.
        var shownBefore = _bannerLooked;
        var text = await Until(() => board.TurnBannerText is { Length: > 0 } t ? t
            : board.TurnBannerHistory.LastOrDefault(h => h.Shown > shownBefore) is { Text: { } past } ? past : null, 3, "turn-banner");
        _bannerLooked = Time.GetTicksMsec();
        var expected = main.ShownState is { } state ? Client.Core.HotSeat.TurnBanner(state, seat == "Seat One" ? Rules.Core.State.Seat.One : Rules.Core.State.Seat.Two) : "(no state)";
        _bannersSeen.Add(text ?? "(none)");
        if (text != expected && _bannerProblems.Count < 5)
        {
            _bannerProblems.Add($"to {seat}: banner \"{text ?? "none"}\", the server's state says \"{expected}\"");
        }
        if (board.TurnBannerRect is { } box && (box.Position.Y < board.TopInset || box.End.X > board.Size.X || box.Position.X < 0) && _bannerProblems.Count < 5)
        {
            _bannerProblems.Add($"banner at {box} outside the battlefield under the HUD ({board.TopInset})");
        }
        BannerTiming(board);
    }

    // How long each banner stayed whose time ran out (not replaced by the next one).
    private void BannerTiming(BoardView board)
    {
        var lasted = board.TurnBannerHistory.Where(h => h.Gone is not null).Select(h => (h.Gone!.Value - h.Shown) / 1000.0).ToList();
        if (lasted.Count > 0)
        {
            _bannerTiming = $"{lasted.Min():0.00}-{lasted.Max():0.00}";
            if (lasted.Any(d => Math.Abs(d - Client.Core.HotSeat.BannerSeconds) > 0.35) && !_bannerTimingBad)
            {
                _bannerTimingBad = true;
                _bannerProblems.Add($"banners stayed {string.Join(", ", lasted.Select(d => d.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))} s (expected {Client.Core.HotSeat.BannerSeconds} s)");
            }
        }
    }

    // Audit item B1 (2026-11-21): a change of the seat shown while a shot is playing lets it play on. A made-up shot (seq 0,
    // so no counter of real events moves) between two models on the table starts 0.5 s from now; F2 then switches the
    // seat at once through HotSeat.Switch and Main's redraw, the same path a switch following the turn takes. The shot
    // must be playing at the switch, play every beat on its time (flash, tracer, hit), draw its tracer, be cut short by
    // nobody, and leave the battlefield still. Before B1 the switch showed it at once.
    private async Task SwitchMidShotStep()
    {
        var shown = HotControlled();
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        if (board?.Scene?.Models is not { Count: > 1 } models)
        {
            Check("hotseat-switch-keeps-playback", false, "no battlefield with two models to shoot between");
            return;
        }
        var (a, b) = (models[0], models[1]);
        var shot = new LogLine(0, "", null, Models: [a.Id, b.Id])
        {
            Effects = [new(EffectKind.MuzzleFlash, a.Id), new(EffectKind.HitPuff, b.Id)],
        };
        var plan = Choreography.Of([shot], id => id == a.Id ? new TablePoint(a.X, a.Y) : id == b.Id ? new TablePoint(b.X, b.Y) : null);
        var switches = board.SeatSwitches.Count;
        var tracers = board.TracersDrawn;
        // Beats only (no line for the dice tray), 0.5 s from now, so the shot is surely still to play at the switch.
        board.PlayForCheck(new Choreography([], [.. plan.Beats.Select(beat => beat with { Start = beat.Start + 0.5 })]));
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.F2, PhysicalKeycode = Key.F2, Pressed = true });
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.F2, PhysicalKeycode = Key.F2, Pressed = false });
        await Until(() => !board.Gliding && HotControlled() != shown ? "still" : null, 8, "switch-mid-shot");
        var record = board.SeatSwitches.Count > switches ? board.SeatSwitches[^1] : null;
        Check("hotseat-switch-keeps-playback", record is { PlayingBefore: true, CutBy: null, AtOnce: 0, Done: true } && record.Drawn >= 3
            && record.Kinds.Contains(BeatKind.Tracer) && board.TracersDrawn == tracers + 1 && HotControlled() != shown,
            record is null ? $"no change of the seat shown after F2 ({shown} -> {HotControlled()})"
            : $"{record.From} -> {record.To} by F2 with a made-up shot {(record.PlayingBefore ? "playing" : "not playing")}: {record.Drawn} beats drawn on their time, "
            + $"{record.AtOnce} shown at once, [{string.Join(" ", record.Kinds.Order())}], tracers drawn {board.TracersDrawn - tracers}, "
            + $"{(record.CutBy is { } cut ? $"cut short by {cut}" : "cut short by nobody")}, {(record.Done ? "still afterwards" : "never still")}");
    }

    // A made-up shot between the first two models on the table (seq 0: no counter of real events moves), its beats
    // stretched `stretch` times and starting `ahead` seconds from now, so it is surely still playing over a few frames.
    private static Choreography MadeUpShot(BoardView board, double ahead, double stretch)
    {
        var models = board.Scene!.Models;
        var (a, b) = (models[0], models[1]);
        var shot = new LogLine(0, "", null, Models: [a.Id, b.Id])
        {
            Effects = [new(EffectKind.MuzzleFlash, a.Id), new(EffectKind.HitPuff, b.Id)],
        };
        var plan = Choreography.Of([shot], id => id == a.Id ? new TablePoint(a.X, a.Y) : id == b.Id ? new TablePoint(b.X, b.Y) : null);
        return new Choreography([], [.. plan.Beats.Select(beat => beat with { Start = beat.Start * stretch + ahead, Seconds = beat.Seconds * stretch })]);
    }

    // Final animation review (hotseat-log-behind-waits): in hot-seat each seat has its own connection, so the seat shown
    // after a switch may have a log a moment behind what the battlefield already showed. Handed that shorter log (the
    // last three events missing) while a made-up shot plays, then the whole log again, the battlefield waits it out: the
    // shot plays on to its end, nothing is shown at once, and no event is taken in a second time (no line shown again,
    // so no dice, notes or sounds repeat). Before the fix the shorter log cut the shot and the three events came again.
    private async Task LogBehindStep()
    {
        var main = (Main)_main;
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        if (board?.Scene?.Models is not { Count: > 1 } || main.LastScreen is not { Log.Count: > 3 } screen)
        {
            Check("hotseat-log-behind-waits", false, $"needs two models and four events: {board?.Scene?.Models.Count} models, {main.LastScreen?.Log.Count} events");
            return;
        }
        await Until(() => !board.Gliding ? "idle" : null, 5, "behind-idle");
        var shown = 0;
        void Count(LogLine line) => shown++;
        board.LineShown += Count;
        var (behind, finished, tracers) = (board.LogsBehind, board.FinishedEarly.Count, board.TracersDrawn);
        board.PlayForCheck(MadeUpShot(board, 0.5, 4));
        board.Show(screen.Board, screen.State, screen.Seat, [.. screen.Log.Take(screen.Log.Count - 3)]);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var playing = board.Gliding;
        board.Show(screen.Board, screen.State, screen.Seat, screen.Log);
        await Until(() => !board.Gliding ? "still" : null, 10, "behind-still");
        board.LineShown -= Count;
        var waited = board.LogsBehind - behind;
        var cut = board.FinishedEarly.Count - finished;
        var drawn = board.TracersDrawn - tracers;
        Check("hotseat-log-behind-waits", waited == 1 && playing && cut == 0 && drawn == 1 && shown == 0,
            $"log of {screen.Log.Count} events handed with the last 3 missing, then whole, while a made-up shot played: waited out {waited}, "
            + $"still playing after it {playing}, cut short {cut} time(s) [{string.Join(",", board.FinishedEarly.Skip(finished))}], tracer drawn {drawn}, events shown again {shown}");
    }

    // Final animation review (hotseat-speed-choice-skips): choosing another Animations speed in the Menu while an update
    // plays shows what is playing at once, so Off stops the playback in flight (before, it kept playing at the old speed);
    // choosing the speed already set changes nothing. The Menu's own choice is picked (its ItemSelected), then put back.
    private async Task SpeedChoiceStep()
    {
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        var choice = Controls<OptionButton>().FirstOrDefault(o => o.Name == "AnimationChoice");
        if (board?.Scene?.Models is not { Count: > 1 } || choice is null)
        {
            Check("hotseat-speed-choice-skips", false, $"needs two models and the Animations choice: {board?.Scene?.Models.Count} models, choice {choice is not null}");
            return;
        }
        await Until(() => !board.Gliding ? "idle" : null, 5, "speed-idle");
        var was = choice.Selected;
        void Pick(int index)
        {
            choice.Select(index);
            choice.EmitSignal(OptionButton.SignalName.ItemSelected, (long)index);
        }
        // The same speed again: playback goes on.
        board.PlayForCheck(MadeUpShot(board, 0.5, 4));
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Pick(was);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var sameKeeps = board.Gliding;
        board.FinishAnimations();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        // Off mid-playback: shown at once, the tracer not drawn, nothing left playing.
        var tracers = board.TracersDrawn;
        board.PlayForCheck(MadeUpShot(board, 0.5, 4));
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var playing = board.Gliding;
        Pick((int)AnimationSpeed.Off);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var stopped = !board.Gliding && board.TracersDrawn == tracers && board.Animation == AnimationSpeed.Off;
        Pick(was);
        await Frames(2);
        Check("hotseat-speed-choice-skips", sameKeeps && playing && stopped && choice.Selected == was,
            $"same speed picked mid-playback: still playing {sameKeeps}; Off picked mid-playback: playing before {playing}, shown at once with no tracer drawn {stopped}; "
            + $"speed put back to \"{choice.GetItemText(was)}\" {choice.Selected == was}");
    }

    // Showcase review (hotseat-hits-see-through, 2026-11-23): a hit's red spatter and a blow's pale flash never hide the
    // model they land on. A made-up hit and a made-up blow are played through the battlefield (Full) and every frame each
    // red or pale effect square showing is measured: none more than 0.55 opaque, none larger than 0.4" (before: four fully
    // opaque red squares grown to 0.7" from one point, and an opaque flash grown to 0.65").
    private async Task HitsSeeThroughStep()
    {
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        if (board?.Scene?.Models is not { Count: > 1 } models)
        {
            Check("hotseat-hits-see-through", false, $"needs two models: {board?.Scene?.Models.Count}");
            return;
        }
        await Until(() => !board.Gliding && board.EffectsShowing == 0 ? "idle" : null, 5, "hits-idle");
        var speed = board.Animation;
        board.Animation = AnimationSpeed.Full;
        var (a, b) = (models[0], models[1]);
        var blow = new LogLine(0, "", null, Models: [a.Id, b.Id]) { Effects = [new(EffectKind.HitPuff, b.Id)] };
        var plan = Choreography.Of([blow], id => id == a.Id ? new TablePoint(a.X, a.Y) : id == b.Id ? new TablePoint(b.X, b.Y) : null);
        var (red, pale, worstAlpha, worstSize) = (0, 0, 0f, 0f);
        foreach (var made in new[] { MadeUpShot(board, 0, 1), new Choreography([], plan.Beats) })
        {
            board.PlayForCheck(made);
            for (var i = 0; i < 400 && (board.Gliding || board.EffectsShowing > 0); i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                foreach (var (colour, size, _) in board.ShowingSquares())
                {
                    var isRed = colour.R > 0.6f && colour.G < 0.3f && colour.B < 0.3f;
                    var isPale = colour.R > 0.95f && colour.G > 0.9f && colour.B > 0.75f;
                    if (!isRed && !isPale)
                    {
                        continue;
                    }
                    red += isRed ? 1 : 0;
                    pale += isPale ? 1 : 0;
                    worstAlpha = Math.Max(worstAlpha, colour.A);
                    worstSize = Math.Max(worstSize, size);
                }
            }
        }
        board.Animation = speed;
        Check("hotseat-hits-see-through", red > 0 && pale > 0 && worstAlpha <= 0.55f && worstSize <= 0.4f,
            $"a made-up hit and blow: {red} red spatter and {pale} pale flash squares seen over the frames; most opaque {worstAlpha:0.00} (at most 0.55), largest {worstSize:0.00}\" (at most 0.4)");
    }

    // Animation suite (hotseat-action-gestures, 2026-11-25): made-up ACTIONS played through the battlefield (Full): taking
    // aim, a shot (its recoil), digging in, tending a friend and a rally. Every frame the figures' crouch, lean and push are
    // measured: each gesture crouches (or the rally lifts) and leans, the shot kicks the shooter back, the friend tended
    // is reached for; and when it has played every figure is back exactly at rest, upright, nothing left playing.
    private async Task ActionGesturesStep()
    {
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        if (board?.Scene?.Models is not { Count: > 1 } models)
        {
            Check("hotseat-action-gestures", false, $"needs two models: {board?.Scene?.Models.Count}");
            return;
        }
        await Until(() => !board.Gliding && board.EffectsShowing == 0 ? "idle" : null, 5, "gestures-idle");
        var speed = board.Animation;
        board.Animation = AnimationSpeed.Full;
        var (a, b) = (models[0], models[1]);
        LogLine Act(Rules.Core.State.ModelId who, ActionStyle style, Rules.Core.State.ModelId? friend = null) =>
            new(0, "", null, Models: [who]) { Fx = BattleFx.None with { Action = new ActionCue(who, style, friend) } };
        TablePoint? Drawn(Rules.Core.State.ModelId id) => id == a.Id ? new TablePoint(a.X, a.Y) : id == b.Id ? new TablePoint(b.X, b.Y) : null;
        var report = new List<string>();
        var ok = true;
        var (gestures, recoils) = (board.GesturesStarted, board.RecoilsStarted);
        foreach (var (label, lines, mover, wantLift, wantAcross) in new (string, LogLine[], Rules.Core.State.ModelId, int, bool)[]
        {
            ("aim", [Act(a.Id, ActionStyle.Aim)], a.Id, -1, false),
            ("shot", [new LogLine(0, "", null, Models: [a.Id, b.Id]) { Effects = [new(EffectKind.MuzzleFlash, a.Id), new(EffectKind.DirtPuff, b.Id)] }], a.Id, 0, true),
            ("dig in", [Act(b.Id, ActionStyle.Fortify)], b.Id, -1, false),
            ("tend", [Act(b.Id, ActionStyle.Treat, a.Id)], b.Id, 0, true),
            ("rally", [Act(b.Id, ActionStyle.Rally)], b.Id, 1, false),
        })
        {
            board.PlayForCheck(Choreography.Of(lines, Drawn, AnimationSpeed.Full));
            var (low, high, lean, across) = (0f, 0f, 0f, 0f);
            for (var i = 0; i < 400 && (board.Gliding || board.EffectsShowing > 0); i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (board.FigureOffset(mover) is { } off)
                {
                    (low, high, across) = (Math.Min(low, off.Lift), Math.Max(high, off.Lift), Math.Max(across, off.Across));
                }
                lean = Math.Max(lean, Math.Abs(board.FacingOf(mover)?.Lean ?? 0));
            }
            await Frames(2);
            var rest = board.FigureOffset(mover) is { } end && Math.Abs(end.Lift) < 1e-3f && end.Across < 1e-3f && Math.Abs(board.FacingOf(mover)?.Lean ?? 1) < 1e-3f;
            var moved = (wantLift < 0 ? low < -0.04f : wantLift > 0 ? high > 0.03f : true) && (!wantAcross || across > 0.05f) && (wantLift == 0 || lean > 0.05f);
            ok &= rest && moved && !board.Gliding;
            report.Add($"{label}: lift {low:0.000}..{high:0.000}, lean {lean:0.00} rad, push {across:0.00} in {(moved ? "ok" : "MISSING")}, back at rest {rest}");
        }
        // Walk cycle (2026-11-25): a made-up 3" move of a figure with a skeleton: its legs swing while it glides (the left
        // thigh turned well off its standing pose at some point), and it ends exactly at rest.
        var walkFrames = board.WalkFrames;
        var to = new TablePoint(a.X + 3, a.Y);
        var walkLine = new LogLine(0, "", null, Motion: new Motion(a.Id, [to]), Models: [a.Id]);
        board.PlayForCheck(new Choreography([], [.. Choreography.Of([walkLine], id => id == a.Id ? new TablePoint(a.X, a.Y) : null, AnimationSpeed.Full).Beats
            .Select(beat => beat with { Seconds = beat.Seconds * 4 })]));
        var swingSeen = 0f;
        for (var i = 0; i < 600 && board.Gliding; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            swingSeen = Math.Max(swingSeen, board.LegSwing(a.Id) ?? 0);
        }
        await Frames(2);
        var legRest = board.LegSwing(a.Id) is { } after && after < 0.5f;
        var walked = board.LegSwing(a.Id) is null || (swingSeen > 10 && board.WalkFrames > walkFrames && legRest);
        ok &= walked;
        report.Add($"walk: {board.WalkFrames - walkFrames} frames posed, thigh swung up to {swingSeen:0.0} degrees, back at rest {legRest}{(board.LegSwing(a.Id) is null ? " (no skeleton)" : "")}");
        // Hit reactions (2026-11-26): a made-up hit that gives b a Blood Marker and leaves it standing: its trunk reels
        // back (a figure with a skeleton) and it ends exactly at rest.
        var woundsBefore = board.WoundsStarted;
        // Hit power (2026-11-26): a pistol wound, then a blast wound: the blast reels the trunk harder.
        var reels = new List<float>();
        var reeledBack = true;
        var driftSeen = 0f;
        var recoilPoses = board.RecoilPosesStarted;
        foreach (var power in new[] { HitPower.Light, HitPower.Explosive })
        {
            var shotAt = new LogLine(0, "", null, Models: [a.Id, b.Id]) { Effects = [new(EffectKind.MuzzleFlash, a.Id), new(EffectKind.HitPuff, b.Id)], Power = power };
            var wounding = new LogLine(0, "", null, Models: [a.Id, b.Id]) { Wounded = [b.Id], Power = power };
            board.PlayForCheck(Choreography.Of([shotAt, wounding], Drawn, AnimationSpeed.Full));
            var reelSeen = 0f;
            for (var i = 0; i < 400 && board.Gliding; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                reelSeen = Math.Max(reelSeen, board.TiltOf(b.Id)?.Tilt ?? 0);
                // (2026-11-26: the body recoils, the model itself never leaves its place.)
                if (board.LegSwing(b.Id) is not null && board.DrawnAt(b.Id) is { } now)
                {
                    driftSeen = Math.Max(driftSeen, new Vector2(now.X - (float)b.X, now.Y - (float)b.Y).Length());
                }
            }
            await Frames(2);
            reeledBack &= board.TiltOf(b.Id) is { Tilt: < 0.02f } && !board.Gliding && board.DrawnAt(b.Id) is { } home && Math.Abs(home.X - b.X) < 0.01f && Math.Abs(home.Y - b.Y) < 0.01f;
            reels.Add(reelSeen);
        }
        // (Measured hips to neck: the chest turns above the hips, so the trunk as a whole leans about half the turn.)
        var skeleton = board.LegSwing(b.Id) is not null;
        var stayed = !skeleton || (driftSeen < 0.005f && board.RecoilPosesStarted - recoilPoses == 2);
        var reeled = board.WoundsStarted == woundsBefore + 2 && (!skeleton || (reels[0] > 0.04f && reels[1] > reels[0] * 1.5f)) && reeledBack && stayed;
        ok &= reeled;
        report.Add($"wound: reels started {board.WoundsStarted - woundsBefore} (2), body recoils on the hit {board.RecoilPosesStarted - recoilPoses} (2), trunk reeled {reels[0]:0.00} rad by a pistol, {reels[1]:0.00} rad by a blast, model moved at most {driftSeen:0.000}\", back at rest on its place {reeledBack}");
        board.Animation = speed;
        // (Three shots: the gesture run's and the two wounds'.)
        ok &= board.GesturesStarted - gestures == 3 && board.RecoilsStarted - recoils == 3;
        Check("hotseat-action-gestures", ok, $"{string.Join("; ", report)}; gestures {board.GesturesStarted - gestures} (3), recoils {board.RecoilsStarted - recoils} (3)");
    }

    // Explosion review (hotseat-blasts-see-through, 2026-11-23): a blast reads as a burst, not a blob over the models. A
    // made-up grenade blast (2" radius) with fire, gas and shrapnel on the models caught, and a Martyrdom blast, are played
    // through the battlefield (Full) and every effect square is measured every frame: each drawn at the size it was given
    // (before, the billboard dropped the scale and every square was 1" across), none wider than 1.4"; none wider than 0.3"
    // more than 0.62 opaque (tiny sparks and debris may be bright); and the blast still throws at least 12 squares at once
    // (before: a 1.6" flash at 0.85 and fire squares at 0.7).
    private async Task BlastsSeeThroughStep()
    {
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        if (board?.Scene?.Models is not { Count: > 1 } models)
        {
            Check("hotseat-blasts-see-through", false, $"needs two models: {board?.Scene?.Models.Count}");
            return;
        }
        await Until(() => !board.Gliding && board.EffectsShowing == 0 ? "idle" : null, 5, "blasts-idle");
        var speed = board.Animation;
        board.Animation = AnimationSpeed.Full;
        var (a, b) = (models[0], models[1]);
        TablePoint? At(Rules.Core.State.ModelId id) => id == a.Id ? new TablePoint(a.X, a.Y) : id == b.Id ? new TablePoint(b.X, b.Y) : null;
        var lines = new List<LogLine>
        {
            new(0, "", null, Models: [a.Id]) { Fx = new BattleFx(false, null, [new BlastCue(BlastStyle.Weapon, new TablePoint(b.X, b.Y), 2)], []) },
            new(1, "", null, Models: [a.Id, b.Id]) { Fx = new BattleFx(false, null, [], [new MarkerCue(b.Id, MarkerStyle.Fire), new MarkerCue(b.Id, MarkerStyle.Gas), new MarkerCue(a.Id, MarkerStyle.Shrapnel)]) },
            new(2, "", null, Models: [a.Id]) { Fx = new BattleFx(false, null, [new BlastCue(BlastStyle.Martyrdom, new TablePoint(a.X, a.Y), BattleEffectsTracker.MartyrdomRadius)], []) },
        };
        var plan = Choreography.Of(lines, At);
        var (seen, most, worstAlpha, worstSize, keepsScale) = (0, 0, 0f, 0f, true);
        board.PlayForCheck(new Choreography([], plan.Beats));
        for (var i = 0; i < 600 && (board.Gliding || board.EffectsShowing > 0); i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var squares = board.ShowingSquares();
            most = Math.Max(most, squares.Count);
            foreach (var (colour, size, keeps) in squares)
            {
                seen++;
                keepsScale &= keeps;
                worstSize = Math.Max(worstSize, size);
                if (size > 0.3f)
                {
                    worstAlpha = Math.Max(worstAlpha, colour.A);
                }
            }
        }
        board.Animation = speed;
        Check("hotseat-blasts-see-through", seen > 0 && keepsScale && most >= 12 && worstSize <= 1.4f && worstAlpha <= 0.62f,
            $"a made-up grenade blast with fire, gas and shrapnel, then a Martyrdom blast: {seen} squares over the frames, all drawn at their size {keepsScale}, at most {most} at once (at least 12); "
            + $"largest {worstSize:0.00}\" (at most 1.4); most opaque square wider than 0.3\" {worstAlpha:0.00} (at most 0.62)");
    }

    // Stage N5: the whole match in this one window, both seats, following the turn: every choice by a mouse click on
    // the decision card or in the Menu, placements by clicks on the battlefield, until MATCH ENDED. The runner checks the
    // server's record with trench-cli verify.
    private async Task HotSeatFullMatch()
    {
        var main = (Main)_main;
        var deadline = Time.GetTicksMsec() + 1_200_000;
        var actions = 0;
        var stuck = 0;
        var idle = 0;
        var refusals = new List<string>();
        while (Time.GetTicksMsec() < deadline && !MatchOver() && stuck < 20 && actions < 2000)
        {
            await Frames(3);
            var seat = HotControlled();
            var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
            await TurnBannerStep(board, seat);
            if (board is not null && board.Interaction.Available.Contains(InteractionMode.Place) && board.Interaction.Pending is null)
            {
                stuck = await PlaceSomewhere(board) ? 0 : stuck + 1;
                actions++;
                idle = 0;
                continue;
            }
            if (Hint() is { } hint)
            {
                var before = Section("LAST COMMAND");
                var events = Lines(LogText()).Count;
                if (main.InClosedMenu(hint))
                {
                    await ClickButton(main.MenuButton);
                    await Frames(3);
                }
                if (!GodotObject.IsInstanceValid(hint) || hint.IsQueuedForDeletion() || !hint.IsVisibleInTree())
                {
                    continue;
                }
                await ClickButton(hint);
                var answered = await Until(() => HotControlled() != seat || Lines(LogText()).Count > events
                    || (Section("LAST COMMAND") is var now && now != before && !now.StartsWith("SENT:", StringComparison.Ordinal)) ? "answered" : null, 20, "hotseat-match-answer");
                var last = Section("LAST COMMAND");
                if (answered is null || (Lines(LogText()).Count == events && last.StartsWith("REFUSED", StringComparison.Ordinal)))
                {
                    stuck++;
                    if (refusals.Count < 5)
                    {
                        refusals.Add($"{seat} \"{hint.Text}\": {(answered is null ? "no answer" : last)}");
                    }
                }
                else
                {
                    stuck = 0;
                }
                actions++;
                idle = 0;
                continue;
            }
            var count = Lines(LogText()).Count;
            var changed = await Until(() => Lines(LogText()).Count != count || Hint() is not null || HotControlled() != seat || MatchOver()
                || Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { } b && b.Interaction.Available.Contains(InteractionMode.Place) ? "changed" : null, 5, "hotseat-match-wait");
            if (changed is null && ++idle >= 2)
            {
                // Nothing to do for the seat shown and nothing moving: the other seat must act (a switch by hand is
                // kept until the match moves on), so switch as a player would.
                await KeyPress(Key.F2);
                await Frames(5);
                idle = 0;
                stuck++;
            }
        }
        var ended = Lines(LogText()).LastOrDefault(l => l.Contains("MATCH ENDED", StringComparison.Ordinal)) ?? "";
        Check("hotseat-full-match", MatchOver() && ended.Length > 0,
            $"{(ended.Length > 0 ? ended : "no MATCH ENDED")}; {actions} clicks and placements by both seats in this window; {Lines(LogText()).Count} events{(refusals.Count == 0 ? "" : "; " + string.Join(" | ", refusals))}");
        if (Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { } timed)
        {
            FrameTimeCheck(timed);
        }
        // The final state hash this window shows, for the runner to compare with the server's signed record.
        var result = MatchOver() ? await Until(() => Section("RESULT OF THE MATCH") is { Length: > 0 } r ? r : null, 30, "hotseat-result") ?? "" : "";
        var hash = result.Split('\n').FirstOrDefault(l => l.StartsWith("Final state hash: ", StringComparison.Ordinal))?[18..] is { Length: 64 } h && h.All(char.IsAsciiHexDigitLower) ? h : null;
        Write($"DUMP hotseat-end final_hash={hash ?? ""}");
        // Windows run 2026-10-27: on a fast computer every banner of the match was replaced by the next before its time
        // ran out, so none was timed. The last one is never replaced: wait for it to run out and time it.
        if (_bannerTiming is null && Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { } bannerBoard && bannerBoard.TurnBannerHistory.Count > 0)
        {
            await Until(() => bannerBoard.TurnBannerHistory[^1].Gone is not null ? "gone" : null, (int)Math.Ceiling(Client.Core.HotSeat.BannerSeconds) + 3, "turn-banner-last");
            BannerTiming(bannerBoard);
        }
        Check("hotseat-turn-banner", _bannerChanges >= 2 && _bannerProblems.Count == 0 && _bannerTiming is not null,
            $"{_bannerChanges} seat changes, each with the server's words ({_bannersSeen.Count(b => b.Contains(" DECIDES: ", StringComparison.Ordinal))} decisions): {string.Join(" | ", _bannersSeen.Distinct().Take(6))}; banners whose time ran out stayed {_bannerTiming ?? "?"} s"
            + (_bannerProblems.Count == 0 ? "" : "; " + string.Join(" | ", _bannerProblems)));
        Check("hotseat-bar-seat-letter", _barSeatSamples > 0 && _barSeatProblems.Count == 0,
            $"{_barSeatSamples} looks at the action bar, each starting with the shown seat's letter" + (_barSeatProblems.Count == 0 ? "" : ": " + string.Join(" | ", _barSeatProblems)));
    }

    // Audit item B1 (2026-11-21, group abilities: its two hot-seat matches shoot, throw, charge and fight; the hotseat
    // group's match only ends activations): a change of the seat shown no longer cuts playback short. Over both matches, every
    // switch Main made because the seat follows the turn (HotSeat.FollowIfNeeded) while the battlefield was playing, or
    // with the update that caused it playing, must play on to its end: no FinishAnimations meanwhile, no beat shown at
    // once, the battlefield still again afterwards. At least one such switch must have played an action (a shot, blow,
    // throw, charge or move) after the switch, so the check is about an action that just happened (optional: not reported
    // when no switch came while something was playing).
    private static readonly HashSet<BeatKind> ActionBeats =
    [
        BeatKind.MuzzleFlash, BeatKind.Tracer, BeatKind.HitPuff, BeatKind.DirtPuff, BeatKind.Lob, BeatKind.Strike,
        BeatKind.Impact, BeatKind.Lunge, BeatKind.Lean, BeatKind.Glide,
    ];

    private async Task SwitchPlaybackCheck(BoardView board)
    {
        await Until(() => board.Gliding ? null : "still", 8, "switch-playback-end");
        var followed = board.SeatSwitches.Where(s => s.Followed).ToList();
        var playing = followed.Where(s => s.PlayingBefore || s.PlayingAfter).ToList();
        var actions = playing.Where(s => s.Kinds.Overlaps(ActionBeats) && s.Drawn > 0).ToList();
        var bad = playing.Where(s => s.CutBy is not null || s.AtOnce > 0 || !s.Done).ToList();
        string Describe(BoardView.SeatSwitch s) =>
            $"#{s.Seq} {s.From}->{s.To}{(s.PlayingBefore ? " playing before" : "")}{(s.PlayingAfter ? " playing after" : "")}: {s.Drawn} beats drawn, "
            + $"{s.AtOnce} at once, [{string.Join(" ", s.Kinds.Order())}]{(s.CutBy is { } cut ? $", cut by {cut}" : "")}{(s.Done ? "" : ", never still")}";
        Write($"MARK seat-switches {board.SeatSwitches.Count} ({followed.Count} following the turn); animation {board.Animation}, effect lines {board.EffectLines.Count(e => !e.Replayed)} live "
            + $"{board.EffectLines.Count(e => e.Replayed)} caught up, skipped {board.Skipped.Count}, glides {board.GlidesStarted}, tracer beats {board.TracerBeats}: {string.Join(" | ", playing.Select(Describe))}");
        // Optional (audit item B2's full run, 2026-11-21: 81 switches, none while playing): bot-played matches may give no
        // switch with something playing; then nothing is reported (hotseat-switch-keeps-playback always checks it). A
        // switch that cut playback short always fails.
        if (actions.Count == 0 && bad.Count == 0)
        {
            return;
        }
        Check("abilities-switch-keeps-playback", actions.Count > 0 && bad.Count == 0,
            $"{followed.Count} switches following the turn, {playing.Count} while playing, {actions.Count} playing an action after the switch, "
            + $"{bad.Count} cut short" + (bad.Count == 0 ? "" : ": " + string.Join(" | ", bad.Take(4).Select(Describe)))
            + (actions.Count == 0 ? "" : "; e.g. " + string.Join(" | ", actions.Take(3).Select(Describe))));
    }

    // ---- The owner's checklist of 2026-11-02 (group "abilities", docs/manual-test-checklist.md) ----
    //
    // Two hot-seat matches with saved rosters of real faction units that have the R5/R6 ACTIONS, weapons and upgrades:
    // Pilgrims against the Principality, then the Pilgrims' Mountain Monastery list (Piston Legs) against the Sultanate
    // (Trample). In its first activation each model tries every ACTION key it offers (the mode it starts, its stats line,
    // its preview's own words and its Confirm button) and every Combat menu key. Then each kind of ACTION is sent once
    // (Aim, Fortify, Enforced Orthodoxy, Laying on of Hands, Treat, Detonate); a Talisman model Dashes (so a failed Risky
    // roll asks Use or Keep); anything else attacks or moves towards the enemy. Every decision bar met is answered (a
    // Talisman used and kept in turn). At the end the log rows are read back: the narration and dice breakdown of each
    // ACTION sent, and what each decision led to. What the dice never brought about is reported as NOT TESTED.

    private static readonly (InteractionMode Mode, Key Key, string Stats, string Fact, string Confirm, string Declared)[] AbilityKeys =
    [
        (InteractionMode.Aim, Key.I, "Aim:", Previews.AimFact, "Confirm aim", "declares an Aim ACTION"),
        (InteractionMode.Fortify, Key.V, "Fortify:", Previews.FortifyFact, "Confirm fortify", "declares a Fortify ACTION"),
        (InteractionMode.Orthodoxy, Key.Y, "Enforced Orthodoxy:", Previews.OrthodoxyFact, "Confirm orthodoxy", "declares an Enforced Orthodoxy ACTION"),
        (InteractionMode.LayHands, Key.Z, "Laying on of Hands:", Previews.HandsFact, "Confirm laying on of hands", "declares a Laying on of Hands ACTION"),
        (InteractionMode.Treat, Key.H, "Treat:", Previews.TreatFact, "Confirm treat", "declares a Treat ACTION"),
        (InteractionMode.Detonate, Key.B, "Detonate:", Previews.MartyrdomFact, "Confirm detonation", "detonates (Martyrdom Device or Bursting Gut)"),
    ];

    private readonly Dictionary<InteractionMode, string> _abilityKeyResults = [];      // the key itself: "" when right
    private readonly Dictionary<InteractionMode, string> _abilityPreviewResults = [];  // a legal preview: "" when right
    private readonly Dictionary<string, string> _combatKeyResults = [];
    private readonly HashSet<InteractionMode> _abilitiesSent = [];
    private readonly HashSet<string> _abilityModelsTried = [];
    private readonly HashSet<string> _abilityActivations = [];
    private readonly Dictionary<Rules.Core.State.DecisionKind, List<string>> _decisionsMet = [];
    private readonly SortedDictionary<int, LogLine> _abilityLog = [];   // this match's rows by number
    private readonly List<LogLine> _abilityAll = [];                     // every match's rows, in order
    private int _talismanAnswers;
    private int _fiendOrders;

    private async Task AbilitiesPlay()
    {
        var main = (Main)_main;
        var rosters = SaveAbilityRosters(main.RosterFolder);
        OptionButton? Picker(string name) => Controls<OptionButton>().FirstOrDefault(o => o.Name == name && o.IsVisibleInTree());
        var ended = new List<string>();
        foreach (var (one, two, label) in rosters)
        {
            await Press(ButtonNamed(Main.PlayText), Key.Enter, null);
            await Until(() => main.ScreenShown == "play" && main.PlayPageShown == "choose" ? "ok" : null, 10, $"abilities-{label}-play");
            await ChooseOption(Picker("RosterSeatOne"), one, null);
            await ChooseOption(Picker("RosterSeatTwo"), two, null);
            await Press(ButtonNamed(Main.StartHotSeatText), Key.Enter, null);
            var line = await Until(() => Label("HOT-SEAT:")?.Text, 300, $"abilities-{label}-hotseat");
            var problem = Controls<Godot.Label>().FirstOrDefault(l => l.IsVisibleInTree() && (l.Text.StartsWith("Could not start hot-seat", StringComparison.Ordinal) || l.Text.Contains("cannot play yet", StringComparison.Ordinal)))?.Text;
            Check($"abilities-{label}-started", line is not null, line is null ? problem ?? "no hot-seat match" : $"{one} against {two}");
            if (line is null)
            {
                continue;
            }
            await Until(() => Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) ? "ok" : null, 20, $"abilities-{label}-connected");
            await Frames(5);
            if (Dialog<AcceptDialog>() is not null)
            {
                await KeyPress(Key.Escape);
            }
            ended.Add(await AbilitiesMatch(label));
            if (Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { } still)
            {
                await Until(() => still.Gliding ? null : "still", 8, $"abilities-{label}-still");
            }
            await Press(ButtonNamed("Leave"), Key.Enter, null);
            await Until(() => main.ScreenShown == "menu" ? "ok" : null, 20, $"abilities-{label}-left");
        }
        AbilityChecks(ended);
        if (Controls<BoardView>().FirstOrDefault() is { } played)
        {
            await SwitchPlaybackCheck(played);
        }
    }

    // Saved rosters for the two matches; every one is legal and fully playable (MatchReadinessTests and the probe that
    // chose them).
    private static (string One, string Two, string Label)[] SaveAbilityRosters(string folder)
    {
        string Save(string name, string faction, string? variant, params (string Unit, string[] Kit, string[] Upgrades)[] models)
        {
            var builder = RosterBuilder.Shipped();
            builder.ChooseFaction(faction);
            builder.ChooseVariant(variant);
            builder.Name = name;
            foreach (var (unit, kit, upgrades) in models)
            {
                builder.Select(builder.Add(unit));
                foreach (var piece in kit)
                {
                    builder.AddKit(piece);
                }
                foreach (var upgrade in upgrades)
                {
                    builder.ToggleUpgrade(upgrade);
                }
            }
            return System.IO.Path.GetFileName(builder.Save(folder));
        }
        var faith = Save("R6 Faith", "pilgrims", null,
            ("war-prophet", ["trench-club", "blessed-icon"], []),
            ("castigator", ["trench-club", "blessed-icon"], ["zealot-strength"]),
            ("trench-pilgrim", ["bolt-action-rifle", "medi-kit", "blessed-icon"], []),
            ("trench-pilgrim", ["trench-club", "incendiary-grenades"], []),
            ("ecclesiastic-prisoner", [], ["martyrdom-device"]));
        var iron = Save("R6 Iron", "principality", null,
            ("lieutenant", ["pistol", "pistol", "trench-club", "frag-grenades"], []),
            ("blind-marksman", ["sniper-rifle"], []),
            ("combat-engineer", ["pistol", "satchel-charge"], []),
            ("yeoman", ["grenade-launcher", "trench-club", "sword-axe"], []));
        var monastery = Save("R6 Monastery", "pilgrims", "mountain-monastery-pilgrimage",
            ("war-prophet", ["trench-club", "blessed-icon"], []),
            ("castigator", ["trench-club", "blessed-icon"], []),
            ("trench-pilgrim", ["bolt-action-rifle", "medi-kit", "blessed-icon"], []),
            ("reliquary-walker", ["piston-legs"], []));
        var brass = Save("R6 Brass", "sultanate", null,
            ("yuzbasi", ["trench-club"], ["janissary-veteran"]),
            ("brazen-bull", [], []),
            ("sapper", ["pistol"], []),
            ("alchemical-lion", [], ["fear"]),
            // Rules 1.1 (U149): the Temporal Assassin names a second target with its charge (the decision bars).
            ("assassin", ["trench-club"], []));
        // Rules 1.1 (U150, U151): the Court's SIN MARKERS and spells, against the Principality's guns (so Perversion comes up).
        var court = Save("R6 Court", "court", null,
            ("praetor", ["trench-club"], ["black-heart", "raining-blood"]),
            ("sorcerer", ["trench-club"], ["blessing-of-the-serpent-moon", "slavemaster"]),
            ("hell-knight", ["pistol", "trench-club"], []),
            ("chain-fiend", ["pistol", "trench-club"], []));
        return [(faith, iron, "match-1"), (monastery, brass, "match-2"), (court, iron, "match-3")];
    }

    private async Task<string> AbilitiesMatch(string label)
    {
        var main = (Main)_main;
        var deadline = Time.GetTicksMsec() + 1_200_000;
        var stuck = 0;
        var decisionTries = 0;
        var idle = 0;
        while (Time.GetTicksMsec() < deadline && !MatchOver() && stuck < 30)
        {
            await Frames(3);
            ReadAbilityLog(main);
            var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
            // Audit item B1: after a change of the seat shown, watch what the battlefield plays to its end before acting,
            // as a player would (a command sent would show the rest at once, rightly).
            if (board is { Gliding: true } && board.SeatSwitches.Count > 0 && !board.SeatSwitches[^1].Done)
            {
                await Until(() => board.Gliding ? null : "still", 8, "abilities-switch-playback");
            }
            var state = main.ServerState;
            var seat = HotControlled();
            if (board is not null && board.Interaction.Available.Contains(InteractionMode.Place) && board.Interaction.Pending is null)
            {
                stuck = await PlaceSomewhere(board) ? 0 : stuck + 1;
                continue;
            }
            if (board is not null && state?.Pending is { } pending && $"Seat {pending.Seat}" == seat)
            {
                if (await AnswerDecision(board, pending.Kind, label))
                {
                    stuck = 0;
                    decisionTries = 0;
                    continue;
                }
                // Not answerable yet (its buttons not drawn): wait for them rather than let a hint answer it; after a
                // few tries the hint does.
                if (++decisionTries < 10)
                {
                    continue;
                }
            }
            if (board is not null && state is { ActiveModel: { } active, Pending: null, InProgress: null } && state.FindModel(active) is { } model
                && $"Seat {model.Seat}" == seat && board.Interaction.Available.Contains(InteractionMode.Move) && _abilityActivations.Add($"{label} {state.Turn} {active.Value}"))
            {
                await AbilityActivation(board, state, active, label);
                stuck = 0;
                continue;
            }
            // A decision's choice in the Menu waits for the state that names it (above), so this loop answers it.
            if (Hint() is { } hint && (decisionTries >= 10 || !(hint.Text.StartsWith("Use a Talisman", StringComparison.Ordinal) || hint.Text.StartsWith("Spend ", StringComparison.Ordinal))))
            {
                var before = Section("LAST COMMAND");
                var events = Lines(LogText()).Count;
                if (main.InClosedMenu(hint))
                {
                    await ClickButton(main.MenuButton);
                    await Frames(3);
                }
                if (!GodotObject.IsInstanceValid(hint) || hint.IsQueuedForDeletion() || !hint.IsVisibleInTree())
                {
                    continue;
                }
                await ClickButton(hint);
                var answered = await Until(() => HotControlled() != seat || Lines(LogText()).Count > events
                    || (Section("LAST COMMAND") is var now && now != before && !now.StartsWith("SENT:", StringComparison.Ordinal)) ? "answered" : null, 20, "abilities-answer");
                stuck = answered is null ? stuck + 1 : 0;
                idle = 0;
                continue;
            }
            var count = Lines(LogText()).Count;
            var changed = await Until(() => Lines(LogText()).Count != count || Hint() is not null || HotControlled() != seat || MatchOver() ? "changed" : null, 5, "abilities-wait");
            if (changed is null && ++idle >= 2)
            {
                await KeyPress(Key.F2);
                await Frames(5);
                idle = 0;
                stuck++;
            }
        }
        ReadAbilityLog(main);
        var last = Lines(LogText()).LastOrDefault(l => l.Contains("MATCH ENDED", StringComparison.Ordinal)) ?? "";
        Check($"abilities-{label}-to-the-end", MatchOver() && last.Length > 0, last.Length > 0 ? last : $"no MATCH ENDED; last command {Section("LAST COMMAND")}");
        // Every row of the match, for reading the run afterwards.
        System.IO.File.WriteAllLines(System.IO.Path.Combine(_out, $"abilities-{label}-events.txt"), _abilityLog.Select(l => $"[{l.Key}] {l.Value.Text.Trim()}{(l.Value.Dice is { } d ? "  " + d : "")}"));
        _abilityAll.AddRange(_abilityLog.Values);
        _abilityLog.Clear();
        await Shot($"abilities-{label}-end");
        return last;
    }

    // Every log row the window has, kept by number (the log shows the newest 200).
    private void ReadAbilityLog(Main main)
    {
        foreach (var (seq, _) in main.LogRowModels)
        {
            if (!_abilityLog.ContainsKey(seq) && main.LogLineAt(seq) is { } line)
            {
                _abilityLog[seq] = line;
            }
        }
    }

    private async Task AbilityActivation(BoardView board, Rules.Core.State.MatchState state, Rules.Core.State.ModelId active, string label)
    {
        var interaction = board.Interaction;
        if (!await FocusByTab(board, 80))
        {
            return;
        }
        await MouseOff(board);
        var profile = state.Setup!.ProfileOf(active)!;
        // The keys each time until every one the model offers has shown a legal preview; the Combat keys once per model.
        foreach (var key in AbilityKeys.Where(k => interaction.Available.Contains(k.Mode) && _abilityPreviewResults.GetValueOrDefault(k.Mode) != ""))
        {
            await AbilityKeyTry(board, key);
        }
        if (_abilityModelsTried.Add($"{label} {active.Value}") && interaction.Available.Contains(InteractionMode.Combat))
        {
            await CombatKeysTry(board);
        }
        // A Medi-kit model with nobody to Treat moves next to a friend with a BLOOD MARKER or Down, so a Treat can be sent;
        // a Laying on of Hands model with nobody in reach, next to a friend with a BLOOD MARKER.
        foreach (var (mode, kind, down) in new[] { (InteractionMode.Treat, PreviewKind.Treat, true), (InteractionMode.LayHands, PreviewKind.LayHands, false) })
        {
            if (!_abilitiesSent.Contains(mode) && interaction.Available.Contains(mode)
                && Previews.ActionOpen(state, state.FindModel(active)!.Seat, active, kind) is not null
                // The scene's models, not state.Models: an ImmutableArray would make the client reference System.Collections.Immutable.
                && board.Scene?.Models.FirstOrDefault(m => m.Yours && m.Id != active && m.Status != Rules.Core.State.ModelStatus.OutOfAction
                    && (state.FindModel(m.Id)?.BloodMarkers > 0 || (down && m.Status == Rules.Core.State.ModelStatus.Down))) is { } hurt
                && await MoveNextTo(board, hurt.Id) && ((Main)_main).ServerState is { } moved)
            {
                state = moved;
                await AbilityKeyTry(board, AbilityKeys.First(k => k.Mode == mode));
            }
        }
        // Rules 1.1 (U151): the Court's Raining Blood (action bar) and Burning Inferno (Combat menu), once each.
        if (await CourtSpells(board, state, active))
        {
            return;
        }
        // Rules 1.1 (U149): a Temporal Assassin charges an enemy with another one also in charge range, so the split
        // question comes up in the window (the match loop answers its bars).
        if (await AssassinChargeStep(board, active, label))
        {
            return;
        }
        // Rules 1.1 (U146): Set Mine from the action bar, once a run: a model with it moves to touch a small terrain piece
        // first when it touches none; then the piece must be drawn MINED.
        if (await SetMineStep(board, active))
        {
            return;
        }
        // One ACTION of each kind is sent. Each step below first checks the activation goes on with nothing waiting: a
        // failed roll's decision (a Talisman, Blood Markers) is answered by the match loop, never by this step's keys.
        foreach (var key in AbilityKeys.Where(k => !_abilitiesSent.Contains(k.Mode) && interaction.Available.Contains(k.Mode)))
        {
            if (!await Going(active))
            {
                return;
            }
            if (await AbilitySend(board, key.Mode, key.Key))
            {
                _abilitiesSent.Add(key.Mode);
                return;
            }
        }
        // A Talisman model Dashes, so that a failed Risky roll asks whether to use one.
        if (!await Going(active) || profile.Talismans > 0 && interaction.Available.Contains(InteractionMode.Dash) && await SendPathByKeys(board, Key.D))
        {
            return;
        }
        // A BLAST weapon at a point, the enemy's own spot, each activation that can (a miss that scatters asks the opponent
        // where it lands).
        if (!await Going(active))
        {
            return;
        }
        if (Previews.BlastWeaponsOf(state, active).Length > 0 && board.Scene is { } scene && scene.Models.FirstOrDefault(m => m.Active) is { } shooter)
        {
            foreach (var enemy in scene.Models.Where(m => !m.Yours && m.Status != Rules.Core.State.ModelStatus.OutOfAction)
                .OrderBy(m => (m.X - shooter.X) * (m.X - shooter.X) + (m.Y - shooter.Y) * (m.Y - shooter.Y)).Take(3))
            {
                if (!await Going(active))
                {
                    return;
                }
                if (await BlastAtSend(board, enemy))
                {
                    return;
                }
            }
        }
        foreach (var action in new[] { Key.X, Key.C, Key.S })
        {
            if (!await Going(active) || await SendFirstLegalAttack(board, action))
            {
                return;
            }
        }
        if (!await Going(active))
        {
            return;
        }
        await SendFirstLegalMove(board);
        if (await Going(active))
        {
            await SendFirstLegalAttack(board, Key.S);
        }
    }

    // M, then the furthest point on the line to that friend, stopping with the bases 0.8" apart (a Treat reaches 1"), whose
    // preview looks legal; Space sends it. True when the server moved the model.
    private async Task<bool> MoveNextTo(BoardView board, Rules.Core.State.ModelId friendId)
    {
        var interaction = board.Interaction;
        if (board.Scene is not { } scene || scene.Models.FirstOrDefault(m => m.Active) is not { } me || scene.Find(friendId) is not ModelShape friend)
        {
            return false;
        }
        var (dx, dy) = (friend.X - me.X, friend.Y - me.Y);
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var stop = me.Radius + friend.Radius + 0.8;
        if (distance <= stop)
        {
            return false;
        }
        await KeyPress(Key.M);
        for (var share = 1.0; share > 0.05; share -= 0.05)
        {
            var reach = (distance - stop) * share;
            interaction.SetCursor(me.X + dx / distance * reach, me.Y + dy / distance * reach);
            await Frames(1);
            if (interaction.Preview is { Legal: true })
            {
                var before = Section("LAST COMMAND");
                var events = Lines(LogText()).Count;
                await KeyPress(Key.Space);
                return (await AnswerAfter(before, events)).StartsWith("DONE:", StringComparison.Ordinal);
            }
        }
        await KeyPress(Key.Escape);
        return false;
    }

    private bool StillActive(Rules.Core.State.ModelId active) =>
        ((Main)_main).ServerState is { ActiveModel: { } now, Pending: null } && now == active;

    // The activation goes on with nothing waiting, a few frames on (the state that names a new decision can follow the
    // Menu choice that offers it): no decision card and no decision choice in the Menu.
    private async Task<bool> Going(Rules.Core.State.ModelId active)
    {
        await Frames(5);
        var main = (Main)_main;
        var choice = Controls<Button>().Any(b => b.HasMeta("decision") && b.IsVisibleInTree())
            || main.MenuChoices.Any(b => b.HasMeta("hint") && b.Visible && DecisionWords.Any(w => b.Text.StartsWith(w, StringComparison.Ordinal)));
        return StillActive(active) && !choice;
    }

    private static readonly string[] DecisionWords = ["Use a Talisman", "Keep the Talisman", "Spend ", "Failed Morale", "Carry on the charge", "Stop the charge"];

    // The key starts its mode with its stats line; the first target the preview finds legal shows the ACTION's own words
    // and its Confirm button; Esc leaves it, sending nothing.
    private async Task AbilityKeyTry(BoardView board, (InteractionMode Mode, Key Key, string Stats, string Fact, string Confirm, string Declared) key)
    {
        var interaction = board.Interaction;
        var before = Section("LAST COMMAND");
        var problems = new List<string>();
        await KeyPress(key.Key);
        await Frames(2);
        if (interaction.Mode != key.Mode)
        {
            problems.Add($"{key.Key} started {interaction.Mode}");
        }
        if (interaction.Stats is not { } stats || !stats.StartsWith(key.Stats, StringComparison.Ordinal))
        {
            problems.Add($"stats \"{interaction.Stats}\"");
        }
        var count = interaction.Targets().Count;
        for (var i = 0; i < count && interaction.Preview is not { Legal: true }; i++)
        {
            await KeyPress(Key.N);
        }
        await Frames(2);
        var legal = interaction.Preview is { Legal: true };
        var seen = new List<string>();
        if (legal)
        {
            if (!interaction.Preview!.Facts.Contains(key.Fact))
            {
                seen.Add($"preview facts: {string.Join(" | ", interaction.Preview.Facts)}");
            }
            if (ButtonNamed(key.Confirm) is null)
            {
                seen.Add($"no \"{key.Confirm}\" button");
            }
        }
        var why = interaction.Preview?.Refusal?.Text ?? interaction.WhyNot(key.Mode) ?? "no target";
        await KeyPress(Key.Escape);
        await Frames(2);
        if (interaction.Mode != InteractionMode.None)
        {
            await KeyPress(Key.Escape);
        }
        if (Section("LAST COMMAND") != before)
        {
            problems.Add("something was sent");
        }
        // The key itself: a failure is kept. The preview: a pass is kept; until one, the latest reason it was not legal.
        if (_abilityKeyResults.GetValueOrDefault(key.Mode) is null or "")
        {
            _abilityKeyResults[key.Mode] = string.Join("; ", problems);
        }
        if (_abilityPreviewResults.GetValueOrDefault(key.Mode) != "")
        {
            _abilityPreviewResults[key.Mode] = legal ? string.Join("; ", seen) : $"no legal target yet ({why})";
        }
    }

    // In the Combat menu each numbered key the menu lists (4-9, 0) starts its attack, or is greyed with the rules' reason.
    private async Task CombatKeysTry(BoardView board)
    {
        var interaction = board.Interaction;
        await KeyPress(Key.C);
        await Frames(2);
        var entries = interaction.CombatEntries().Where(e => e.Key is "4" or "5" or "6" or "7" or "8" or "9" or "0").ToList();
        foreach (var entry in entries)
        {
            if (interaction.Mode != InteractionMode.Combat)
            {
                await KeyPress(Key.C);
                await Frames(2);
            }
            await KeyPress(entry.Key == "0" ? Key.Key0 : Key.Key0 + (entry.Key[0] - '0'));
            await Frames(2);
            var started = interaction.Mode == entry.Mode && interaction.Weapon == entry.Weapon && interaction.Stats is { Length: > 0 };
            var greyed = !entry.Enabled && entry.Why is { Length: > 0 } && interaction.Mode is InteractionMode.Combat or InteractionMode.None;
            var name = $"{entry.Key} {entry.Label}";
            var result = started || greyed ? "" : $"mode {interaction.Mode}, weapon {interaction.Weapon}, stats \"{interaction.Stats}\"";
            if (!_combatKeyResults.TryGetValue(name, out var was) || was != "")
            {
                _combatKeyResults[name] = result;
            }
            await KeyPress(Key.Escape);
            await Frames(2);
        }
        for (var i = 0; i < 2 && interaction.Mode != InteractionMode.None; i++)
        {
            await KeyPress(Key.Escape);
        }
    }

    // The ACTION's key, the first target whose preview looks legal, Space; true when the server took it.
    private async Task<bool> AbilitySend(BoardView board, InteractionMode mode, Key key)
    {
        var interaction = board.Interaction;
        await KeyPress(key);
        var count = interaction.Targets().Count;
        for (var i = 0; i < count && interaction.Preview is not { Legal: true }; i++)
        {
            await KeyPress(Key.N);
        }
        if (interaction.Mode != mode || interaction.Preview is not { Legal: true })
        {
            await KeyPress(Key.Escape);
            return false;
        }
        var before = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        await KeyPress(Key.Space);
        return (await AnswerAfter(before, events)).StartsWith("DONE:", StringComparison.Ordinal);
    }

    // Rules 1.1 (U151): what Raining Blood and Burning Inferno did ("... sent" once one went through).
    private readonly Dictionary<string, string> _courtSpells = [];

    // Rules 1.1 (U149): C 2 (Charge), then N through the targets until one whose preview is legal has another enemy within
    // 12" of the Assassin besides it; Space. Until the redeploy bar has been met once.
    private async Task<bool> AssassinChargeStep(BoardView board, Rules.Core.State.ModelId active, string label)
    {
        var interaction = board.Interaction;
        if (_decisionsMet.ContainsKey(Rules.Core.State.DecisionKind.SplitPlace) || !interaction.Available.Contains(InteractionMode.Charge)
            || ((Main)_main).ServerState is not { Pending: null, InProgress: null } state || state.Setup?.ProfileOf(active) is not { TemporalAssassin: true }
            || board.Scene is not { } scene || scene.Find(active) is not { } me || !await Going(active))
        {
            return false;
        }
        double Gap(ModelShape m) => Math.Sqrt((m.X - me.X) * (m.X - me.X) + (m.Y - me.Y) * (m.Y - me.Y)) - m.Radius - me.Radius;
        var enemies = scene.Models.Where(m => !m.Yours && m.Status != Rules.Core.State.ModelStatus.OutOfAction).ToList();
        var near = enemies.Where(m => Gap(m) <= 12).Select(m => m.Id).ToHashSet();
        if (near.Count < 2)
        {
            // Not there yet: Move, then Dash, straight at the nearest enemy, stopping 3" short (the charge comes next turn).
            var moved = false;
            foreach (var (key, mode) in new[] { (Key.M, InteractionMode.Move), (Key.D, InteractionMode.Dash) })
            {
                if (!interaction.Available.Contains(mode) || !await Going(active) || board.Scene is not { } now || now.Find(active) is not { } at
                    || enemies.OrderBy(Gap).FirstOrDefault() is not { } nearest || now.Find(nearest.Id) is not { } enemy)
                {
                    continue;
                }
                var (dx, dy) = (enemy.X - at.X, enemy.Y - at.Y);
                var distance = Math.Sqrt(dx * dx + dy * dy);
                var room = distance - enemy.Radius - at.Radius - 3;
                if (room <= 0.5)
                {
                    continue;
                }
                await KeyPress(key);
                for (var share = 1.0; share > 0.05; share -= 0.05)
                {
                    interaction.SetCursor(at.X + dx / distance * room * share, at.Y + dy / distance * room * share);
                    await Frames(1);
                    if (interaction.Preview is { Legal: true })
                    {
                        var before = Section("LAST COMMAND");
                        var events = Lines(LogText()).Count;
                        await KeyPress(Key.Space);
                        var answer = await AnswerAfter(before, events);
                        Mark("abilities-assassin-approach", $"{active.Value} {mode} {share:0.00} of {room:0.0}\" towards {enemy.Id.Value}: {answer}");
                        moved |= answer.StartsWith("DONE:", StringComparison.Ordinal);
                        break;
                    }
                }
                for (var i = 0; i < 2 && interaction.Mode != InteractionMode.None; i++)
                {
                    await KeyPress(Key.Escape);
                }
            }
            return moved;
        }
        await ActionKey(Key.C);
        var count = interaction.Targets().Count;
        for (var i = 0; i < count; i++)
        {
            if (interaction.Preview is { Legal: true } && interaction.Target is { } target && near.Contains(target))
            {
                var before = Section("LAST COMMAND");
                var events = Lines(LogText()).Count;
                await KeyPress(Key.Space);
                var answer = await AnswerAfter(before, events);
                Mark("abilities-assassin-charge", $"{active.Value} charges {target.Value} with {near.Count - 1} other enemy within 12\": {answer}");
                if (!answer.StartsWith("DONE:", StringComparison.Ordinal))
                {
                    return false;
                }
                // The rest of the split in this activation: its decisions answered in the window (the split question,
                // a carry-on, the redeploy), each Fight sent with X (first the charge's target, then the second one).
                for (var step = 0; step < 16 && ((Main)_main).ServerState is { } now && now.ActiveModel == active && now.Phase == Rules.Core.State.Phase.Activation; step++)
                {
                    await Frames(5);
                    if (now.Pending is { } pending && $"Seat {pending.Seat}" == HotControlled())
                    {
                        await AnswerDecision(board, pending.Kind, label);
                        continue;
                    }
                    if (now.Pending is not null || now.InProgress is not null)
                    {
                        continue;
                    }
                    if (!interaction.Available.Contains(InteractionMode.Fight) || !await SendFirstLegalAttack(board, Key.X))
                    {
                        Mark("abilities-assassin-fights", $"{active.Value}: no more Fight (split {(now.Split is { } sp ? $"{sp.First.Value} then {sp.Second.Value}, fought {sp.Fought}" : "none")})");
                        break;
                    }
                }
                return true;
            }
            await KeyPress(Key.N);
        }
        for (var i = 0; i < 2 && interaction.Mode != InteractionMode.None; i++)
        {
            await KeyPress(Key.Escape);
        }
        return false;
    }

    // Rules 1.1 (U146): what Set Mine did ("... sent; drawn N of N" once one went through and the battlefield redrew).
    private string _setMine = "";
    private int _minedHeld = -1;
    private int _minedDrawn = -2;

    private async Task<bool> SetMineStep(BoardView board, Rules.Core.State.ModelId active)
    {
        var interaction = board.Interaction;
        var words = Interaction.Words(InteractionMode.SetMine);
        if (_setMine.EndsWith("; mined", StringComparison.Ordinal) || !interaction.Available.Contains(InteractionMode.SetMine) || !await Going(active)
            || ((Main)_main).ServerState is not { } state)
        {
            return false;
        }
        var seat = state.FindModel(active)!.Seat;
        if (Previews.ActionOpen(state, seat, active, PreviewKind.SetMine) is not null && board.Scene is { } scene && scene.Find(active) is { } me)
        {
            // Touch the nearest piece up to 8" by 8": the point beside it, the base's edge just inside the 0.1" contact.
            foreach (var piece in scene.Terrain.Where(t => !t.Trench && !t.Smoke && !scene.MinedPieces.Contains(t.Id) && t.Area.Width <= 8 && t.Area.Depth <= 8)
                .OrderBy(t => Math.Pow(Math.Clamp(me.X, t.Area.X0, t.Area.X1) - me.X, 2) + Math.Pow(Math.Clamp(me.Y, t.Area.Y0, t.Area.Y1) - me.Y, 2)).Take(3))
            {
                var (nx, ny) = (Math.Clamp(me.X, piece.Area.X0, piece.Area.X1), Math.Clamp(me.Y, piece.Area.Y0, piece.Area.Y1));
                var (dx, dy) = (me.X - nx, me.Y - ny);
                var length = Math.Sqrt(dx * dx + dy * dy);
                if (length < 0.01 || !await Going(active))
                {
                    continue;
                }
                await KeyPress(Key.M);
                interaction.SetCursor(nx + dx / length * (me.Radius + 0.05), ny + dy / length * (me.Radius + 0.05));
                await Frames(2);
                if (interaction.Preview is { Legal: true })
                {
                    var before = Section("LAST COMMAND");
                    var events = Lines(LogText()).Count;
                    await KeyPress(Key.Space);
                    if ((await AnswerAfter(before, events)).StartsWith("DONE:", StringComparison.Ordinal))
                    {
                        Mark("abilities-set-mine-moved", $"{active.Value} to touch {piece.Id}");
                        break;
                    }
                }
                for (var i = 0; i < 2 && interaction.Mode != InteractionMode.None; i++)
                {
                    await KeyPress(Key.Escape);
                }
            }
        }
        if (!await Going(active) || ((Main)_main).ServerState is not { } now || Previews.ActionOpen(now, seat, active, PreviewKind.SetMine) is not null)
        {
            return false;
        }
        board.PressBar(words);
        await Frames(3);
        if (interaction.Mode != InteractionMode.SetMine)
        {
            _setMine = $"{active.Value}: \"{words}\" did not start Set Mine";
            return false;
        }
        interaction.SetTarget(active);
        await Frames(2);
        var beforeSend = Section("LAST COMMAND");
        var eventsBefore = Lines(LogText()).Count;
        // The scene's list, not state.Mined: an ImmutableArray would make the client reference System.Collections.Immutable.
        var mined = board.Scene?.MinedPieces.Count ?? 0;
        board.PressBar(words);
        var answer = await AnswerAfter(beforeSend, eventsBefore);
        if (!answer.StartsWith("DONE:", StringComparison.Ordinal))
        {
            _setMine = $"{active.Value}: not taken: {answer}";
            return false;
        }
        // The roll is made on the next event; a Success adds the piece. Wait for the battlefield to show what the server holds.
        // The scene is rebuilt from the server's state on each update; the roll's result comes a moment after the answer.
        await Until(() => ((Main)_main).ServerState is { InProgress: null, Pending: null } && board.Scene is { } shown && board.MinedDrawn == shown.MinedPieces.Count && !board.Gliding ? "ok" : null, 10, "set-mine-drawn");
        var held = board.Scene?.MinedPieces.Count ?? 0;
        (_minedHeld, _minedDrawn) = (held, board.MinedDrawn);
        _setMine = $"{active.Value} sent; scene holds {held} MINED (was {mined}), drawn {board.MinedDrawn}";
        if (held > mined)
        {
            _setMine += "; mined";
        }
        return true;
    }

    // Raining Blood from the action bar: enemies picked one by one (one that makes the preview refuse is dropped again,
    // at most 3), then the bar's own Confirm. Burning Inferno: the Combat menu's dearest open entry, then N through the
    // targets until the preview accepts, Space. Each once a run, recorded for the optional checks.
    private static readonly string[] FiendOrderWords = ["to Shoot", "to Move", "to Fight", "Sacrifice the Chain Fiend"];

    private async Task<bool> CourtSpells(BoardView board, Rules.Core.State.MatchState state, Rules.Core.State.ModelId active)
    {
        var interaction = board.Interaction;
        // Rules 1.1 (U153): Slavemaster through its bar button, once in a while (its order is the decision bar's).
        if (_courtSpells.GetValueOrDefault("slave", "").Split(';').Length < 4 && board.BarLabels.FirstOrDefault(l => l.StartsWith("Command ", StringComparison.Ordinal)) is { } slave
            && await Going(active))
        {
            var before = Section("LAST COMMAND");
            var events = Lines(LogText()).Count;
            board.PressBar(slave);
            var answer = await AnswerAfter(before, events);
            _courtSpells["slave"] = $"{_courtSpells.GetValueOrDefault("slave", "")}{active.Value} \"{slave}\": {(answer.StartsWith("DONE:", StringComparison.Ordinal) ? "sent" : answer)};";
            if (answer.StartsWith("DONE:", StringComparison.Ordinal))
            {
                return true;
            }
        }
        var rain = Interaction.Words(InteractionMode.RainingBlood);
        if (!_courtSpells.GetValueOrDefault("rain", "").EndsWith("; sent", StringComparison.Ordinal) && board.BarLabels.Contains(rain) && board.Scene is { } scene && await Going(active))
        {
            board.PressBar(rain);
            await Frames(3);
            if (interaction.Mode == InteractionMode.RainingBlood)
            {
                foreach (var enemy in scene.Models.Where(m => !m.Yours && m.Status != Rules.Core.State.ModelStatus.OutOfAction))
                {
                    interaction.SetTarget(enemy.Id);
                    await Frames(1);
                    if (interaction.Preview is not { Legal: true })
                    {
                        interaction.SetTarget(enemy.Id);
                        await Frames(1);
                    }
                    if (interaction.RainTargets.Count == 3)
                    {
                        break;
                    }
                }
                var picked = string.Join(",", interaction.RainTargets.Select(t => t.Value));
                if (interaction.Preview is { Legal: true } && interaction.RainTargets.Count > 0 && board.BarLabels.Contains(rain))
                {
                    var before = Section("LAST COMMAND");
                    var events = Lines(LogText()).Count;
                    board.PressBar(rain);
                    var sent = (await AnswerAfter(before, events)).StartsWith("DONE:", StringComparison.Ordinal);
                    _courtSpells["rain"] = $"{active.Value} picked {picked} through the bar{(sent ? "; sent" : "; not taken")}";
                    if (sent)
                    {
                        return true;
                    }
                }
                else
                {
                    _courtSpells["rain"] = $"{active.Value}: no legal pick ({picked})";
                }
                for (var i = 0; i < 2 && interaction.Mode != InteractionMode.None; i++)
                {
                    await KeyPress(Key.Escape);
                }
            }
        }
        if (!_courtSpells.GetValueOrDefault("inferno", "").EndsWith("; sent", StringComparison.Ordinal) && state.Setup!.ProfileOf(active) is { BurningInferno: true }
            && interaction.Available.Contains(InteractionMode.Combat) && await Going(active))
        {
            await KeyPress(Key.C);
            await Frames(2);
            var entry = interaction.CombatEntries().Where(e => e.Mode == InteractionMode.Shoot && Rules.Core.State.ModelProfile.InfernoCost(e.Weapon) > 0 && e.Enabled).OrderByDescending(e => e.Weapon).FirstOrDefault();
            if (entry is null)
            {
                await KeyPress(Key.Escape);
                // No chance yet (too few SIN MARKERS now close the entries): noted, not a result, so the
                // optional check stays NOT TESTED unless an attempt is made later.
                Mark("abilities-court-inferno-no-chance", $"{active.Value}: no Burning Inferno entry open");
                return false;
            }
            board.PickCombat(InteractionMode.Shoot, weapon: entry.Weapon);
            await Frames(2);
            var count = interaction.Targets().Count;
            for (var i = 0; i < count && interaction.Preview is not { Legal: true }; i++)
            {
                await KeyPress(Key.N);
            }
            if (interaction.Preview is { Legal: true })
            {
                var before = Section("LAST COMMAND");
                var events = Lines(LogText()).Count;
                await KeyPress(Key.Space);
                var sent = (await AnswerAfter(before, events)).StartsWith("DONE:", StringComparison.Ordinal);
                var answer = Section("LAST COMMAND");
                _courtSpells["inferno"] = $"{active.Value} \"{entry.Label}\" from the Combat menu{(sent ? "; sent" : $"; not taken: {answer}")}";
                if (sent)
                {
                    return true;
                }
            }
            else
            {
                Mark("abilities-court-inferno-no-chance", $"{active.Value} \"{entry.Label}\": no target the preview accepts");
            }
            for (var i = 0; i < 3 && interaction.Mode != InteractionMode.None; i++)
            {
                await KeyPress(Key.Escape);
            }
        }
        return false;
    }

    // X, C (with 2) or S, then N through the targets until the preview looks legal; Space sends it.
    private async Task<bool> SendFirstLegalAttack(BoardView board, Key action)
    {
        var interaction = board.Interaction;
        if (((Main)_main).ServerState is not { Pending: null, InProgress: null })
        {
            return false;
        }
        await ActionKey(action);
        var count = interaction.Targets().Count;
        for (var i = 0; i < count && interaction.Preview is not { Legal: true }; i++)
        {
            await KeyPress(Key.N);
        }
        if (interaction.Preview is not { Legal: true })
        {
            for (var i = 0; i < 2 && interaction.Mode != InteractionMode.None; i++)
            {
                await KeyPress(Key.Escape);
            }
            return false;
        }
        var before = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        await KeyPress(Key.Space);
        return (await AnswerAfter(before, events)).StartsWith("DONE:", StringComparison.Ordinal);
    }

    // C, 7 (the first BLAST weapon), the point on that enemy; Space when the preview looks legal.
    private async Task<bool> BlastAtSend(BoardView board, ModelShape enemy)
    {
        var interaction = board.Interaction;
        await KeyPress(Key.C);
        await Frames(2);
        var entry = interaction.CombatEntries().FirstOrDefault(e => e.Mode == InteractionMode.Blast && e.Enabled && e.Key.Length > 0);
        if (entry is null)
        {
            await KeyPress(Key.Escape);
            return false;
        }
        await KeyPress(Key.Key0 + (entry.Key[0] - '0'));
        interaction.SetCursor(enemy.X, enemy.Y);
        await Frames(2);
        if (interaction.Preview is not { Legal: true })
        {
            for (var i = 0; i < 3 && interaction.Mode != InteractionMode.None; i++)
            {
                await KeyPress(Key.Escape);
            }
            return false;
        }
        var before = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        await KeyPress(Key.Space);
        return (await AnswerAfter(before, events)).StartsWith("DONE:", StringComparison.Ordinal);
    }

    // A decision of the seat shown: recorded with its buttons, then answered. A Talisman is used and kept in turn; a
    // scatter point is a click anywhere in reach (its circle's centre); Blood Markers are spent when offered.
    private async Task<bool> AnswerDecision(BoardView board, Rules.Core.State.DecisionKind kind, string label)
    {
        // The decision card's buttons, else the same choices in the Menu.
        var main = (Main)_main;
        var buttons = Controls<Button>().Where(b => b.HasMeta("decision") && b.IsVisibleInTree() && !b.IsQueuedForDeletion()).ToList();
        if (buttons.Count == 0)
        {
            buttons = [.. main.MenuChoices.Where(b => b.HasMeta("hint") && b.Visible)];
        }
        if (!_decisionsMet.TryGetValue(kind, out var met))
        {
            _decisionsMet[kind] = met = [];
        }
        var before = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        if (kind == Rules.Core.State.DecisionKind.ChooseScatterPoint)
        {
            if (board.Interaction.ScatterCircle() is not { } circle || board.ScreenOf(circle.Centre.X, circle.Centre.Y, 0) is not { } at)
            {
                return false;
            }
            met.Add($"{label}: clicked the scatter circle's centre");
            await ClickAt(board.GlobalPosition + at);
            return (await AnswerAfter(before, events)) != before;
        }
        // A Talisman: used, then kept, in turn.
        var talismanWord = kind == Rules.Core.State.DecisionKind.UseTalisman && _talismanAnswers++ % 2 == 1 ? "Keep" : "Use";
        Button? choice = kind switch
        {
            Rules.Core.State.DecisionKind.UseTalisman => buttons.FirstOrDefault(b => b.Text.StartsWith(talismanWord, StringComparison.Ordinal)),
            Rules.Core.State.DecisionKind.SpendMarkersOnSuccessRoll or Rules.Core.State.DecisionKind.SpendMarkersOnInjuryRoll => buttons.LastOrDefault(),
            // Rules 1.1 (U150, U151): take the most Sin off; cast the spell offered.
            Rules.Core.State.DecisionKind.Perversion => buttons.LastOrDefault(),
            Rules.Core.State.DecisionKind.CastSpell => buttons.FirstOrDefault(b => b.Text.StartsWith("Cast ", StringComparison.Ordinal)),
            // Rules 1.1 (U152, U153): the most Sin on the Serpent Moon; a Chain Fiend's orders in turn.
            Rules.Core.State.DecisionKind.SerpentMoon => buttons.LastOrDefault(),
            Rules.Core.State.DecisionKind.FiendOrder => buttons.FirstOrDefault(b => b.Text.EndsWith(FiendOrderWords[_fiendOrders++ % FiendOrderWords.Length], StringComparison.Ordinal)),
            _ => buttons.FirstOrDefault(),
        };
        if (choice is null)
        {
            return false;
        }
        met.Add($"{label}: [{string.Join(" / ", buttons.Select(b => b.Text))}] chose \"{choice.Text}\"");
        // A choice offered only in the Menu (the Talisman and Blood Marker decisions) needs the Menu open.
        if (((Main)_main).InClosedMenu(choice))
        {
            await ClickButton(((Main)_main).MenuButton);
            await Frames(3);
        }
        await ClickButton(choice);
        var answered = (await AnswerAfter(before, events)) != before || Lines(LogText()).Count > events;
        if (!answered)
        {
            Mark("decision-unanswered", $"{label} {kind} \"{choice.Text}\" in the {(choice.HasMeta("decision") ? "card" : "Menu")}: {Section("LAST COMMAND")}");
        }
        return answered;
    }

    private void AbilityChecks(List<string> ended)
    {
        Check("abilities-rosters-play-to-the-end", ended.Count == 3 && ended.All(e => e.Length > 0), string.Join(" | ", ended));
        // Animation stage A4: these rosters throw grenades and fire BLAST guns.
        if (Controls<BoardView>().FirstOrDefault() is { } fxBoard)
        {
            BlastSequenceCheck(fxBoard);
        }
        var keys = AbilityKeys.Select(k => (k.Mode, k.Key, Result: _abilityKeyResults.TryGetValue(k.Mode, out var r) ? r : "never offered")).ToList();
        Check("abilities-action-keys", keys.All(k => k.Result == ""), string.Join("; ", keys.Select(k => $"{k.Key} {k.Mode}: {(k.Result == "" ? "ok" : k.Result)}")));
        // A Treat needs a friend with a BLOOD MARKER or Down within 1": when the dice gave none, Treat is NOT TESTED, not
        // failed (abilities-treat).
        var treatUnseen = _abilityPreviewResults.GetValueOrDefault(InteractionMode.Treat)?.StartsWith("no legal target yet", StringComparison.Ordinal) == true;
        OptionalCheck("abilities-treat", treatUnseen ? "" : "seen", _abilitiesSent.Contains(InteractionMode.Treat), treatUnseen ? "" : "a Treat was previewed and sent");
        // Laying on of Hands the same: it needs the model or a friend within 6" with a BLOOD MARKER (abilities-lay-hands).
        var handsUnseen = _abilityPreviewResults.GetValueOrDefault(InteractionMode.LayHands)?.StartsWith("no legal target yet", StringComparison.Ordinal) == true;
        OptionalCheck("abilities-lay-hands", handsUnseen ? "" : "seen", _abilitiesSent.Contains(InteractionMode.LayHands), handsUnseen ? "" : "a Laying on of Hands was previewed and sent");
        bool Unseen(InteractionMode mode) => (treatUnseen && mode == InteractionMode.Treat) || (handsUnseen && mode == InteractionMode.LayHands);
        var previews = AbilityKeys.Where(k => !Unseen(k.Mode)).Select(k => (k.Mode, k.Key, Result: _abilityPreviewResults.TryGetValue(k.Mode, out var r) ? r : "never offered")).ToList();
        Check("abilities-action-previews", previews.All(p => p.Result == ""), string.Join("; ", previews.Select(p => $"{p.Key} {p.Mode}: {(p.Result == "" ? "its words and Confirm button" : p.Result)}")));
        // Key 8 (a second ranged weapon with BLAST) cannot come up: no legal roster in the shipped lists has one (the probe of
        // 2026-11-02 tried every 1-handed BLAST gun); PointBlastTests cover it. Key 9 (a grenade at a point) is gone since rules
        // 1.1: grenades with BLAST cannot target a point (U105).
        var combat = new[] { "4", "5", "6", "7", "0" }.Select(n => (Key: n, Found: _combatKeyResults.Where(r => r.Key.StartsWith(n + " ", StringComparison.Ordinal)).ToList())).ToList();
        Check("abilities-combat-keys", combat.All(c => c.Found.Count > 0 && c.Found.All(f => f.Value == "")),
            string.Join("; ", combat.Select(c => c.Found.Count == 0 ? $"{c.Key}: never offered" : string.Join(", ", c.Found.Select(f => $"{f.Key}: {(f.Value == "" ? "ok" : f.Value)}")))));
        // Each ACTION sent: its declaration and its roll (or the detonation's Injury Rolls) in the log, every roll with its
        // dice drawn and its breakdown.
        var lines = _abilityAll;
        var narration = new List<string>();
        foreach (var key in AbilityKeys.Where(k => _abilitiesSent.Contains(k.Mode)))
        {
            var at = lines.FindIndex(l => l.Text.Contains(key.Declared, StringComparison.Ordinal));
            var roll = at < 0 ? null : lines.Skip(at + 1).FirstOrDefault(l => l.Faces is { Count: > 0 });
            narration.Add(at < 0 ? $"{key.Mode}: no \"{key.Declared}\" row" : roll is null ? $"{key.Mode}: no roll after it"
                : roll.Why is null && roll.Faces!.Count != 2 ? $"{key.Mode}: roll \"{roll.Text.Trim()}\" has no breakdown" : "");
        }
        var missing = AbilityKeys.Where(k => !_abilitiesSent.Contains(k.Mode) && !Unseen(k.Mode)).Select(k => k.Mode.ToString()).ToList();
        Check("abilities-actions-narrated", missing.Count == 0 && narration.All(n => n == ""),
            (missing.Count > 0 ? $"never sent: {string.Join(", ", missing)}; " : "") + string.Join("; ", narration.Select((n, i) => n == "" ? $"{AbilityKeys.Where(k => _abilitiesSent.Contains(k.Mode)).ElementAt(i).Mode} ok" : n)));
        // Decisions: what was met, and what followed.
        string Met(Rules.Core.State.DecisionKind kind) => _decisionsMet.TryGetValue(kind, out var m) && m.Count > 0 ? $"{m.Count}: {string.Join(" | ", m.Take(3))}" : "";
        var used = lines.Count(l => l.Text.Contains("uses a Talisman", StringComparison.Ordinal));
        var kept = _decisionsMet.TryGetValue(Rules.Core.State.DecisionKind.UseTalisman, out var talismans) ? talismans.Count(t => t.Contains("chose \"Keep", StringComparison.Ordinal)) : 0;
        var riskyEnds = lines.Count(l => l.Text.Contains("ends its activation (RiskyFailure)", StringComparison.Ordinal));
        OptionalCheck("abilities-decision-talisman", Met(Rules.Core.State.DecisionKind.UseTalisman), used > 0 && kept > 0 && riskyEnds > 0,
            $"{Met(Rules.Core.State.DecisionKind.UseTalisman)}; {used} \"uses a Talisman\" rows; {riskyEnds} activations ended by a failed Risky roll");
        var spent = lines.Count(l => l.Text.Contains(" spends ", StringComparison.Ordinal));
        OptionalCheck("abilities-decision-markers-success-roll", Met(Rules.Core.State.DecisionKind.SpendMarkersOnSuccessRoll), spent > 0, $"{Met(Rules.Core.State.DecisionKind.SpendMarkersOnSuccessRoll)}; {spent} spend rows");
        OptionalCheck("abilities-decision-markers-injury-roll", Met(Rules.Core.State.DecisionKind.SpendMarkersOnInjuryRoll), spent > 0, $"{Met(Rules.Core.State.DecisionKind.SpendMarkersOnInjuryRoll)}; {spent} spend rows");
        OptionalCheck("abilities-decision-morale", Met(Rules.Core.State.DecisionKind.FailedMorale), lines.Any(l => l.Text.Contains("Shaken", StringComparison.Ordinal) || l.Text.Contains("flee", StringComparison.OrdinalIgnoreCase)),
            Met(Rules.Core.State.DecisionKind.FailedMorale));
        // Rules 1.1 (U150, U151): the Court's choices and spells, through the window's buttons.
        OptionalCheck("abilities-decision-perversion", Met(Rules.Core.State.DecisionKind.Perversion),
            lines.Any(l => l.Text.Contains("Perversion of God's Law:", StringComparison.Ordinal)), Met(Rules.Core.State.DecisionKind.Perversion));
        OptionalCheck("abilities-decision-spell", Met(Rules.Core.State.DecisionKind.CastSpell),
            lines.Any(l => l.Text.Contains("casts Black Heart", StringComparison.Ordinal) || l.Text.Contains("casts Blood Magic", StringComparison.Ordinal)), Met(Rules.Core.State.DecisionKind.CastSpell));
        OptionalCheck("abilities-court-raining-blood", _courtSpells.GetValueOrDefault("rain", ""),
            _courtSpells.GetValueOrDefault("rain", "").EndsWith("; sent", StringComparison.Ordinal) && lines.Any(l => l.Text.Contains("Raining Blood: 1 BLOOD MARKER on", StringComparison.Ordinal)),
            _courtSpells.GetValueOrDefault("rain", ""));
        // Rules 1.1 (U149): the Temporal Assassin's two decision bars, answered in the window: a second target named with
        // the charge, then where it reappears after its first Fight.
        OptionalCheck("abilities-decision-split", Met(Rules.Core.State.DecisionKind.SplitTarget),
            lines.Any(l => l.Text.Contains("will split through time", StringComparison.Ordinal) || l.Text.Contains("does not split through time", StringComparison.Ordinal)),
            Met(Rules.Core.State.DecisionKind.SplitTarget));
        OptionalCheck("abilities-decision-split-place", Met(Rules.Core.State.DecisionKind.SplitPlace),
            lines.Any(l => l.Text.Contains("splits through time to", StringComparison.Ordinal)), Met(Rules.Core.State.DecisionKind.SplitPlace));
        // Rules 1.1 (U146): a piece the server holds MINED is drawn so; NOT TESTED when no Set Mine succeeded (dice).
        OptionalCheck("abilities-mined-drawn", _setMine.Contains("; mined", StringComparison.Ordinal) || !_setMine.Contains("; sent", StringComparison.Ordinal) ? _setMine : "",
            _setMine.EndsWith("; mined", StringComparison.Ordinal) && _minedHeld > 0 && _minedHeld == _minedDrawn,
            _setMine);
        OptionalCheck("abilities-court-inferno", _courtSpells.GetValueOrDefault("inferno", ""),
            _courtSpells.GetValueOrDefault("inferno", "").EndsWith("; sent", StringComparison.Ordinal) && lines.Any(l => l.Text.Contains("casts Burning Inferno", StringComparison.Ordinal)),
            _courtSpells.GetValueOrDefault("inferno", ""));
        // Rules 1.1 (U152, U153).
        OptionalCheck("abilities-decision-serpent-moon", Met(Rules.Core.State.DecisionKind.SerpentMoon),
            lines.Any(l => l.Text.Contains("casts Blessing of the Serpent Moon", StringComparison.Ordinal)), Met(Rules.Core.State.DecisionKind.SerpentMoon));
        var slaved = _courtSpells.GetValueOrDefault("slave", "");
        OptionalCheck("abilities-court-slavemaster", slaved, slaved.Contains(": sent;", StringComparison.Ordinal) && lines.Any(l => l.Text.Contains("Slavemaster: ", StringComparison.Ordinal))
            && lines.Any(l => l.Text.Contains(" is ordered to ", StringComparison.Ordinal) || l.Text.Contains(" is sacrificed", StringComparison.Ordinal)), $"{slaved} {Met(Rules.Core.State.DecisionKind.FiendOrder)}");
        OptionalCheck("abilities-decision-scatter", Met(Rules.Core.State.DecisionKind.ChooseScatterPoint), lines.Any(l => l.Text.Contains("scatters", StringComparison.Ordinal)),
            Met(Rules.Core.State.DecisionKind.ChooseScatterPoint));
    }

    // A check that only the dice can bring about: NOT TESTED when it never came up, else PASS or FAIL.
    private void OptionalCheck(string id, string met, bool pass, string detail)
    {
        if (met.Length == 0)
        {
            Mark($"{id}-not-tested", "the dice never brought it about in these matches");
            Write($"CHECK {id} NOT-TESTED the dice never brought it about in these matches");
            return;
        }
        Check(id, pass, detail);
    }

    // Mines stage M3 (hotseat-mines, Trench Warfare on "ranged-1v1-trench-warfare"): after the attacker is chosen the
    // defender's screen lays the 12 Mine Markers. The decision card says so and offers Lay only when the layout is
    // legal; a click in the shaded strip places a marker; "Fill in at random" completes a legal layout; "Lay the mines"
    // sends it once; the server's MinesLaid is in the log and the board draws 12 markers, marked dud only for the defender.
    private async Task HotSeatMines()
    {
        await ChooseOption(Option("ranged"), _scenario, "mines-choose-scenario");
        await Press(ButtonNamed(HotSeatButton), Key.Enter, "mines-start-enter");
        var line = await Until(() => Label("HOT-SEAT:")?.Text, 300, "mines-hotseat");
        Check("mines-hotseat-started", line is not null, (line ?? "the hot-seat match screen did not appear").Replace('\n', '|'));
        if (line is null)
        {
            return;
        }
        await Until(() => Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) ? "ok" : null, 20, "mines-connected");
        await Frames(5);
        if (Dialog<AcceptDialog>() is not null)
        {
            await KeyPress(Key.Escape);
        }
        BoardView? board = null;
        var deadline = Time.GetTicksMsec() + 120_000;
        while (Time.GetTicksMsec() < deadline)
        {
            await Frames(3);
            board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
            if (board?.Interaction.Mines is not null)
            {
                break;
            }
            // The choices before the mines (who attacks, then the deployment order) on the decision card, by mouse.
            if (Controls<Button>().FirstOrDefault(b => b.HasMeta("decision") && b.IsVisibleInTree() && !b.IsQueuedForDeletion() && !b.Disabled) is { } hint)
            {
                var events = Lines(LogText()).Count;
                Mark("hint", $"{HotControlled()}: {hint.Text}");
                await ClickAt(hint.GetGlobalRect().GetCenter());
                await Until(() => Lines(LogText()).Count > events || board?.Interaction.Mines is not null ? "answered" : null, 20, "mines-answer");
            }
        }
        if (board?.Interaction.Mines is not { } laying)
        {
            Check("mines-card", false, $"the Mine Markers were never asked for; log: {string.Join(" | ", Lines(LogText()).TakeLast(4))}");
            return;
        }
        var defender = HotControlled();
        await Frames(5);
        var card = Controls<Godot.Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text.StartsWith("YOUR CHOICE: lay 12 Mine Markers", StringComparison.Ordinal));
        var lay = Controls<Button>().FirstOrDefault(b => b.Name == "MineLay" && b.IsVisibleInTree());
        Check("mines-card", card is not null && lay is { Disabled: true } && ButtonNamed("Fill in at random") is not null && board.Scene?.MineArea is not null,
            $"title {card?.Text}; Lay {(lay is null ? "missing" : lay.Disabled ? "disabled" : "enabled")}; area {board.Scene?.MineArea}; seat {defender}");
        // One click in the strip places a marker (the rules' own check decides where one may go).
        await MouseOn(board);
        var area = board.Scene!.MineArea!.Value;
        var field = laying.State.Setup!.Scenario!.Battlefield;
        Vector2? Screen(TablePoint p) =>
            board.ScreenOf(p.X, p.Y, 0) is { } local && Clickable(board, local) && !(board.BarRect is { } bar && bar.Grow(8).HasPoint(local))
            && Rules.Core.Geometry.Mines.Problem(field, laying.AreaRect, Previews.PointAt(p.X, p.Y), []) is null
                ? board.GetGlobalTransformWithCanvas() * local : null;
        var spot = Enumerable.Range(0, 5).SelectMany(i => Enumerable.Range(0, 9).Select(j => new TablePoint(Math.Round(area.X0 + (area.X1 - area.X0) * (i + 0.5) / 5, 1), Math.Round(area.Y0 + (area.Y1 - area.Y0) * (j + 0.5) / 9, 1))))
            .Select(Screen).FirstOrDefault(p => p is not null);
        if (spot is { } at)
        {
            await ClickAt(at);
            await Frames(3);
        }
        Check("mines-click-places", laying.Placed.Count == 1 && board.LayingDrawn == 1 && Label("Mine Markers 1 of 12") is not null,
            $"clicked at {spot}; placed {laying.Placed.Count}, drawn {board.LayingDrawn}; note: {laying.Note}; click: {board.LastClick}");
        await Press(ButtonNamed("Fill in at random"), Key.Enter, "mines-fill");
        await Frames(5);
        lay = Controls<Button>().FirstOrDefault(b => b.Name == "MineLay" && b.IsVisibleInTree() && !b.IsQueuedForDeletion());
        Check("mines-filled", laying.Ready && board.LayingDrawn == 12 && lay is { Disabled: false },
            $"placed {laying.Placed.Count}, duds {laying.DudCount}, drawn {board.LayingDrawn}, Lay {(lay is null ? "missing" : lay.Disabled ? "disabled" : "enabled")}; {laying.Note}");
        var before = Lines(LogText()).Count;
        await Press(lay, Key.Enter, "mines-lay");
        var laid = await Until(() => Lines(LogText()).Skip(before).FirstOrDefault(l => l.Contains(" sets up 12 Mine Markers", StringComparison.Ordinal)), 20, "mines-laid");
        await Until(() => Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { Scene.Mines.Count: 12, MinesDrawn: 12 } ? "ok" : null, 10, "mines-drawn");
        await Frames(5);
        var shown = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        var scene = shown?.Scene;
        var seat = HotControlled();
        var duds = scene?.Mines.Count(m => m.Known == MineKnown.Dud) ?? -1;
        var unknown = scene?.Mines.Count(m => m.Known == MineKnown.Unknown) ?? -1;
        // The defender's screen knows the 4 duds; the attacker's (the hot-seat window may already show it) knows none.
        var secretOk = seat == defender ? duds == 4 && unknown == 0 : duds == 0 && unknown == 12;
        Check("mines-laid", laid is not null && shown is { MinesDrawn: 12 } && scene?.MineArea is null && shown.Interaction.Mines is null && secretOk,
            $"log: {laid}; drawn {shown?.MinesDrawn}; seat shown {seat} (defender {defender}): {duds} duds, {unknown} unknown");
    }

    private string HotControlled()
    {
        var text = Label("HOT-SEAT:")?.Text ?? "";
        var at = text.IndexOf("you control ", StringComparison.Ordinal);
        return at < 0 ? "" : text[(at + 12)..].Split(" [")[0];
    }

    // L on the battlefield, then 2" steps in a widening square until the preview looks legal; Space sends it.
    // Battlefield UI, stage K5: Shoot (also Charge and Fight) draws exactly one line, from the attacker's base edge to the
    // chosen target's base edge, in the colour the preview implies (clear, in cover, refused); no sight-ray lines.
    private void TargetLineCheck(BoardView board, Preview? shot)
    {
        var interaction = board.Interaction;
        var state = interaction.PreviewState;
        if (shot is null || shot.Target is not { } target || state.FindModel(shot.Model)?.Position is not { } a || state.FindModel(target)?.Position is not { } t)
        {
            Check("board-target-line", false, $"no shoot preview with a target: {shot?.Headline}");
            return;
        }
        var tone = !shot.Legal ? TargetTone.Refused : shot.Facts.Any(f => f.StartsWith("Target in cover (", StringComparison.Ordinal)) ? TargetTone.Cover : TargetTone.Clear;
        var drawn = board.TargetLineDrawn;
        var (ac, tc) = (TablePoint.Of(a), TablePoint.Of(t));
        double Dist(TablePoint p, TablePoint q) => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));
        var apart = Dist(ac, tc);
        var ra = board.Scene?.Find(shot.Model)?.Radius ?? 0;
        var rt = board.Scene?.Find(target)?.Radius ?? 0;
        var ends = drawn is { } d && (apart <= ra + rt + 1e-6
            ? Near(d.Line.From, ac.X, ac.Y, 0.01) && Near(d.Line.To, tc.X, tc.Y, 0.01)
            : Math.Abs(Dist(d.Line.From, ac) - ra) < 0.02 && Math.Abs(Dist(d.Line.To, tc) - rt) < 0.02 && Math.Abs(Dist(d.Line.From, tc) - (apart - ra)) < 0.02);
        // Long-range indicator (2026-10-30): the line is long range, with its LONG RANGE tag, exactly when the panel says so.
        var longRange = shot.Legal && shot.Facts.Any(f => f.StartsWith("Long range", StringComparison.Ordinal));
        Check("board-target-line", board.TargetLinesDrawn == 1 && drawn is { } line && line.Line.Attacker == shot.Model && line.Line.Target == target && ends
            && line.Line.Tone == tone && line.Colour == board.ToneColour(tone) && line.Line.LongRange == longRange && board.LongRangeTagDrawn == longRange,
            $"{board.TargetLinesDrawn} line(s); {drawn?.Line} colour {drawn?.Colour}, tag {board.LongRangeTagDrawn}; wanted {shot.Model.Value} -> {target.Value} ({tone}, long range {longRange}), base edges {ra}\" and {rt}\" of {apart:0.00}\" apart");
    }

    private bool _deployChecked;

    // Battlefield UI, stage K4 (hot-seat window, on a deployment turn of its own). Nothing was pressed: the battlefield is
    // already placing (no "Place a model" button), the bar has a chip per model to place and the HUD says where. Pointed
    // at a spot outside the zone, the ghost is red and the rules' own reason is beside it; a click there sends nothing.
    // Then one click on a legal spot sends the placement once, and the server's events put the model there.
    private async Task<bool> DeployDirectChecks(BoardView board)
    {
        var interaction = board.Interaction;
        var main = (Main)_main;
        await Until(() => interaction.Mode == InteractionMode.Place && interaction.Pending is null ? "ok" : null, 5, "auto-place");
        if (main.ServerState is not { } state || interaction.Actor is not { } actor || state.FindModel(actor) is not { } placing
            || state.Setup?.Scenario is not { } scenario || state.SeatFor(placing.Seat).ZoneId is not { } zoneId || scenario.Battlefield.Zone(zoneId) is not { } zone)
        {
            Check("deploy-direct", false, $"not placing by itself: mode {interaction.Mode}, actor {interaction.Actor}, bar {string.Join(" / ", board.BarLabels)}");
            return false;
        }
        var seat = placing.Seat;
        var undeployed = interaction.ToPlace.Select(m => m.Value).ToList();
        await Frames(3);
        var bar = board.BarLabels;
        var chips = bar.Select(l => l.TrimStart('▶', ' ')).Where(l => undeployed.Any(u => l == u || l.StartsWith(u + " ", StringComparison.Ordinal))).ToList();
        var ready = interaction.Mode == InteractionMode.Place && !bar.Contains("Place a model") && chips.Count == undeployed.Count
            && interaction.Prompt is { } prompt && main.HudText.Contains(prompt, StringComparison.Ordinal) && prompt.Contains($"ZONE {Words.SeatLetter(seat)}", StringComparison.Ordinal);
        var readyText = $"mode {interaction.Mode}; bar {string.Join(" / ", bar)}; to place {string.Join(",", undeployed)}; HUD: {main.HudText}";
        await MouseOn(board);
        var area = new Rect2(new Vector2(0, board.TopInset + 8), board.Size - new Vector2(0, board.TopInset + 16));
        Vector2? Screen(double x, double y)
        {
            if (board.ScreenOf(x, y, 0) is not { } p || !area.HasPoint(p) || board.BarRect is { } b && b.Grow(8).HasPoint(p) || !Clickable(board, p))
            {
                return null;
            }
            return board.GetGlobalTransformWithCanvas() * p;
        }
        var bounds = TableRect.Of(zone.Area.Bounds);
        var width = TableRect.Inches(scenario.Battlefield.Width);
        var depth = TableRect.Inches(scenario.Battlefield.Height);
        // A spot outside the zone the rules refuse (the table's middle row, else the far side), on screen.
        var outsides = Enumerable.Range(0, 9).Select(i => new TablePoint(width * (i + 0.5) / 9, depth / 2))
            .Concat(Enumerable.Range(0, 9).Select(i => new TablePoint(bounds.X0 < width / 2 ? width - 2 : 2, depth * (i + 0.5) / 9)))
            .Where(p => !Previews.Place(state, seat, actor, Previews.PointAt(p.X, p.Y)).Legal && Screen(p.X, p.Y) is not null).ToList();
        var events = Lines(LogText()).Count;
        var sent = interaction.SentCount;
        var lastCommand = Section("LAST COMMAND");
        var refusedOk = false;
        var refusedText = "no refused spot on screen";
        // Pointing at a refused spot can make the unit card taller (it shows the refusal): the spot used is one still
        // clear of every box once pointed at (run of the N5 hot-seat check: the card grew over (2", 18")).
        TablePoint outside = default;
        Vector2? clear = null;
        foreach (var spot in outsides)
        {
            if (Screen(spot.X, spot.Y) is not { } candidate)
            {
                continue;
            }
            await Until(() =>
            {
                if (interaction.Preview is { Legal: false } && board.PlaceReason is not null && Near(interaction.Cursor, spot.X, spot.Y, 0.6))
                {
                    return "ok";
                }
                Input.ParseInputEvent(new InputEventMouseMotion { Position = candidate, GlobalPosition = candidate });
                return null;
            }, 3, "pointing-refused");
            await Frames(3);
            if (Screen(spot.X, spot.Y) is { } still && still.IsEqualApprox(candidate))
            {
                outside = spot;
                clear = candidate;
                break;
            }
        }
        if (clear is { } bad)
        {
            var at = interaction.Cursor;
            var rules = Previews.Place(state, seat, interaction.Actor ?? actor, Previews.PointAt(at.X, at.Y));
            var reasonRect = board.PlaceReasonRect;
            var ghostScreen = board.GhostAt is { } g ? board.GetGlobalTransformWithCanvas() * (board.ScreenOf(g.X, g.Y, 0) ?? Vector2.Zero) : (Vector2?)null;
            var beside = reasonRect is { } r && ghostScreen is { } gs && board.GetGlobalRect().Encloses(r) && r.Grow(80).HasPoint(gs);
            var under = GetViewport().GuiGetHoveredControl();
            var shownSeat = HotControlled();
            // The note is read on every frame after the click: the other seat's events can arrive then and redraw the
            // battlefield (hot-seat), which clears it again.
            string? noticeSeen = null;
            Input.ParseInputEvent(new InputEventMouseMotion { Position = bad, GlobalPosition = bad });
            await Frames(2);
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = bad, GlobalPosition = bad });
                for (var f = 0; f < 4; f++)
                {
                    await Frames(1);
                    if ((interaction.Notice ?? "").StartsWith("Not sent: ", StringComparison.Ordinal))
                    {
                        noticeSeen ??= interaction.Notice;
                    }
                }
            }
            await Frames(2);
            refusedOk = rules.Refusal is { } why && board.PlaceReason == why.Text && interaction.Preview?.Refusal?.Text == why.Text && board.GhostAt is { } ghost && Near(ghost, at.X, at.Y, 0.01) && beside
                && interaction.SentCount == sent && interaction.Pending is null && Lines(LogText()).Count == events && Section("LAST COMMAND") == lastCommand
                && (noticeSeen ?? "").StartsWith($"Not sent: {why.Text}", StringComparison.Ordinal);
            refusedText = $"pointed at {at}: reason box '{board.PlaceReason}' at {reasonRect} (ghost at {ghostScreen}); rules: {rules.Refusal?.Text}; after a click: sent {sent} -> {interaction.SentCount}, notice {noticeSeen} (now: {interaction.Notice}); the click: {board.LastClick}; controls taking clicks there: {string.Join(", ", Controls<Control>().Where(c => c.IsVisibleInTree() && c.MouseFilter != Control.MouseFilterEnum.Ignore && c.GetGlobalRect().HasPoint(bad)).Select(c => $"{Describe(c)} {c.Name}"))}; after: {Describe(GetViewport().GuiGetHoveredControl() as Control)} {(GetViewport().GuiGetHoveredControl() as Control)?.Name}; under the pointer {Describe(under as Control)}; seat shown {shownSeat} -> {HotControlled()}";
        }
        Check("deploy-refused-explained", refusedOk, refusedText);
        // A legal spot in the zone, on screen: one click sends it, once.
        var model = interaction.Actor ?? actor;
        var legal = Enumerable.Range(0, 7).SelectMany(i => Enumerable.Range(0, 7).Select(j => new TablePoint(Math.Round(bounds.X0 + (bounds.X1 - bounds.X0) * (i + 0.5) / 7, 1), Math.Round(bounds.Y0 + (bounds.Y1 - bounds.Y0) * (j + 0.5) / 7, 1))))
            .FirstOrDefault(p => Previews.Place(state, seat, model, Previews.PointAt(p.X, p.Y)).Legal && Screen(p.X, p.Y) is not null);
        var placedOk = false;
        var placedText = "no legal spot on screen";
        if (Screen(legal.X, legal.Y) is { } good)
        {
            sent = interaction.SentCount;
            events = Lines(LogText()).Count;
            await Until(() =>
            {
                if (interaction.Preview is { Legal: true } && Near(interaction.Cursor, legal.X, legal.Y, 0.6))
                {
                    return "ok";
                }
                Input.ParseInputEvent(new InputEventMouseMotion { Position = good, GlobalPosition = good });
                return null;
            }, 3, "pointing-legal");
            var expected = interaction.Preview?.Command;
            await ClickAt(good);
            var answer = await Until(() => interaction.Pending is null && interaction.Answer is { } a ? a.Kind.ToString() : null, 20, "deploy-direct-answer");
            var line = await Until(() => Lines(LogText()).Skip(events).FirstOrDefault(l => l.Contains($" sets up {model.Value}", StringComparison.Ordinal) || l.Contains(" sets up ", StringComparison.Ordinal)), 10, "deploy-direct-placed");
            await Frames(3);
            var shape = board.Scene?.Find(model);
            placedOk = ready && answer == nameof(FeedbackKind.Accepted) && interaction.SentCount == sent + 1 && line is not null && expected is Rules.Core.Commands.PlaceModel p
                && shape is not null && Near(new TablePoint(shape.X, shape.Y), TablePoint.Of(p.At).X, TablePoint.Of(p.At).Y);
            placedText = $"{readyText}; one click at {legal}: answer {answer}, sent {sent} -> {interaction.SentCount}; event {line}; {model.Value} drawn at {(shape is null ? "nowhere" : $"({shape.X}, {shape.Y})")}";
        }
        Check("deploy-direct", placedOk, placedText);
        await MouseOff(board);
        await MouseOn(board);
        return placedOk;
    }

    private async Task<bool> PlaceSomewhere(BoardView board)
    {
        var interaction = board.Interaction;
        if (!await FocusByTab(board, 80))
        {
            return false;
        }
        await MouseOff(board);
        await KeyPress(Key.L);
        Key[] turns = [Key.Right, Key.Down, Key.Left, Key.Up];
        for (var leg = 0; leg < 24 && interaction.Preview is not { Legal: true }; leg++)
        {
            for (var i = 0; i < leg / 2 + 1 && interaction.Preview is not { Legal: true }; i++)
            {
                await KeyPress(turns[leg % 4], shift: true);
            }
        }
        if (interaction.Preview is not { Legal: true })
        {
            await KeyPress(Key.Escape);
            return false;
        }
        await KeyPress(Key.Space);
        // The battlefield's own answer: it stays when the window then follows the turn to the other seat.
        var answer = await Until(() => interaction.Pending is null && interaction.Answer is { } a ? a.Kind.ToString() : null, 20, "hotseat-placed");
        return answer == nameof(FeedbackKind.Accepted);
    }

    // ---- M7.5 stage 5b: two Godot clients play one whole melee match ----
    //
    // pvp-a creates the match (Seat One) and pvp-b joins it (Seat Two); both play it to the end with the keyboard. The
    // runner hard-kills pvp-b at the start of turn 2 and starts pvp-b-rejoin in the same home folder, which rejoins from
    // the saved seat and plays on. What they press is a fixed, test-only sequence, not a game feature and not an AI: the
    // first hint shown; every placement found by stepping the cursor; and in each activation of its own, Fight, else
    // Charge (then Fight), else Shoot, else a Move towards the nearest enemy, the first target or point whose preview
    // looks legal, then the first hint again (ending the activation). The server decides everything.

    private readonly Dictionary<string, int> _pvpAnswers = [];
    private int _pvpDone;
    private bool _pvpRefusalChecked;

    // On the Play screen, Online (and Connect) before the address and code fields show. Elsewhere (the developer
    // screen) nothing to do.
    private async Task PlayOnline(bool connect, string step)
    {
        if (((Main)_main).ScreenShown != "play")
        {
            return;
        }
        await Press(ButtonNamed(Main.OnlineText), Key.Enter, $"{step}-online-enter");
        await Until(() => ((Main)_main).PlayPageShown == "online" ? "ok" : null, 5, $"{step}-online");
        if (connect)
        {
            await Press(ButtonNamed(Main.ConnectText), Key.Enter, $"{step}-connect-enter");
            await Until(() => ((Main)_main).PlayPageShown == "connect" ? "ok" : null, 5, $"{step}-connect");
        }
    }

    private async Task PvpCreate()
    {
        // The scenario is chosen on the Play page, before Online.
        await ChooseOption(Option("ranged"), _scenario, "pvp-choose-scenario");
        await PlayOnline(connect: false, "pvp-create");
        await TypeInto(Field("ws://"), _server, "pvp-type-server");
        await Press(ButtonNamed(_role == "pvp-a" ? Main.HostText : "Create match"), Key.Enter, "pvp-create-enter");
        var code = await Until(() => Label("Match code ") is { } l && l.Text.Contains("Seat One [A]") ? l.Text : null, 20, "create");
        // The host (Seat One) is the one told to give the code away (the joiner is not: pvp-join).
        Check("pvp-create", code is not null && code.Contains("Give the code to your opponent.", StringComparison.Ordinal), code ?? "match screen with the code did not appear");
        if (code is null)
        {
            return;
        }
        await CloseRulesDialog();
        Mark("code", code.Split(' ')[2].TrimEnd('.'));
        await PvpPlay();
        await PvpEnd();
    }

    private async Task PvpJoin()
    {
        await PlayOnline(connect: true, "pvp-join");
        await TypeInto(Field("ws://"), _server, "pvp-type-server");
        await TypeInto(Field("", placeholder: "match code"), _code ?? "", "pvp-type-code");
        await Press(ButtonNamed("Join match"), Key.Enter, "pvp-join-enter");
        var joined = await Until(() => Label("Match code ") is { } l && l.Text.Contains("Seat Two [B]") ? l.Text : null, 20, "join");
        // The joining seat is not told to give the code away (it already used it).
        Check("pvp-join", joined is not null && joined.Contains(_code ?? "?") && !joined.Contains("Give the code", StringComparison.Ordinal), joined ?? "no match screen");
        await CloseRulesDialog();
        // Killed by the runner during play: this role never ends on its own.
        await PvpPlay();
        await PvpEnd();
    }

    private async Task TestMatchPlay()
    {
        var seat = _role == "tm-a" ? "Seat One [A]" : "Seat Two [B]";
        var shown = await Until(() => Label("Match code ") is { } l && l.Text.Contains(seat) ? l.Text : null, 60, "test-match");
        Check("tm-connected-itself", shown is not null, shown ?? "the window did not connect to its match by itself");
        if (shown is null)
        {
            return;
        }
        await CloseRulesDialog();
        await PvpPlay();
        if (!MatchOver())
        {
            return;
        }
        await PvpEnd();
    }

    private async Task PvpRejoin()
    {
        await PlayOnline(connect: true, "pvp-rejoin");
        await TypeInto(Field("ws://"), _server, "pvp-type-server");
        await Press(ButtonNamed("Refresh saved seats"), Key.Enter, "pvp-refresh-enter");
        var saved = await Until(() => ButtonStarting("Rejoin match "), 10, "saved");
        Check("pvp-saved-seat-listed", saved is not null && saved.Text.Contains(_code ?? "?") && saved.Text.EndsWith("Seat Two", StringComparison.Ordinal),
            saved?.Text ?? "no saved seat button");
        await Press(saved, Key.Enter, "pvp-rejoin-saved-enter");
        var joined = await Until(() => Label("Match code ") is { } l && l.Text.Contains("Seat Two [B]") ? l.Text : null, 20, "rejoin");
        Check("pvp-rejoin-same-seat", joined is not null && joined.Contains(_code ?? "?"), joined ?? "no match screen");
        await CloseRulesDialog();
        // Caught up: connected, and every event from the first to the newest, once each and in order.
        var synced = await Until(() => Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) && LogText().Contains("--- Turn 2 ---", StringComparison.Ordinal)
            && !LogText().EndsWith('…') ? "ok" : null, 30, "rejoin-synced");
        await Frames(5);
        var lines = Lines(LogText());
        var (inOrder, order) = OnceEachInOrder(lines);
        Check("pvp-rejoin-caught-up", synced is not null && inOrder, $"{Banner()} || {lines.Count} events after rejoining; {order}");
        Write($"DUMP rejoined log={string.Join("|", lines)}");
        var done = _pvpDone;
        await PvpPlay();
        Check("pvp-plays-on-after-rejoin", _pvpDone > done, $"{_pvpDone - done} commands answered DONE after rejoining");
        await PvpEnd();
    }

    // The rules dialog opens on a client's first match; Escape closes it.
    private async Task CloseRulesDialog()
    {
        await Until(() => GapsDialog()?.Visible == true ? "ok" : null, 3, "rules-dialog");
        if (GapsDialog()?.Visible == true)
        {
            await KeyPress(Key.Escape);
            await Frames(3);
        }
    }

    private bool MatchOver() => LogText().Contains("MATCH ENDED", StringComparison.Ordinal) || Section("RESULT OF THE MATCH").Length > 0;

    // "[12] One activates a2." (not "One activates first.").
    private static bool IsActivationStart(string line) =>
        (line.Contains("] One activates ", StringComparison.Ordinal) || line.Contains("] Two activates ", StringComparison.Ordinal)) && !line.EndsWith(" activates first.", StringComparison.Ordinal);

    // Consecutive event numbers with none missing and none twice, ending at the newest. The screen lists the newest
    // 200 events (MatchControllerOptions.LogLines), so a longer match starts its list later than event 1.
    private static (bool Pass, string Detail) OnceEachInOrder(List<string> lines)
    {
        static int Seq(string line) => line.IndexOf(']') is > 1 and var close && int.TryParse(line[1..close], out var seq) ? seq : -1;
        var first = lines.Count == 0 ? -1 : Seq(lines[0]);
        for (var i = 0; i < lines.Count; i++)
        {
            if (Seq(lines[i]) != first + i)
            {
                return (false, $"line {i + 1} is {lines[i]}");
            }
        }
        return (lines.Count > 0 && (first == 1 || lines.Count == 200), $"events {first} to {first + lines.Count - 1}, each once and in order");
    }

    private void Answer(string action, string answer)
    {
        var kind = answer.Split(':')[0];
        _pvpAnswers[$"{action} {kind}"] = _pvpAnswers.GetValueOrDefault($"{action} {kind}") + 1;
        if (kind == "DONE")
        {
            _pvpDone++;
        }
    }

    // The answer to a command just sent: a new LAST COMMAND text, or new events once nothing is waiting (an accepted
    // command always adds events, and its DONE text can equal the previous one).
    private async Task<string> AnswerAfter(string before, int events) =>
        await Until(() => Section("LAST COMMAND") is var now && !now.StartsWith("SENT:", StringComparison.Ordinal) && (now != before || Lines(LogText()).Count > events) ? now : null, 20, "pvp-answer")
        ?? Section("LAST COMMAND");

    private async Task PvpPlay()
    {
        // 40 minutes: a full match takes about 16 on a usual machine, and runs 341 and 342 (a slower machine, every step about
        // 1.6 times as long) ran out of the old 25 minutes on turn 4.
        var deadline = Time.GetTicksMsec() + 2_400_000;
        var tried = new HashSet<int>();
        var turnTwo = false;
        var pauseSeen = false;
        var placeFailures = 0;
        while (Time.GetTicksMsec() < deadline && !MatchOver())
        {
            if (_role == "pvp-b" && !turnTwo && LogText().Contains("--- Turn 2 ---", StringComparison.Ordinal))
            {
                // The runner kills this process now, whatever it is doing; what it has seen so far must survive.
                turnTwo = true;
                var seen = Lines(LogText());
                Write($"DUMP before-kill log={string.Join("|", seen)}");
                Mark("turn-2", seen.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            if (_role == "tm-b" && LogText().Contains("--- Turn 2 ---", StringComparison.Ordinal) && !System.IO.File.Exists(System.IO.Path.Combine(_out, "tm-b-closed")))
            {
                // Once per match, as a player closing the window: the test center must reopen it and rejoin.
                System.IO.File.WriteAllText(System.IO.Path.Combine(_out, "tm-b-closed"), "");
                Mark("closing");
                GetTree().Quit();
                return;
            }
            if (_role == "pvp-a" && !pauseSeen && Banner().Contains("paused", StringComparison.OrdinalIgnoreCase))
            {
                pauseSeen = true;
                await Frames(3);
                Check("pvp-opponent-drop-pauses", Banner().Contains("paused", StringComparison.OrdinalIgnoreCase) && Hint() is null,
                    $"{Banner()} || actions: {Section("ALL CHOICES").Replace('\n', '|')}");
                Mark("saw-pause");
                continue;
            }
            var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
            if (board is not null && board.Interaction.Available.Contains(InteractionMode.Place) && board.Interaction.Pending is null
                && Banner().StartsWith("Connection: Connected", StringComparison.Ordinal) && !Banner().Contains("paused", StringComparison.OrdinalIgnoreCase))
            {
                var placed = await PlaceSomewhere(board);
                Answer("Place", placed ? "DONE" : "NOT DONE");
                placeFailures = placed ? 0 : placeFailures + 1;
                if (placeFailures >= 5)
                {
                    Check("pvp-place", false, $"no placement was accepted 5 times in a row: {board.Interaction.Notice} {Section("LAST COMMAND")}");
                    break;
                }
                continue;
            }
            if (_role == "pvp-a")
            {
                TurnAlertStep(board);
                await CheckMeleeLinks(board);
                await SampleDiceWhy(board);
            }
            // After a look check (and its screenshot) the screen may have been redrawn: read the board and hints again.
            if (_role == "pvp-a" && board?.Scene is { } looking && await UnitLookChecks(board, looking))
            {
                continue;
            }
            // The hint is read only now: the checks above wait for frames, and the screen may rebuild its buttons meanwhile,
            // which frees the old ones (run 310: a hint read before them was freed, and reading its text threw).
            var hint = Hint();
            // Once, at Seat One's first turn to activate with two units to choose from: choose, switch, act by mouse.
            if (_role == "pvp-a" && !_choiceChecked && hint is not null && hint.Text.StartsWith("Activate ", StringComparison.Ordinal) && board?.Scene is { } choosing
                && board.Interaction.Pending is null && choosing.Models.Count(m => m.Yours && board.Interaction.CanChoose(m.Id)) >= 2)
            {
                await PvpChooseAndSwitch(board);
                continue;
            }
            var activation = Lines(LogText()).Count(IsActivationStart);
            if (hint is not null && board is not null && board.Interaction.Available.Contains(InteractionMode.Move) && tried.Add(activation))
            {
                if (_role == "pvp-a" && !_pvpRefusalChecked)
                {
                    await PvpRefusedMidMatch(board);
                }
                await PvpActivation(board);
                continue;
            }
            if (hint is not null)
            {
                var label = hint.Text;
                var before = Section("LAST COMMAND");
                var events = Lines(LogText()).Count;
                if (!await FocusByTab(hint, 60))
                {
                    continue;
                }
                await KeyPress(Key.Enter);
                Answer(label.StartsWith("End ", StringComparison.Ordinal) ? "End" : label.Split(' ')[0], await AnswerAfter(before, events));
                continue;
            }
            var count = Lines(LogText()).Count;
            var banner = Banner();
            await Until(() => Lines(LogText()).Count != count || Hint() is not null || Banner() != banner || MatchOver()
                || Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree()) is { } b && b.Interaction.Available.Count > 0 ? "changed" : null, 5, "pvp-wait");
        }
    }

    private bool _choiceChecked;
    private bool _activatedLookChecked;
    private bool _lookResetChecked;
    private string? _chosenUnit;

    // Whether every model is drawn as its server state says: a grey wash exactly on the models that activated this turn.
    private static (bool Pass, string Detail) LooksMatchState(BoardView board, BoardScene scene)
    {
        var wrong = new List<string>();
        foreach (var model in scene.Models)
        {
            var seat = board.SeatColourOf(model);
            var expected = model.Look == UnitLook.Activated ? seat.Lerp(new Color(0.5f, 0.5f, 0.5f), BoardView.ActivatedWash) : seat;
            if (board.BodyColourOf(model.Id) is not { } drawn || !drawn.IsEqualApprox(expected))
            {
                wrong.Add($"{model.Id.Value} ({model.Look})");
            }
        }
        return (wrong.Count == 0, wrong.Count == 0 ? string.Join(", ", scene.Models.Select(m => $"{m.Id.Value} {m.Look}")) : $"drawn wrong: {string.Join(", ", wrong)}");
    }

    // Stage A: once the chosen unit's activation has ended, it is greyed (and says "activated") while the units yet to
    // activate keep their seat colour; at the start of turn 2 the grey is gone from every unit that has not activated again.
    private async Task<bool> UnitLookChecks(BoardView board, BoardScene scene)
    {
        var did = false;
        var log = Lines(LogText());
        if (!_activatedLookChecked && _chosenUnit is { } unit && log.Any(l => l.Contains($" {unit} ends its activation", StringComparison.Ordinal))
            && !log.Any(l => l.Contains("--- Turn 2 ---", StringComparison.Ordinal)))
        {
            _activatedLookChecked = true;
            did = true;
            await Frames(3);
            scene = board.Scene!;
            var me = scene.Models.FirstOrDefault(m => m.Id.Value == unit);
            var (pass, detail) = LooksMatchState(board, scene);
            var grey = me is not null && me.Look == UnitLook.Activated && board.BodyColourOf(me.Id) is { } c && !c.IsEqualApprox(board.SeatColourOf(me));
            var label = me is not null && board.IdLabelOf(me.Id) is { } idText && idText.EndsWith(" ✓", StringComparison.Ordinal);
            Check("pvp-activated-unit-greyed", pass && grey && label && scene.Models.Any(m => m.Yours && m.Look != UnitLook.Activated && board.BodyColourOf(m.Id) is { } s && s.IsEqualApprox(board.SeatColourOf(m))),
                $"{unit}: greyed {grey}, label says activated {label}; {detail}");
            await CloseShot(board, me?.Id, "pvp-a-activated-greyed");
        }
        var turnTwo = log.FindIndex(l => l.Contains("--- Turn 2 ---", StringComparison.Ordinal));
        if (!_lookResetChecked && _activatedLookChecked && turnTwo >= 0 && _chosenUnit is { } again)
        {
            _lookResetChecked = true;
            did = true;
            await Frames(3);
            scene = board.Scene!;
            // The unit activated in turn 1 is drawn normally again, unless it has already activated in turn 2.
            var activatedAgain = Lines(LogText()).Skip(turnTwo).Any(l => l.EndsWith($" activates {again}.", StringComparison.Ordinal));
            var me = scene.Models.FirstOrDefault(m => m.Id.Value == again);
            var (pass, detail) = LooksMatchState(board, scene);
            var reset = me is null || activatedAgain || (me.Look != UnitLook.Activated && board.BodyColourOf(me.Id) is { } c && c.IsEqualApprox(board.SeatColourOf(me)));
            Check("pvp-activated-look-resets", pass && reset, $"{again}: activated again in turn 2 {activatedAgain}, look {me?.Look}; {detail}");
            await CloseShot(board, me?.Id, "pvp-a-turn-2-look-reset");
        }
        return did;
    }

    // A real left-click on a model (board-local position from the scene).
    private async Task ClickModel(BoardView board, Rules.Core.State.ModelId id)
    {
        await MouseOn(board);
        // Stage N3: a model under a box on the battlefield (the unit card, the log drawer) is centred first, as a player
        // would move the camera.
        if (board.Scene?.Find(id) is { } hidden && (board.ScreenOf(hidden.X, hidden.Y, hidden.Standing) is not { } seen || !Clickable(board, seen)))
        {
            board.CentreOn(id);
            await Frames(8);
        }
        if (board.Scene?.Find(id) is { } m && board.ScreenOf(m.X, m.Y, m.Standing) is { } local)
        {
            var global = board.GetGlobalTransformWithCanvas() * local;
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = global, GlobalPosition = global });
                await Frames(2);
            }
        }
        await Frames(3);
        await MouseOff(board);
    }

    // Choosing a unit sends nothing; switching to another sends nothing; the first action (a mouse Move, else "Take no
    // action") activates the unit finally chosen and nobody else, then acts; after that, clicking another own unit
    // switches nothing and says why. Both windows' event lists are compared by the runner (pvp-both-same-events).
    private async Task PvpChooseAndSwitch(BoardView board)
    {
        _choiceChecked = true;
        var interaction = board.Interaction;
        var scene = board.Scene!;
        var units = scene.Models.Where(m => m.Yours && interaction.CanChoose(m.Id)).Select(m => m.Id).ToList();
        var (first, second) = (units[0], units[1]);
        var lastCommand = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        bool NothingSent() => Section("LAST COMMAND") == lastCommand && Lines(LogText()).Count == events && interaction.Pending is null;

        // Your units the rules let you activate now carry the faint ring, and no other model does.
        var ringed = board.EligibleRings.Select(i => i.Value).Order(StringComparer.Ordinal).ToList();
        var wanted = units.Where(u => u != board.Selected?.Id).Select(i => i.Value).Order(StringComparer.Ordinal).ToList();
        Check("pvp-eligible-units-marked", ringed.Count >= 2 && ringed.SequenceEqual(wanted), $"rings on {string.Join(", ", ringed)}; the rules offer {string.Join(", ", units.Select(u => u.Value))}");
        await CloseShot(board, first, "pvp-a-eligible-rings");
        await NextEligibleCheck(board, units, NothingSent);

        await ClickModel(board, first);
        await Frames(10);
        Check("pvp-choose-unit-sends-nothing", interaction.Chosen == first && board.BarLabels.Contains("Not activated yet") && NothingSent(),
            $"chosen {interaction.Chosen?.Value}; bar: {string.Join(" / ", board.BarLabels)}; events {events} -> {Lines(LogText()).Count}; last command unchanged: {Section("LAST COMMAND") == lastCommand}");
        await CloseShot(board, first, "pvp-a-chosen");

        await ClickModel(board, second);
        await Frames(10);
        await Frames(3);
        var strip = Strip();
        // Proposal G3: the HUD on top (seat, whose move, turn, phase, VP); the chosen unit's state is in the panel.
        // Battlefield UI 3, stage U2: the centre is only whose move and the scores by seat letter; no count of units left.
        var hudCentre = ((Main)_main).HudCentreText;
        Check("pvp-status-strip", strip.StartsWith("[A] SEAT ONE · YOUR MOVE · Turn ", StringComparison.Ordinal)
            && !strip.Contains("to activate", StringComparison.Ordinal) && strip.Contains(" · Activation · ", StringComparison.Ordinal)
            && hudCentre.StartsWith("YOUR MOVE · VP A ", StringComparison.Ordinal) && hudCentre.Contains(" – B ", StringComparison.Ordinal)
            && hudCentre.Split(" · ").Length == 2 && PanelHas("Chosen: not activated yet (nothing sent)"),
            $"HUD: {strip} || centre: {hudCentre} || panel: {PanelText.Replace('\n', '|')}");
        Check("pvp-switch-unit-sends-nothing", interaction.Chosen == second && board.BarLabels.Contains("Not activated yet") && NothingSent(),
            $"chosen {interaction.Chosen?.Value} (wanted {second.Value}); bar: {string.Join(" / ", board.BarLabels)}; events {events} -> {Lines(LogText()).Count}");
        await CloseShot(board, second, "pvp-a-switched");

        // The first action: Move by mouse to a free spot about 1" away, else "Take no action".
        var sentMove = false;
        if (interaction.Offered.Contains(InteractionMode.Move) && board.BarButtonAt(Interaction.Words(InteractionMode.Move)) is { } move)
        {
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = move, GlobalPosition = move });
                await Frames(2);
            }
            await Frames(3);
            var me = scene.Find(second)!;
            var spot = interaction.ReachArea().Where(p => scene.Models.All(m => (m.X - p.X) * (m.X - p.X) + (m.Y - p.Y) * (m.Y - p.Y) > 2.25)
                    && board.ScreenOf(p.X, p.Y) is { } screen && Clickable(board, screen))
                .OrderBy(p => Math.Abs(Math.Sqrt((p.X - me.X) * (p.X - me.X) + (p.Y - me.Y) * (p.Y - me.Y)) - 1)).Select(p => (TablePoint?)p).FirstOrDefault();
            await MouseOn(board);
            if (interaction.Mode == InteractionMode.Move && spot is { } at && board.ScreenOf(at.X, at.Y) is { } local)
            {
                var global = board.GetGlobalTransformWithCanvas() * local;
                foreach (var pressed in new[] { true, false })
                {
                    Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = global, GlobalPosition = global });
                    await Frames(2);
                }
                sentMove = true;
            }
            await MouseOff(board);
        }
        if (!sentMove)
        {
            if (interaction.Mode != InteractionMode.None)
            {
                await KeyPress(Key.Escape);
            }
            board.PressBar("Take no action");
        }
        var acted = sentMove ? $" {second.Value} moves to " : $" {second.Value} ends its activation";
        var done = await Until(() => Lines(LogText()).Skip(events).Any(l => l.Contains(acted, StringComparison.Ordinal)) && interaction.Pending is null ? "done" : null, 30, "first action");
        var added = Lines(LogText()).Skip(events).ToList();
        var activations = added.Where(IsActivationStart).ToList();
        Check("pvp-first-action-activates-chosen", done is not null && added.Count > 0 && added[0] == $"[{events + 1}] One activates {second.Value}." && activations.Count == 1
            && interaction.Chosen is null && Section("LAST COMMAND").StartsWith("DONE:", StringComparison.Ordinal),
            $"{(sentMove ? "Move" : "Take no action")}; new events: {string.Join(" | ", added.Take(4))}; last command: {Section("LAST COMMAND")}");
        Answer(sentMove ? "Move" : "End", done is not null ? "DONE" : "NOT DONE");
        Write($"DUMP choice activation={(added.Count > 0 ? added[0] : "")}");
        _chosenUnit = second.Value;
        await CloseShot(board, second, "pvp-a-chosen-acted");

        // Committed now: clicking the first unit again switches nothing, sends nothing, and the note says why.
        if (interaction.Mode != InteractionMode.None)
        {
            await KeyPress(Key.Escape);
        }
        (lastCommand, events) = (Section("LAST COMMAND"), Lines(LogText()).Count);
        var stillActive = Lines(LogText()).Count(IsActivationStart);
        await ClickModel(board, first);
        var note = await Until(() => board.NoteTexts.FirstOrDefault(n => n == $"{first.Value}: CAN'T SWITCH"), 3, "switch refused note");
        Check("pvp-no-switch-after-action", interaction.Chosen is null && note is not null && interaction.Notice?.Contains("cannot switch", StringComparison.Ordinal) == true
            && NothingSent() && Lines(LogText()).Count(IsActivationStart) == stillActive,
            $"chosen {interaction.Chosen?.Value}; notes: {string.Join(" / ", board.NoteTexts)}; notice: {interaction.Notice}");
        await CloseShot(board, first, "pvp-a-no-switch");
        // Back to the acting unit, so the fixed sequence goes on with it.
        board.Select(second);
        await Frames(3);
    }

    // One own activation: Fight, else Charge (then Fight), else Shoot, else Move; the activation is then ended by its hint.
    private async Task PvpActivation(BoardView board)
    {
        CheckBloodLabels(board);
        CheckPanelState(board);
        CheckObjectivesNow(board);
        CheckHudStrip(board);
        await CheckMeleeLinks(board);
        await CheckDiceTray(board);
        if (!await FocusByTab(board, 80))
        {
            return;
        }
        // Towers proposal, stage T4: the window playing trench-cli --bot plays "ranged-towers" and climbs a tower.
        if (_role == "gvt-a" && await TowerStep(board))
        {
            return;
        }
        // Battlefield UI, stage K6 (pvp-a): the Combat button, the menu beside an enemy, and Confirm charge.
        if (_role == "pvp-a" && (!_combatMenuChecked || !_chargeButtonChecked || !_shootConfirmChecked) && await CombatMenuStep(board))
        {
            return;
        }
        // Battlefield UI 2, stage N2 (pvp-a): a model left with nothing to do ends its activation by itself.
        if (_role == "pvp-a" && !_autoEndChecked && _autoEndTries < 4 && await AutoEndStep(board))
        {
            return;
        }
        if (await PvpTarget(board, Key.X, "Fight") is not null)
        {
            return;
        }
        if (await PvpTarget(board, Key.C, "Charge") is { } charge)
        {
            if (charge.StartsWith("DONE:", StringComparison.Ordinal))
            {
                await Until(() => Hint() is not null ? "ok" : null, 20, "charge-resolved");
                if (_role == "pvp-a" && _chargedTarget is { } charged)
                {
                    await AfterCharge(board, charged);
                }
                else
                {
                    await PvpTarget(board, Key.X, "Fight");
                }
            }
            return;
        }
        if (await PvpTarget(board, Key.S, "Shoot") is not null)
        {
            return;
        }
        var events = Lines(LogText()).Count;
        var (moved, _) = await SendFirstLegalMove(board);
        Answer("Move", moved ? "DONE" : Lines(LogText()).Count > events ? "OTHER" : "NOT SENT");
    }

    // Stage N2 (pvp-a, activation-ends-itself): with the activation ending by itself switched on, the model Moves, Dashes
    // and then takes any attack the rules still allow; once Rules.Core.Activation.Finished says nothing is left, no key
    // is pressed: the note shows, EndActivation is sent once and the server's event arrives. A failed Dash (the rules
    // end that activation themselves) tries again at a later activation. True when it took the activation's actions.
    private bool _autoEndChecked;
    private int _autoEndTries;

    private async Task<bool> AutoEndStep(BoardView board)
    {
        var interaction = board.Interaction;
        var offered = interaction.Offered;
        if (interaction.PreviewState.ActiveModel is not { } me || !offered.Contains(InteractionMode.Move) || !offered.Contains(InteractionMode.Dash)
            || offered.Contains(InteractionMode.Retreat) || interaction.Chosen is not null)
        {
            return false;
        }
        _autoEndTries++;
        BoardView.AutoEndActivations = true;
        try
        {
            var events = Lines(LogText()).Count;
            await SendFirstLegalMove(board);
            if (!await SendPathByKeys(board, Key.D) || interaction.PreviewState.ActiveModel != me)
            {
                return true; // no Dash sent, or it failed and the rules ended the activation
            }
            foreach (var (key, label) in new[] { (Key.S, "Shoot"), (Key.X, "Fight") })
            {
                if (!Rules.Core.Activation.Finished(interaction.PreviewState) && interaction.PreviewState.ActiveModel == me)
                {
                    await PvpTarget(board, key, label);
                }
            }
            await Until(() => interaction.Pending is null ? "ok" : null, 10, "auto-end-settled");
            var finished = Rules.Core.Activation.Finished(interaction.PreviewState) && interaction.PreviewState.ActiveModel == me;
            if (!finished)
            {
                Mark("auto-end-not-finished", $"{me.Value}: actions {interaction.PreviewState.Actions}");
                return true;
            }
            _autoEndChecked = true;
            var actions = interaction.PreviewState.Actions;
            var sent = interaction.SentCount;
            // Counted from here: an earlier try's activation may have ended by itself already (run 258: a1's ended while
            // the driver still waited after its shot).
            var autoBefore = interaction.AutoEndsSent;
            var before = Section("LAST COMMAND");
            var noted = await Until(() => board.AutoEndText, 3, "auto-end-note");
            var name = board.Scene?.Find(me)?.Name ?? me.Value;
            var line = await Until(() => Lines(LogText()).Skip(events).FirstOrDefault(l => l.Contains($" {me.Value} ends its activation", StringComparison.Ordinal)), 10, "auto-ended");
            var answer = await Until(() => Section("LAST COMMAND") is var now && now != before && !now.StartsWith("SENT:", StringComparison.Ordinal) ? now : null, 10, "auto-end-answer") ?? Section("LAST COMMAND");
            await Frames(3);
            Check("activation-ends-itself", noted is not null && line is not null && answer.StartsWith("DONE:", StringComparison.Ordinal)
                && interaction.SentCount == sent + 1 && interaction.AutoEndsSent == autoBefore + 1 && interaction.PreviewState.ActiveModel != me,
                $"{name} after {actions}: note \"{noted}\"; no key pressed; sent {sent} -> {interaction.SentCount} ({interaction.AutoEndsSent - autoBefore} by itself, {interaction.AutoEndsSent} in the match); last command: {answer}; event: {line}");
            return true;
        }
        finally
        {
            BoardView.AutoEndActivations = false;
        }
    }

    // A Move, Dash or Retreat with the keyboard: the action key, then the cursor a few inches each way until the preview
    // is legal; Space sends it. True when it was sent and the server answered.
    private async Task<bool> SendPathByKeys(BoardView board, Key action)
    {
        var interaction = board.Interaction;
        await MouseOff(board);
        foreach (var (key, presses) in new[] { (Key.Right, 2), (Key.Left, 2), (Key.Up, 2), (Key.Down, 2), (Key.Right, 1), (Key.Left, 1), (Key.Up, 1), (Key.Down, 1) })
        {
            await KeyPress(action);
            for (var i = 0; i < presses; i++)
            {
                await KeyPress(key);
            }
            if (interaction.Preview is not { Legal: true })
            {
                await KeyPress(Key.Escape);
                continue;
            }
            var before = Section("LAST COMMAND");
            var events = Lines(LogText()).Count;
            await KeyPress(Key.Space);
            var answer = await AnswerAfter(before, events);
            return answer.StartsWith("DONE:", StringComparison.Ordinal);
        }
        return false;
    }

    // The action key, then N through the targets until the preview looks legal; Space sends it. Null when no target
    // looks legal (nothing is sent).
    private bool _diceChecked;
    private bool _glideChecked;
    private bool _followChecked;
    private bool _closedCardSendTried;

    private static bool OnBoardScreen(BoardView board, double x, double y, double height) =>
        board.ScreenOf(x, y, height) is { } p && p.X >= 0 && p.Y >= 0 && p.X <= board.Size.X && p.Y <= board.Size.Y && Clickable(board, p);

    // Stage N3: a battlefield point (board-local) a click reaches: not under the HUD strip, nor under the unit card, the
    // last command, a decision card, the log drawer or the result that the screen puts on the battlefield.
    private static bool Clickable(BoardView board, Vector2 p) =>
        p.Y > board.TopInset && !(board.Reserved?.Invoke() ?? []).Any(r => r.Grow(2).HasPoint(p));

    // Is the table point on screen, and does a click there land on it (what the battlefield picks under the pointer:
    // platform tops first, so a ground spot drawn behind a tower picks the platform)?
    private static bool Picks(BoardView board, double x, double y, double height) =>
        OnBoardScreen(board, x, y, height) && board.ScreenOf(x, y, height) is { } p && board.CursorAt(p) is { } at
        && Math.Abs(at.X - x) < 0.05 && Math.Abs(at.Y - y) < 0.05;
    private int _bloodLabelsChecked;
    private int _bloodLabelsWithMarkers;
    private readonly List<string> _bloodLabelProblems = [];

    // Every label drawn on the battlefield against its model in the battlefield's scene (built from the server's state;
    // BoardSceneTests check the scene's counts against the rules' state): the Blood Markers, exactly when there are some.
    private void CheckBloodLabels(BoardView? board)
    {
        if (board?.Scene is not { } scene)
        {
            return;
        }
        foreach (var shape in scene.Models)
        {
            if (board.IdLabelOf(shape.Id) is not { } label)
            {
                continue;
            }
            _bloodLabelsChecked++;
            if (shape.BloodMarkers > 0)
            {
                _bloodLabelsWithMarkers++;
            }
            // Visual pass Stage 3: the count is drawn as drops under the label (none at 0), no longer as text in it.
            var drops = board.BloodDropsDrawn.TryGetValue(shape.Id, out var n) ? n : 0;
            if (drops != Math.Min(shape.BloodMarkers, BloodDrops.Max) || label.Contains(ModelShape.MarkerMark, StringComparison.Ordinal))
            {
                _bloodLabelProblems.Add($"{label} has {shape.BloodMarkers}, {drops} drops drawn");
            }
        }
    }

    // ---- QoL H4: objectives ----

    private int _objectiveSamples;
    private readonly List<string> _objectiveProblems = [];

    // The rules' own answer to who controls each Objective now, in words for the HUD ("◆1 A ◆2 –").
    // (The ids come from the scene: the rules' own id list is an immutable array, a library the client does not use.)
    private static string ObjectivesNow(Rules.Core.State.MatchState state, BoardScene scene) =>
        string.Join(" ", ObjectiveIds(scene)
            .Select(id => $"◆{(id.StartsWith("obj-", StringComparison.Ordinal) ? id[4..] : id)} {(Rules.Core.Objectives.ControllerNow(state, id) is { } c ? Words.SeatLetter(c) : "–")}"));

    private static List<string> ObjectiveIds(BoardScene scene) =>
        scene.Terrain.Where(t => t.Objective).Select(t => t.Id).Order(StringComparer.Ordinal).ToList();

    // Through the match: the HUD's "objectives now" and each objective's mark on the battlefield agree with the rules'
    // control test on the server's state (Rules.Core.Objectives.ControllerNow).
    private int _stripSamples;
    private readonly List<string> _stripProblems = [];

    // Stage K3: the HUD is a strip across the top of the battlefield, inside it, holding the HUD line; the action bar is
    // never under it; and the line names the model activating now and what it has done, as the server's state has them.
    private void CheckHudStrip(BoardView? board)
    {
        if (board is null || ((Main)_main).ServerState is not { } state)
        {
            return;
        }
        _stripSamples++;
        var hud = Controls<Godot.Label>().FirstOrDefault(l => l.Name == "TopHud" && l.IsVisibleInTree());
        if (board.TopStrip is not { } strip || !strip.IsVisibleInTree() || hud is null || !strip.IsAncestorOf(hud))
        {
            _stripProblems.Add("no HUD strip holding the HUD line on the battlefield");
            return;
        }
        var area = board.GetGlobalRect();
        var rect = strip.GetGlobalRect();
        if (rect.Position.X < area.Position.X - 1 || rect.Position.Y < area.Position.Y - 1 || rect.End.X > area.End.X + 1 || rect.End.Y > area.End.Y + 1
            || Math.Abs(board.TopInset - rect.Size.Y) > 1)
        {
            _stripProblems.Add($"strip {rect} not along the top of the battlefield {area} (inset {board.TopInset})");
        }
        if (board.BarRect is { } bar && bar.Position.Y < board.TopInset - 0.5f)
        {
            _stripProblems.Add($"action bar {bar} under the strip (inset {board.TopInset})");
        }
        var text = ((Main)_main).HudText;
        // ContentNames.Of: "Name (id)", or the id alone.
        var done = $": done {Words.Actions(state.Actions)}";
        var shown = state.ActiveModel is { } now
            ? text.Contains($" · activating {now.Value}{done}", StringComparison.Ordinal) || text.Contains(" · activating ", StringComparison.Ordinal) && text.Contains($"({now.Value}){done}", StringComparison.Ordinal)
            : !text.Contains(" · activating ", StringComparison.Ordinal);
        var activating = state.ActiveModel?.Value;
        if (!shown)
        {
            _stripProblems.Add($"HUD '{text}' (activating: {activating ?? "none"})");
        }
    }

    private void CheckObjectivesNow(BoardView? board)
    {
        if (board?.Scene is not { } scene || ObjectiveIds(scene).Count == 0 || ((Main)_main).ServerState is not { } state || state.Turn == 0)
        {
            return;
        }
        _objectiveSamples++;
        var expected = ObjectivesNow(state, scene);
        var hud = ((Main)_main).HudText;
        if (!hud.Contains($"objectives now: {expected}", StringComparison.Ordinal))
        {
            _objectiveProblems.Add($"HUD '{hud}' wanted '{expected}'");
        }
        var labels = board.LabelBoxes().Select(l => l.Text).ToHashSet();
        foreach (var id in ObjectiveIds(scene))
        {
            var mark = $"◆{id[4..]}{(Rules.Core.Objectives.ControllerNow(state, id) is { } c ? $" {Words.SeatLetter(c)}" : "")}";
            if (scene.Objective(id) is { } piece && board.ScreenOf(piece.Area.CentreX, piece.Area.CentreY, piece.Height) is not null && !labels.Contains(mark))
            {
                _objectiveProblems.Add($"no label {mark}");
            }
        }
    }

    // ---- Proposal J2b: melee ----

    private int _engagedSamples;
    private int _engagedSeen;
    private readonly List<string> _engagedProblems = [];
    private int _fightSamples;
    private int _fightLegal;
    private int _fightRefused;
    private readonly List<string> _fightProblems = [];

    // Line-of-sight stage L4: in a target mode every enemy on the battlefield has one sight icon, the icon is the rules'
    // own answer (TargetSights on the state the previews use), and in Shoot an enemy drawn as hidden is one the rules
    // refuse for line of sight.
    private int _sightSamples;
    private int _sightIconsChecked;
    private readonly List<string> _sightProblems = [];

    private void SightIconsSample(BoardView board)
    {
        var interaction = board.Interaction;
        if (interaction.Actor is not { } actor)
        {
            return;
        }
        _sightSamples++;
        var rules = Client.Core.TargetSights.Of(interaction.PreviewState, actor);
        var drawn = board.SightIconsDrawn;
        if (drawn.Count != rules.Count)
        {
            _sightProblems.Add($"{drawn.Count} icons for {rules.Count} enemies");
        }
        var verdicts = interaction.TargetVerdicts().ToDictionary(v => v.Model, v => v.Refusal);
        foreach (var sight in rules)
        {
            _sightIconsChecked++;
            if (!drawn.TryGetValue(sight.Model, out var shown) || shown != sight)
            {
                _sightProblems.Add($"{sight.Model.Value}: drawn {(shown is null ? "none" : TargetSights.Words(shown))}, rules {TargetSights.Words(sight)}");
            }
            // A legal shot is never at a hidden enemy, and a shot refused for line of sight is always at one.
            if (interaction.Mode == InteractionMode.Shoot && verdicts.TryGetValue(sight.Model, out var refusal)
                && (refusal is null ? sight.Mark == SightMark.Blocked : refusal.Code == Rules.Core.ReasonCode.NoLineOfSight && sight.Mark != SightMark.Blocked))
            {
                _sightProblems.Add($"{sight.Model.Value}: icon {TargetSights.Words(sight)} but the Shoot verdict is '{refusal?.Text ?? "legal"}'");
            }
        }
    }

    // In Fight: every enemy the rules accept as a target (TurnSequence.Check on the state the previews use) has a ring and
    // the ENGAGED tag, every other one is crossed; the panel's verdicts are the rules' own.
    private void FightTargetsSample(BoardView board)
    {
        var interaction = board.Interaction;
        if (interaction.Actor is not { } actor || ((Main)_main).Seat is not { } seat)
        {
            return;
        }
        _fightSamples++;
        var tags = board.OverlayTexts.Count(t => t == BoardView.EngagedTag);
        var wantedTags = 0;
        foreach (var (id, refusal) in interaction.TargetVerdicts())
        {
            var rules = Rules.Core.TurnSequence.Check(interaction.PreviewState, new Rules.Core.Commands.FightModel(seat, actor, id));
            if (rules != refusal)
            {
                _fightProblems.Add($"{id.Value}: shown '{refusal?.Text}', rules '{rules?.Text}'");
            }
            if (id == interaction.Target)
            {
                continue;
            }
            if ((refusal is null) == board.Crossed.Contains(id))
            {
                _fightProblems.Add($"{id.Value}: crossed {board.Crossed.Contains(id)} but refused {refusal is not null}");
            }
            wantedTags += refusal is null ? 1 : 0;
            _fightLegal += refusal is null ? 1 : 0;
            _fightRefused += refusal is null ? 0 : 1;
        }
        if (tags != wantedTags)
        {
            _fightProblems.Add($"{tags} {BoardView.EngagedTag} tags for {wantedTags} accepted targets");
        }
    }

    // ---- Proposal J1b: dice resolution ----

    private int _whyDrawn;
    private int _outcomeDrawn;
    private readonly List<string> _whyProblems = [];

    // In each box on screen, every roll's "why" line and the action's outcome line are drawn as the feed has them (a box
    // is redrawn the frame after its feed changes, so a mismatch is looked at again once).
    private async Task SampleDiceWhy(BoardView? board)
    {
        if (board is null)
        {
            return;
        }
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var problems = new List<string>();
            var (why, outcome) = (0, 0);
            foreach (var box in board.Dice.Feed.Boxes.Where(b => board.Dice.BoxIds.Contains(b.Id)))
            {
                var texts = board.Dice.BoxTexts(box.Id);
                foreach (var row in box.Rows.Where(r => r.Why is not null))
                {
                    if (texts.Contains($"why: {row.Why}"))
                    {
                        why++;
                    }
                    else
                    {
                        problems.Add($"box {box.Id} row {row.Seq}: no 'why: {row.Why}' in [{string.Join(" | ", texts)}]");
                    }
                }
                if (box.OutcomeShown is { } shown)
                {
                    if (texts.Contains($"→ {shown}"))
                    {
                        outcome++;
                    }
                    else
                    {
                        problems.Add($"box {box.Id}: no '→ {shown}'");
                    }
                }
            }
            if (problems.Count == 0 || attempt == 1)
            {
                _whyDrawn += why;
                _outcomeDrawn += outcome;
                _whyProblems.AddRange(problems);
                return;
            }
            await Frames(2);
        }
    }

    // At the end: every roll the dice display showed carries the same "why" as its combat-log line (both from the
    // server's events through ResolutionLog), and some rolls had one drawn.
    private void DiceWhyEnd(BoardView? board)
    {
        if (board is null)
        {
            Check("dice-why-shown", false, "no battlefield");
            return;
        }
        var main = (Main)_main;
        var shown = board.Dice.Feed.Shown;
        var withWhy = 0;
        foreach (var row in shown)
        {
            if (main.LogLineAt(row.Seq) is { } line)
            {
                if (line.Why != row.Why)
                {
                    _whyProblems.Add($"row {row.Seq}: shown '{row.Why}', log '{line.Why}'");
                }
                withWhy += row.Why is null ? 0 : 1;
            }
        }
        Check("dice-why-shown", _whyProblems.Count == 0 && withWhy > 0 && _whyDrawn > 0,
            $"{shown.Count} rolls shown, {withWhy} with a why; drawn: {_whyDrawn} why lines, {_outcomeDrawn} outcome lines; {string.Join(" / ", _whyProblems.Take(4))}");
    }

    // At the end: ▸ on an action's combat-log row (the latest with an Injury Roll, else the latest) opens its steps and
    // outcome as ResolutionLog has them, ▾ closes them, and nothing is sent.
    private async Task LogActionCheck()
    {
        // Stage N3: in the combat log's drawer, opened for the check and closed after it.
        ((Main)_main).OpenLog(true);
        await Frames(4);
        try
        {
            await LogActionSteps();
        }
        finally
        {
            ((Main)_main).OpenLog(false);
        }
    }

    private async Task LogActionSteps()
    {
        var main = (Main)_main;
        var rows = main.LogActionRows;
        var start = rows.LastOrDefault(r => main.LogAction(r)?.Outcome.Contains("injury", StringComparison.Ordinal) == true);
        if (start == 0)
        {
            start = rows.LastOrDefault();
        }
        if (start == 0 || main.LogAction(start) is not { } action)
        {
            Check("log-action-expands", false, $"no action row in the log ({rows.Count} rows)");
            return;
        }
        var lastCommand = Section("LAST COMMAND");
        main.ShowLogRow(start);
        await Frames(4);
        if (main.LogToggleRect(start) is not { } toggle)
        {
            Check("log-action-expands", false, $"row {start}: its toggle is not on screen");
            return;
        }
        await ClickAt(toggle.GetCenter());
        await Frames(3);
        var opened = main.LogActionDetails(start);
        var wanted = Main.ActionDetails(action);
        var togglesBefore = main.LogToggles;
        Rect2? again = null;
        Control? hit = null;
        Rect2? during = null;
        // Up to four tries: bring the row into view, point at its toggle, and press only once the pointer is over the
        // toggle (Linux runs at the battlefield UI stages: the log sometimes settled a frame or two later, so a press
        // made at once landed on the row instead, which marks it).
        for (var attempt = 0; attempt < 4 && main.LogToggles == togglesBefore; attempt++)
        {
            main.ShowLogRow(start);
            await Frames(3);
            if (main.LogToggleRect(start) is not { } rect)
            {
                continue;
            }
            again ??= rect;
            var at = rect.GetCenter();
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            await Frames(3);
            hit = GetViewport().GuiGetHoveredControl();
            during = main.LogToggleRect(start);
            if (!main.IsLogToggle(start, hit) || during is not { } settled || settled.GetCenter().DistanceTo(at) > 1)
            {
                continue;
            }
            // Motion, press and release go in together, so they reach the button one after another with no real mouse
            // event between them: on Windows a real one between the press and the release made the button ignore the
            // click (run at ba86efb: the toggle was under the pointer, and toggled 0 times).
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at, GlobalPosition = at });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, GlobalPosition = at });
            await Until(() => main.LogToggles != togglesBefore ? "ok" : null, 1, "log-toggle");
        }
        await Frames(3);
        var closed = main.LogActionDetails(start) is null;
        var why = closed ? "" : $" [toggle first at {toggle.GetCenter()}, again at {again}; under the pointer: {hit?.GetPath()} (the toggle: {main.IsLogToggle(start, hit)}); toggle while pressed at {during}; toggled {main.LogToggles - togglesBefore} times; toggle now '{main.LogToggleText(start)}']";
        Check("log-action-expands", opened == wanted && action.Steps.Count > 0 && closed && Section("LAST COMMAND") == lastCommand,
            $"row {start} {action.Headline}: opened '{opened?.Replace('\n', '|')}' (wanted '{wanted.Replace('\n', '|')}'); closed again: {closed}; nothing sent: {Section("LAST COMMAND") == lastCommand}{why}");
    }

    // ---- QoL I5: melee links ----

    private int _linkSamples;
    private int _linkedSamples;
    private readonly List<string> _linkProblems = [];

    private static List<string> LinkNames(IEnumerable<Rules.Core.EngagedPair> pairs) =>
        pairs.Select(p => $"{p.One.Value}-{p.Two.Value}").Order(StringComparer.Ordinal).ToList();

    // Through the match: the lines drawn between models are exactly the enemy pairs the rules say are engaged now
    // (Rules.Core.Engagement.Pairs on the server's state). A sample waits for a glide to end and for the battlefield
    // to catch up with the state.
    private async Task CheckMeleeLinks(BoardView? board)
    {
        if (board is null || _role != "pvp-a")
        {
            return;
        }
        string? problem = null;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            if (board.Scene is not { } scene || ((Main)_main).ServerState is not { } state || state.Turn == 0)
            {
                return;
            }
            var rules = LinkNames(Rules.Core.Engagement.Pairs(state));
            var drawn = board.MeleeLinksDrawn.Order(StringComparer.Ordinal).ToList();
            var inScene = LinkNames(scene.Links);
            if (!board.Gliding && rules.SequenceEqual(inScene) && drawn.SequenceEqual(rules))
            {
                _linkSamples++;
                _linkedSamples += rules.Count > 0 ? 1 : 0;
                return;
            }
            problem = $"turn {state.Turn}: rules [{string.Join(",", rules)}], scene [{string.Join(",", inScene)}], drawn [{string.Join(",", drawn)}]";
            await Frames(2);
        }
        _linkProblems.Add(problem ?? "no sample");
    }

    // Proposal J3b: G opens the Scenario card. Its words are the rules' own description (ScenarioRules), each objective
    // row names the controller the rules' test gives now, and the PREVIEW line adds up the points of those controllers.
    // A click on a row closes the card, selects and centres on that objective at the same zoom, and sends nothing.
    private async Task ScenarioCardChecks(BoardView board, string lastCommand)
    {
        var main = (Main)_main;
        board.GrabFocus();
        await KeyPress(Key.G);
        await Frames(3);
        var shown = main.ScenarioShownText;
        var view = main.ScenarioShown;
        var problems = new List<string>();
        if (main.ServerState is not { } state || Rules.Core.ScenarioRules.Of(state.Setup) is not { } rules || view is null)
        {
            Check("scenario-card", false, $"G opened: {main.ScenarioOpen}; rules described: {main.ServerState is { } st && Rules.Core.ScenarioRules.Of(st.Setup) is not null}");
            main.CloseScenario();
            return;
        }
        foreach (var line in rules.Scoring.Concat(rules.MatchEnds).Concat(rules.Provisional).Append(rules.Name))
        {
            if (!shown.Contains(line, StringComparison.Ordinal))
            {
                problems.Add($"missing '{line}'");
            }
        }
        var ids = board.Scene!.Terrain.Where(t => t.Objective).Select(t => t.Id).Order(StringComparer.Ordinal).ToList();
        if (!view.Rows.Select(r => r.ObjectiveId).SequenceEqual(ids) || !ids.SequenceEqual(rules.ObjectiveIds.Order(StringComparer.Ordinal)))
        {
            problems.Add($"rows {string.Join(",", view.Rows.Select(r => r.ObjectiveId))} vs objectives {string.Join(",", ids)}");
        }
        var points = new Dictionary<Rules.Core.State.Seat, int> { [Rules.Core.State.Seat.One] = 0, [Rules.Core.State.Seat.Two] = 0 };
        foreach (var row in view.Rows)
        {
            var now = Rules.Core.Objectives.ControllerNow(state, row.ObjectiveId);
            if (now != row.Controller || !shown.Contains(row.Text, StringComparison.Ordinal))
            {
                problems.Add($"{row.ObjectiveId}: row '{row.Text}', rules {now?.ToString() ?? "nobody"}");
            }
            if (now is { } c)
            {
                points[c] += rules.PointsPerObjective;
            }
        }
        if (state.Turn >= 1 && state.Outcome is null)
        {
            var you = main.ScreenSeat;
            var wanted = you is { } me
                ? $"{ScenarioCard.PreviewPrefix}you +{points[me]}, opponent +{points[me == Rules.Core.State.Seat.One ? Rules.Core.State.Seat.Two : Rules.Core.State.Seat.One]}"
                : $"{ScenarioCard.PreviewPrefix}{Words.Seat(Rules.Core.State.Seat.One)} +{points[Rules.Core.State.Seat.One]}, {Words.Seat(Rules.Core.State.Seat.Two)} +{points[Rules.Core.State.Seat.Two]}";
            if (!shown.Contains(wanted, StringComparison.Ordinal))
            {
                problems.Add($"preview: wanted '{wanted}'");
            }
        }
        Check("scenario-card", problems.Count == 0, $"{shown.Split('\n').Length} lines, {view.Rows.Count} objective rows, turn {state.Turn}; {string.Join(" / ", problems.Take(5))}");

        // A row click: the card closes, the objective is selected and centred at the same zoom, nothing is sent.
        var target = board.Scene!.Terrain.Where(t => t.Objective).OrderBy(t => t.Id, StringComparer.Ordinal).Last();
        var before = board.Selected?.Id;
        var zoom = board.Zoomed;
        main.PressScenarioRow(target.Id);
        await Frames(4);
        var centred = Close(board.CameraTarget, target.Area.CentreX, target.Area.CentreY) && Math.Abs(board.Zoomed - zoom) < 0.01f;
        var nothing = board.Interaction.Mode == InteractionMode.None && board.Interaction.Pending is null && Section("LAST COMMAND") == lastCommand;
        Check("scenario-row-centres", !main.ScenarioOpen && board.SelectedObjective?.Id == target.Id && centred && nothing,
            $"card closed: {!main.ScenarioOpen}; selected {board.SelectedObjective?.Id} (wanted {target.Id}); centred at the same zoom: {centred}; nothing sent: {nothing}");
        main.CloseScenario();
        board.Select(before);
        board.Fit();
        await Frames(3);
    }

    // O selects and centres on the first Objective, keeping the zoom; the panel says who controls it now by the rules'
    // test; O again goes to the next. Nothing is sent and no action starts.
    private async Task ObjectiveChecks(BoardView board, string lastCommand)
    {
        var before = board.Selected?.Id;
        var scene = board.Scene!;
        var order = scene.Terrain.Where(t => t.Objective).OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
        if (order.Count == 0 || ((Main)_main).ServerState is not { } state)
        {
            Check("board-objective-select", false, "no objectives in this match");
            return;
        }
        board.GrabFocus();
        var zoom = board.Zoomed;
        await KeyPress(Key.O);
        await Frames(3);
        var first = board.SelectedObjective;
        var now = Rules.Core.Objectives.ControllerNow(state, order[0].Id);
        var words = now is { } seat ? $"Controlled now: {Words.Seat(seat)} [{Words.SeatLetter(seat)}] (if scored now)" : "Controlled now: nobody (if scored now)";
        var panel = ((Main)_main).PanelView;
        var firstOk = first?.Id == order[0].Id && Close(board.CameraTarget, order[0].Area.CentreX, order[0].Area.CentreY) && Math.Abs(board.Zoomed - zoom) < 0.01f
            && board.Selected is null && panel?.Title == UnitPanel.ObjectiveTitle(order[0]) && panel.Unit.Contains(words);
        var detail = $"O: {first?.Id} centred at the same zoom: {Close(board.CameraTarget, order[0].Area.CentreX, order[0].Area.CentreY) && Math.Abs(board.Zoomed - zoom) < 0.01f}; panel: {string.Join(" | ", panel?.Unit ?? [])} (wanted '{words}')";
        var secondOk = true;
        if (order.Count > 1)
        {
            await KeyPress(Key.O);
            await Frames(3);
            secondOk = board.SelectedObjective?.Id == order[1].Id && Close(board.CameraTarget, order[1].Area.CentreX, order[1].Area.CentreY);
            detail += $"; O again: {board.SelectedObjective?.Id}";
        }
        var nothing = board.Interaction.Mode == InteractionMode.None && board.Interaction.Pending is null && Section("LAST COMMAND") == lastCommand;
        Check("board-objective-select", firstOk && secondOk && nothing, $"{detail}; nothing sent: {nothing}");
        board.Select(before);
        board.Fit();
        await Frames(3);
    }

    // ---- QoL H3: the unit panel follows the server's state ----

    private int _panelSamples;
    private readonly List<string> _panelProblems = [];

    // The panel's unit lines against the server's state as the battlefield draws it (the same render): Down, Blood
    // Markers, activated and activating marks, and the unit's values from its profile. Checked at each own activation and
    // at the end, for a unit of each seat.
    private void CheckPanelState(BoardView? board)
    {
        if (board?.Scene is not { } scene || ((Main)_main).ServerState is not { } state || ((Main)_main).PanelView is not { } panel || board.Interaction.Mode != InteractionMode.None)
        {
            return;
        }
        var selected = board.Selected?.Id;
        var seat = scene.Models.FirstOrDefault(m => m.Yours)?.Seat;
        var other = scene.Models.FirstOrDefault(m => m.Yours != (board.Selected?.Yours ?? true));
        foreach (var unit in scene.Models.Where(m => m.Id == selected || m.Id == other?.Id).ToList())
        {
            // The selected unit as the panel shows it; a unit of the other seat as the panel would show it.
            var view = unit.Id == selected ? panel : UnitPanel.Of(state, scene, board.Interaction, seat, unit);
            if (unit.Id == selected && panel.Title != UnitPanel.Heading(unit))
            {
                continue;
            }
            _panelSamples++;
            var status = view.Unit.Count > 0 ? view.Unit[0] : "";
            var problems = new List<string>();
            if (status.Contains("↓ Down", StringComparison.Ordinal) != (unit.Status == Rules.Core.State.ModelStatus.Down))
            {
                problems.Add("Down");
            }
            if (status.Contains($"•{unit.BloodMarkers} Blood Marker", StringComparison.Ordinal) != (unit.BloodMarkers > 0))
            {
                problems.Add($"Blood {unit.BloodMarkers}");
            }
            if (view.Unit.Contains("✓ Activated this turn") != (unit.Activated && !unit.Active) || view.Unit.Contains("● Activating now") != unit.Active)
            {
                problems.Add("turn state");
            }
            if (UnitPanel.ProfileLine(state, unit) is not { } profile || !view.Unit.Contains(profile))
            {
                problems.Add("profile");
            }
            // Proposal J2b: "Engaged with" lists exactly the enemies the rules say the unit is engaged with.
            _engagedSamples++;
            var engaged = UnitPanel.EngagedLine(state, unit.Id);
            _engagedSeen += engaged is null ? 0 : 1;
            if (engaged is null ? view.Unit.Any(l => l.StartsWith(UnitPanel.EngagedPrefix, StringComparison.Ordinal)) : !view.Unit.Contains(engaged))
            {
                _engagedProblems.Add($"{unit.Id.Value}: wanted '{engaged}' in {string.Join(" | ", view.Unit)}");
            }
            if (problems.Count > 0)
            {
                _panelProblems.Add($"{unit.Id.Value}: {string.Join(", ", problems)} in {string.Join(" | ", view.Unit)}");
            }
        }
    }

    // ---- visible dice rolls (QoL stage F2) ----

    private bool _diceClickChecked;
    private bool _diceLong;
    private bool _diceFadeChecked;
    private int _diceOffShown = -1;
    private int _diceOffLogDice = -1;
    private bool _diceOffChecked;
    private readonly List<string> _diceStacks = [];

    private int LogDiceCount() => _main is Main screen ? screen.LogRows.Count(r => r.Full.Contains("\n      Dice: ", StringComparison.Ordinal)) : 0;

    // Checked at each own activation, after each own attack, and at the end. Every window: boxes with several rows keep event order. The first
    // match window also clicks a box shut, watches one fade after its time, and turns the dice Off until a new roll has
    // come in without being shown.
    private async Task CheckDiceTray(BoardView? board)
    {
        if (board is null)
        {
            return;
        }
        var tray = board.Dice;
        SampleBeside(board);
        await Frames(2);
        SampleBeside(board);
        foreach (var box in tray.Feed.Boxes.Where(b => b.Rows.Count > 1))
        {
            _diceStacks.Add($"{box.Id}: {string.Join(", ", box.Rows.Select(r => r.Seq))} {(box.Rows.Select(r => r.Seq).SequenceEqual(box.Rows.Select(r => r.Seq).Order()) ? "in order" : "OUT OF ORDER")}");
        }
        if (_role != "pvp-a")
        {
            return;
        }
        if (!_diceLong)
        {
            // Long (8 s), so that a box is still there when this window's next activation starts.
            _diceLong = true;
            ((Main)_main).ChooseDice(2);
        }
        if (_diceOffShown >= 0 && !_diceOffChecked && LogDiceCount() > _diceOffLogDice)
        {
            _diceOffChecked = true;
            var shownNow = tray.Feed.Shown.Count;
            Check("pvp-dice-off", tray.BoxIds.Count == 0 && shownNow == _diceOffShown,
                $"Off: {LogDiceCount() - _diceOffLogDice} new rolls in the log, {shownNow - _diceOffShown} shown, {tray.BoxIds.Count} boxes on screen");
            // Back to Long, so a box still has time left for the off-screen check if that has not had its chance yet.
            ((Main)_main).ChooseDice(2);
            await Frames(2);
            return;
        }
        if (tray.BoxIds.Count == 0)
        {
            return;
        }
        // A box about to fade cannot be checked: wait for one with time left.
        double Left(DiceBox b) => b.Updated + tray.Feed.Seconds - DiceTray.Now;
        if (!_diceOffscreenChecked && tray.Feed.Boxes.LastOrDefault() is { Model: { } model } withModel && Left(withModel) >= 3 && board.Scene is { } scene)
        {
            // A box whose model goes off screen moves to the tray; the camera is not moved for it.
            _diceOffscreenChecked = true;
            await Frames(3);
            var id = withModel.Id;
            var body = board.BodyAt(model) ?? Vector3.Zero;
            var far = new Vector2(body.X < scene.Width / 2 ? (float)scene.Width : 0, body.Z < scene.Depth / 2 ? (float)scene.Depth : 0);
            var wasBeside = tray.BesideId == id;
            board.LookAtTable(far, 6);
            await Frames(4);
            var target = board.CameraTarget;
            await Frames(10);
            var off = tray.ScreenOfModel?.Invoke(model) is null;
            Check("pvp-dice-offscreen-tray", off && tray.BoxIds.Contains(id) && tray.BesideId != id && board.CameraTarget == target,
                $"model {model.Value} off screen: {off}; box {id} beside it before: {wasBeside}, in the tray now: {tray.BoxIds.Contains(id) && tray.BesideId != id}; camera stayed: {board.CameraTarget == target}");
            CheckTrayInside(board, id);
            board.Fit();
            await Frames(3);
            if (!_diceClickChecked && tray.BoxIds.Contains(id))
            {
                await ClickDiceBox(board, id);
            }
            return;
        }
        if (!_diceClickChecked && tray.Feed.Boxes.LastOrDefault() is { } newest && Left(newest) >= 2)
        {
            await Frames(3);
            var id = newest.Id;
            if (tray.BesideId != id)
            {
                CheckTrayInside(board, id);
            }
            await ClickDiceBox(board, id);
            return;
        }
        if (!_diceFadeChecked && _diceClickChecked)
        {
            _diceFadeChecked = true;
            var id = tray.BoxIds[^1];
            var box = tray.Feed.Boxes.Single(b => b.Id == id);
            var updated = box.Updated;
            var start = DiceTray.Now;
            var halfway = false;
            while (tray.BoxIds.Contains(id) && DiceTray.Now - start < 15)
            {
                updated = box.Updated;
                var alpha = tray.BoxAlpha(id);
                halfway |= alpha is > 0.05f and < 0.95f;
                SampleBeside(board);
                await Frames(1);
            }
            var gone = DiceTray.Now - updated;
            var seconds = tray.Feed.Seconds;
            Check("pvp-dice-fades", !tray.BoxIds.Contains(id) && halfway && gone >= seconds - 0.05 && gone <= seconds + 1.5,
                $"box {id} gone {gone:0.00} s after its last roll (setting {seconds} s); faded on the way: {halfway}");
            // Then Off: the boxes go at once, and the next rolls are not shown (they stay in the combat log).
            ((Main)_main).ChooseDice(3);
            await Frames(2);
            _diceOffShown = tray.Feed.Shown.Count;
            _diceOffLogDice = LogDiceCount();
        }
    }

    private bool _diceOffscreenChecked;
    private bool _trayInsideChecked;
    private int _besideSamples;
    private (int, Rect2)? _besideLast;
    private readonly List<string> _besideProblems = [];

    private void CheckTrayInside(BoardView board, int id)
    {
        if (_trayInsideChecked || board.Dice.BoxRect(id) is not { } rect)
        {
            return;
        }
        _trayInsideChecked = true;
        var field = new Rect2(Vector2.Zero, board.Size);
        Check("pvp-dice-tray-inside", field.Encloses(rect) && Math.Abs(rect.End.X - (board.Size.X - DiceTray.Margin - board.Dice.RightInset)) < 1 && Math.Abs(rect.End.Y - (board.Size.Y - DiceTray.Margin)) < 1,
            $"box {rect} in the battlefield {field}, bottom-right (log drawer inset {board.Dice.RightInset}); dice {string.Join(" / ", board.Dice.Feed.Boxes.Single(b => b.Id == id).Rows.Select(r => $"{string.Join(",", r.Roll.Faces)} {r.Roll.Result}"))}");
    }

    private async Task ClickDiceBox(BoardView board, int id)
    {
        _diceClickChecked = true;
        var tray = board.Dice;
        if (tray.BoxRect(id) is not { } rect)
        {
            return;
        }
        // The box never blocks the battlefield: the pointer over its dice is over the battlefield.
        // (The keyboard checks make the battlefield ignore the mouse; it takes the mouse again for this look, as in play.)
        var filter = board.MouseFilter;
        board.MouseFilter = Control.MouseFilterEnum.Stop;
        var body = board.GlobalPosition + rect.Position + new Vector2(rect.Size.X * 0.3f, rect.Size.Y * 0.6f);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = body, GlobalPosition = body });
        await Frames(3);
        var hovered = GetViewport().GuiGetHoveredControl();
        board.MouseFilter = filter;
        Check("pvp-dice-does-not-block-battlefield", hovered == board, $"pointer over box {id} at {body}: over {Describe(hovered)}");
        if (tray.CloseRect(id) is not { } close)
        {
            Check("pvp-dice-click-closes", false, $"box {id} has no close button");
            return;
        }
        var before = Section("LAST COMMAND");
        var selected = board.Selected?.Id;
        // The other window keeps playing: a new roll can move this box to the tray. Aim again until the ✕ stays put,
        // then press and release at once, so the click lands where the ✕ is.
        var at = board.GlobalPosition + close.GetCenter();
        for (var tries = 0; tries < 5; tries++)
        {
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            await Frames(2);
            if (tray.CloseRect(id) is not { } now)
            {
                break;
            }
            var still = board.GlobalPosition + now.GetCenter();
            if (still.IsEqualApprox(at))
            {
                break;
            }
            at = still;
        }
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at });
        }
        await Frames(4);
        Check("pvp-dice-click-closes", !tray.BoxIds.Contains(id) && Section("LAST COMMAND") == before && board.Selected?.Id == selected,
            $"box {id} {(tray.BoxIds.Contains(id) ? "still shown" : "closed")} by its ✕; nothing sent: {Section("LAST COMMAND") == before}; selection kept: {board.Selected?.Id == selected}");
    }

    // A box beside its model is inside the battlefield and covers none of what it had to avoid (the models in the roll,
    // labels, the tray, the action bar), checked against the labels where they are now.
    private void SampleBeside(BoardView board)
    {
        var tray = board.Dice;
        if (tray.BesideId is not { } id || tray.BoxRect(id) is not { } rect || board.Gliding)
        {
            _besideLast = null;
            return;
        }
        // Only a box that has stayed put since the last look: the tray places boxes once a frame, after the labels move.
        var stable = _besideLast == (id, rect);
        _besideLast = (id, rect);
        if (!stable)
        {
            return;
        }
        _besideSamples++;
        var now = board.ScreenLabelBoxes().Select(b => (b.Text, b.Box)).Concat(tray.LastAvoided.Select(r => ("avoided", r)));
        var hits = now.Where(b => b.Item2.Intersects(rect.Grow(-1))).Select(b => $"{b.Item1} {b.Item2}").ToList();
        if (!new Rect2(Vector2.Zero, board.Size).Encloses(rect) || hits.Count > 0)
        {
            _besideProblems.Add($"box {id} {rect} covers {string.Join(", ", hits.Take(3))}");
        }
    }

    // At the end of the match, in every window: each roll shown once, each equal to the dice its event has in the combat
    // log, and none from before this window first showed the match.
    private void DiceEndChecks(BoardView? board)
    {
        if (board is null || _main is not Main screen)
        {
            return;
        }
        var shown = board.Dice.Feed.Shown;
        var logged = new Dictionary<int, string>();
        foreach (var row in screen.LogRows)
        {
            var close = row.Full.IndexOf(']', StringComparison.Ordinal);
            var dice = row.Full.IndexOf("\n      Dice: ", StringComparison.Ordinal);
            if (row.Full.StartsWith('[') && close > 1 && dice >= 0 && int.TryParse(row.Full[1..close], System.Globalization.CultureInfo.InvariantCulture, out var seq))
            {
                logged[seq] = string.Join(",", LogFaces(row.Full[(dice + 13)..]));
            }
        }
        var problems = new List<string>();
        foreach (var row in shown)
        {
            var faces = string.Join(",", row.Roll.Faces);
            if (logged.TryGetValue(row.Seq, out var log) && log != faces)
            {
                problems.Add($"[{row.Seq}] shown {faces}, log {log}");
            }
            if (row.Seq <= board.ReplayedUpTo || board.Skipped.Any(r => row.Seq > r.From && row.Seq <= r.To))
            {
                problems.Add($"[{row.Seq}] shown though this window caught up on it without showing it");
            }
        }
        EffectEndCheck(board);
        if (_role == "gvt-a")
        {
            FrameTimeCheck(board);
            ShotSequenceCheck(board);
        }
        if (_role == "pvp-a")
        {
            MeleeSequenceCheck(board);
        }
        if (_role is "pvp-a" or "gvt-a")
        {
            CasualtySequenceCheck(board);
            BodiesCheck(board);
            BlastSequenceCheck(board);
        }
        var twice = shown.GroupBy(r => r.Seq).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        var compared = shown.Count(r => logged.ContainsKey(r.Seq));
        Check("pvp-dice-shown-once-as-logged", shown.Count > 0 && compared > 0 && problems.Count == 0 && twice.Count == 0,
            $"{shown.Count} rolls shown, {compared} compared with the log's dice, {logged.Count} in the log; shown twice: {string.Join(",", twice)}; {string.Join(" / ", problems.Take(5))}");
        if (_besideSamples > 0)
        {
            Check("pvp-dice-beside-model-clear", _besideProblems.Count == 0, $"{_besideSamples} looks at a box beside its model; {string.Join(" / ", _besideProblems.Take(4))}");
        }
        if (_diceStacks.Count > 0)
        {
            Check("pvp-dice-stacked", _diceStacks.All(s => s.EndsWith("in order", StringComparison.Ordinal)), string.Join(" / ", _diceStacks.Distinct().Take(6)));
        }
    }

    // Animation stage A1 (board-animation-resilience): a made-up update played through the battlefield (PlayForCheck; never
    // in play): one of this window's models glides 3" back to where the server has it (over 20 s), turning and leaning (stage
    // A2), while it shoots an enemy, which is
    // hit and flinches. While it plays, the model is drawn off its spot; selecting it redraws its nodes and pointing at it
    // marks it, and either way it stays where the glide has it, still leaning; once finished it faces the target, upright, and keeps that
    // facing when drawn again; the terrain and a model the update does not touch keep their nodes; the tracer is drawn. Finishing
    // at once (as a command sent does) puts both back on the server's positions with nothing left playing, and with
    // Animations Off the same shot plays nothing. Nothing is sent and the server's state is never touched.
    private async Task AnimationResilienceCheck(BoardView board)
    {
        // Start from a quiet battlefield in this window's own activation (the server sends nothing until it is asked). The
        // made-up update lasts 20 s, so a slow software-rendered frame (0.7 s seen on Linux) cannot end it before the
        // check looks; the check ends it itself with FinishAnimations. Anything that cut it short is named in the detail.
        await Until(() => !board.Gliding ? "idle" : null, 5, "check-idle");
        if (board.Scene is not { } scene || scene.Models.FirstOrDefault(m => m.Yours) is not { } mover
            || scene.Models.FirstOrDefault(m => !m.Yours) is not { } target)
        {
            Check("board-animation-resilience", false, "no model of each seat on the battlefield");
            return;
        }
        var selected = board.Selected?.Id;
        var far = scene.Models.Where(m => m.Id != mover.Id && m.Id != target.Id && m.Id != selected)
            .OrderByDescending(m => Math.Abs(m.X - mover.X) + Math.Abs(m.Y - mover.Y)).FirstOrDefault();
        if (far is null)
        {
            Check("board-animation-resilience", false, "no third model to keep its nodes");
            return;
        }
        // Plain frames: Frames and Until wait for the battlefield to stop animating, which this check must not do.
        async Task Step(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        float Off(Rules.Core.State.ModelId id, ModelShape at) => board.DrawnAt(id) is { } d ? new Vector2((float)at.X, (float)at.Y).DistanceTo(d) : -1;
        var terrain = board.TerrainBuilds;
        var farNodes = board.NodeIdsOf(far.Id).ToList();
        var tracers = board.TracersDrawn;
        var flinches = board.FlinchesStarted;
        var plan = new Choreography([],
        [
            new Beat(0, BeatKind.Glide, 0, 20.0, mover.Id, Motion: new Motion(mover.Id, [new TablePoint(mover.X, mover.Y)]), From: new TablePoint(mover.X + 3, mover.Y)),
            new Beat(0, BeatKind.MuzzleFlash, 0, Choreography.FlashSeconds, mover.Id, target.Id, Hit: true),
            new Beat(0, BeatKind.Tracer, Choreography.TracerDelay, Choreography.TracerSeconds, mover.Id, target.Id, Hit: true),
            new Beat(0, BeatKind.HitPuff, Choreography.ImpactAt, Choreography.HitPuffSeconds, target.Id, mover.Id, Hit: true),
            new Beat(0, BeatKind.Flinch, Choreography.ImpactAt, 20.0, target.Id, mover.Id, Hit: true),
            // Stage A2: it turns to face the target (over 20 s) and leans forward: a 20 s lean started 6 s before, so it is
            // fully tilted from the first frame (eased in over its first 30%) until 9 s from now, at any frame rate.
            new Beat(0, BeatKind.Turn, 0, 20.0, mover.Id, target.Id, Hit: true),
            new Beat(0, BeatKind.Lean, -6.0, 20.0, mover.Id, target.Id, Hit: true),
        ]);
        var wantedYaw = Mathf.Atan2((float)(target.X - mover.X), (float)(target.Y - mover.Y));
        static float AngleGap(float a, float b) => Math.Abs(Mathf.Wrap(a - b, -Mathf.Pi, Mathf.Pi));
        var finishedBefore = board.FinishedEarly.Count;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        board.PlayForCheck(plan);
        var playingAtOnce = board.Gliding;
        await Step(1);
        var firstLook = clock.ElapsedMilliseconds;
        var cutBy = string.Join(",", board.FinishedEarly.Skip(finishedBefore));
        var awayBefore = Off(mover.Id, mover);
        var moverNodes = board.NodeIdsOf(mover.Id).ToList();
        board.Select(selected == mover.Id ? null : mover.Id);
        await Step(1);
        var redrawn = !board.NodeIdsOf(mover.Id).SequenceEqual(moverNodes);
        var awayAfter = Off(mover.Id, mover);
        var leanAfterSelect = board.FacingOf(mover.Id)?.Lean ?? 0;
        // Pointing at it (hovered: a ring and a larger id, not a redraw) keeps its glide and lean.
        var filter = board.MouseFilter;
        board.MouseFilter = Control.MouseFilterEnum.Stop;
        var hoverNodes = board.NodeIdsOf(mover.Id).ToList();
        var hovered = false;
        if (board.ScreenOf(mover.X, mover.Y, mover.Standing + 0.6) is { } local)
        {
            var global = board.GetGlobalTransformWithCanvas() * local;
            for (var i = 0; i < 30 && board.Hovered?.Id != mover.Id; i++)
            {
                Input.ParseInputEvent(new InputEventMouseMotion { Position = global, GlobalPosition = global });
                await Step(1);
            }
            await Step(1);
            hovered = board.Hovered?.Id == mover.Id;
        }
        var hoverRedrawn = !board.NodeIdsOf(mover.Id).SequenceEqual(hoverNodes);
        var awayHovered = Off(mover.Id, mover);
        var leanHovered = board.FacingOf(mover.Id)?.Lean ?? 0;
        board.MouseFilter = filter;
        for (var i = 0; i < 60 && !(board.TracersDrawn > tracers && board.FlinchesStarted > flinches); i++)
        {
            await Step(1);
        }
        var tracerDrawn = board.TracersDrawn > tracers && board.FlinchesStarted > flinches;
        var farKept = board.NodeIdsOf(far.Id).SequenceEqual(farNodes) && farNodes.Count > 0;
        var terrainKept = board.TerrainBuilds == terrain;
        var playing = board.Gliding;
        board.FinishAnimations();
        await Step(1);
        var moverRest = Off(mover.Id, mover);
        var targetRest = Off(target.Id, target);
        // Finished: it faces the target, upright; drawn again (selected), it still faces the target.
        var faced = board.FacingOf(mover.Id);
        var facingNodes = board.NodeIdsOf(mover.Id).ToList();
        board.Select(board.Selected?.Id == mover.Id ? target.Id : mover.Id);
        await Step(1);
        var facedAgain = board.FacingOf(mover.Id);
        var facingKept = !board.NodeIdsOf(mover.Id).SequenceEqual(facingNodes) && faced is { } f && facedAgain is { } g
            && AngleGap(f.Yaw, wantedYaw) < 0.02f && AngleGap(f.Wanted, wantedYaw) < 0.02f && Math.Abs(f.Lean) < 0.001f
            && AngleGap(g.Yaw, wantedYaw) < 0.02f && Math.Abs(g.Lean) < 0.001f;
        var finished = !board.Gliding && moverRest is >= 0 and < 0.01f && targetRest is >= 0 and < 0.01f;
        var speed = board.Animation;
        board.Animation = AnimationSpeed.Off;
        var offTracers = board.TracersDrawn;
        var shot = new LogLine(0, "", null, Models: [mover.Id, target.Id]) { Effects = [new(EffectKind.MuzzleFlash, mover.Id), new(EffectKind.HitPuff, target.Id)] };
        board.PlayForCheck(Choreography.Of([shot], _ => null, board.Animation));
        await Step(2);
        var offQuiet = !board.Gliding && board.TracersDrawn == offTracers;
        board.Animation = speed;
        board.Select(selected);
        await Frames(1);
        Check("board-animation-resilience", awayBefore > 0.5f && redrawn && awayAfter > 0.3f && leanAfterSelect > 0.1f
            && hovered && awayHovered > 0.3f && leanHovered > 0.1f && facingKept && tracerDrawn && cutBy.Length == 0 && farKept && terrainKept && playing && finished && offQuiet,
            $"{mover.Id.Value} drawn {awayBefore:0.00}\" off its spot; selected: nodes redrawn {redrawn}, still {awayAfter:0.00}\" off, leaning {leanAfterSelect:0.000} rad; "
            + $"hovered {hovered}: nodes redrawn {hoverRedrawn}, still {awayHovered:0.00}\" off, leaning {leanHovered:0.000} rad; finished facing {faced} (wanted yaw {wantedYaw:0.000}), drawn again {facedAgain}: kept {facingKept}; tracer and flinch drawn {tracerDrawn}; "
            + $"{far.Id.Value} kept its nodes {farKept}; terrain builds {terrain} -> {board.TerrainBuilds}; playing {playing}; finished at once: {moverRest:0.000}\" and {targetRest:0.000}\" "
            + $"from the server's spots, still playing {board.Gliding}; Off plays nothing {offQuiet}; playing right after PlayForCheck {playingAtOnce}, cut short by [{cutBy}], first look after {firstLook} ms");
    }

    // Animation stage A2 (board-melee-sequence, optional: only when the match had blows in melee): every blow this window
    // saw live came due as a strike once (drawn, or shown at once when a command was sent meanwhile), there was at least a
    // lunge per blow (charges that reach add theirs), attackers turned to their targets, and nothing is still playing.
    private void MeleeSequenceCheck(BoardView board)
    {
        var blows = board.EffectLines.Count(l => !l.Replayed && l.Count == 1);
        if (blows == 0)
        {
            return;
        }
        Check("board-melee-sequence", board.StrikeBeats == blows && board.LungesStarted >= blows && board.TurnsStarted > 0 && !board.Gliding,
            $"{blows} blows seen live, {board.StrikeBeats} strikes, {board.LungesStarted} lunges, {board.TurnsStarted} turns, {board.LeansStarted} charge leans, "
            + $"{board.ImpactBeats} charge impacts, {board.FlinchesStarted} flinches; still playing: {board.Gliding}");
    }

    // Animation stage A3 (board-casualty-resilience): a made-up update played through the battlefield (PlayForCheck; never
    // in play; nothing is sent and the server's state is never touched). One of this window's models falls (a 20 s fall
    // already 70% through), an enemy rises (half way), and another enemy is drawn as an Out of Action figure going. While it
    // plays, the falling and rising figures are tipped and the casualty figure shows; selecting the faller redraws its
    // nodes and it stays tipped; the terrain and an untouched model keep their nodes. Finishing at once (as a command sent
    // does) puts both upright (the server has them standing), frees the casualty figure and holds no model standing, and
    // with Animations Off the same fall plays nothing.
    private async Task CasualtyResilienceCheck(BoardView board)
    {
        await Until(() => !board.Gliding ? "idle" : null, 5, "casualty-idle");
        async Task Step(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        var standing = board.Scene?.Models.Where(m => m.Status == Rules.Core.State.ModelStatus.Standing).ToList() ?? [];
        var faller = standing.FirstOrDefault(m => m.Yours);
        var enemies = standing.Where(m => !m.Yours).ToList();
        if (faller is null || enemies.Count < 2)
        {
            Check("board-casualty-resilience", false, $"needs a standing model of this window and two standing enemies: {standing.Count} standing");
            return;
        }
        var riser = enemies[0];
        var casualty = enemies[1];
        var selected = board.Selected?.Id;
        var untouched = board.Scene!.Models.FirstOrDefault(m => m.Id != faller.Id && m.Id != riser.Id && m.Id != casualty.Id && m.Id != selected);
        var untouchedNodes = untouched is null ? [] : board.NodeIdsOf(untouched.Id).ToList();
        var terrain = board.TerrainBuilds;
        var finishedBefore = board.FinishedEarly.Count;
        var plan = new Choreography([],
        [
            new Beat(0, BeatKind.Fall, -14.0, 20.0, faller.Id, riser.Id),
            new Beat(0, BeatKind.Rise, -10.0, 20.0, riser.Id),
            new Beat(0, BeatKind.Casualty, 0, 20.0, casualty.Id, faller.Id, Hit: true),
        ]);
        board.PlayForCheck(plan);
        await Step(1);
        var fallTilt = board.TiltOf(faller.Id)?.Tilt ?? -1;
        var riseTilt = board.TiltOf(riser.Id)?.Tilt ?? -1;
        var ghosts = board.CasualtyNodes;
        var fallerNodes = board.NodeIdsOf(faller.Id).ToList();
        board.Select(selected == faller.Id ? riser.Id : faller.Id);
        await Step(1);
        var redrawn = !board.NodeIdsOf(faller.Id).SequenceEqual(fallerNodes);
        var fallTiltAfter = board.TiltOf(faller.Id)?.Tilt ?? -1;
        var untouchedKept = untouched is null || board.NodeIdsOf(untouched.Id).SequenceEqual(untouchedNodes);
        var terrainKept = board.TerrainBuilds == terrain;
        var playing = board.Gliding;
        var cutBy = string.Join(",", board.FinishedEarly.Skip(finishedBefore));
        board.FinishAnimations();
        await Step(1);
        var fallerAfter = board.TiltOf(faller.Id);
        var riserAfter = board.TiltOf(riser.Id);
        var upright = fallerAfter is { } fa && riserAfter is { } ra && fa.Tilt < 0.01f && ra.Tilt < 0.01f && Math.Abs(fa.Scale - 1) < 0.01f && Math.Abs(ra.Scale - 1) < 0.01f;
        var cleaned = board.CasualtyNodes == 0 && board.GhostsShowing == 0 && board.HeldStanding == 0 && !board.Gliding;
        // Stage A5, bodies (2026-11-23): half way through its last phase the casualty figure is half darkened towards a
        // body and its base half faded (its own material copies), and the model it was copied from is still drawn whole.
        var fallPart = 20 * Choreography.FallSeconds / (Choreography.FallSeconds + Choreography.SinkSeconds);
        board.PlayForCheck(new Choreography([], [new Beat(0, BeatKind.Casualty, -(fallPart + (20 - fallPart) / 2), 20, casualty.Id, faller.Id, Hit: true)]));
        await Step(1);
        var look = board.CasualtyLook;
        var sourceFade = board.FigureFade(casualty.Id);
        var fadesOk = look is { } lk && lk.Shade < 1f && lk.Shade > BoardView.BodyShade && lk.BaseAlpha is > 0.3f and < 0.7f && sourceFade is null or 1f;
        board.FinishAnimations();
        await Step(1);
        fadesOk &= board.CasualtyNodes == 0;
        var speed = board.Animation;
        board.Animation = AnimationSpeed.Off;
        var down = new LogLine(0, "", null, Models: [riser.Id, faller.Id])
        {
            Changes = [new StatusChange(faller.Id, Rules.Core.State.ModelStatus.Standing, Rules.Core.State.ModelStatus.Down)],
        };
        board.PlayForCheck(Choreography.Of([down], _ => null, board.Animation));
        await Step(2);
        var offQuiet = !board.Gliding && board.TiltOf(faller.Id) is { Tilt: < 0.01f } && board.CasualtyNodes == 0;
        board.Animation = speed;
        board.Select(selected);
        await Frames(1);
        Check("board-casualty-resilience", fallTilt is > 0.3f and < 1.5f && riseTilt is > 0.1f and < 1.5f && ghosts == 1 && redrawn && fallTiltAfter > 0.3f
            && untouchedKept && terrainKept && playing && cutBy.Length == 0 && upright && cleaned && fadesOk && offQuiet,
            $"{faller.Id.Value} falling, tipped {fallTilt:0.00} rad; {riser.Id.Value} rising, tipped {riseTilt:0.00} rad; casualty figures {ghosts}; "
            + $"selected: nodes redrawn {redrawn}, still tipped {fallTiltAfter:0.00} rad; {untouched?.Id.Value ?? "no other model"} kept its nodes {untouchedKept}; "
            + $"terrain builds {terrain} -> {board.TerrainBuilds}; playing {playing}, cut short by [{cutBy}]; finished at once: {faller.Id.Value} {fallerAfter}, "
            + $"{riser.Id.Value} {riserAfter}, upright {upright}; casualty figures left {board.CasualtyNodes}, held standing {board.HeldStanding}, still playing {board.Gliding}; "
            + $"half way: casualty figure (shade, base alpha) {look}, its model's own figure fade {sourceFade}: {fadesOk}; Off plays nothing {offQuiet}");
    }

    // Audit item B2 (board-casualty-mid-move): a model put Out of Action during its own move goes where the server halted
    // it. The update is laid out by Choreography.Of from lines shaped as the client builds them from the server's events
    // for a move halted by a live Mine Marker: the move's Motion ends at the halt (Motions.Cut) and the mine's line names
    // the status change with the server's last place for the model (StatusChange.At, the halt). It is played through the
    // battlefield (PlayForCheck; nothing is sent, the server's state is untouched), stretched 20 times and started at a
    // chosen moment so a slow software frame cannot move it on. Before the move starts the casualty figure stands where the
    // model starts; half way it is on the way, exactly where the model's own glide draws the model, still upright; half way
    // through its fall it is at the halt and tipping. Finishing at once half way along frees it and leaves nothing playing,
    // the model drawn where the server has it; with Animations Off no casualty figure is drawn.
    private async Task CasualtyMidMoveCheck(BoardView board)
    {
        await Until(() => !board.Gliding ? "idle" : null, 5, "mid-move-idle");
        async Task Step(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        var scene = board.Scene;
        var mover = scene?.Models.FirstOrDefault(m => m.Status == Rules.Core.State.ModelStatus.Standing && m.Id != board.Selected?.Id);
        if (scene is null || mover is null)
        {
            Check("board-casualty-mid-move", false, "needs a standing model on the table");
            return;
        }
        var start = new TablePoint(mover.X, mover.Y);
        var (cx, cy) = (scene.Width / 2 - mover.X, scene.Depth / 2 - mover.Y);
        var away = Math.Sqrt(cx * cx + cy * cy);
        var halt = away < 0.5 ? new TablePoint(mover.X + 3, mover.Y) : new TablePoint(mover.X + 3 * cx / away, mover.Y + 3 * cy / away);
        var move = new LogLine(0, "", null, Motion: new Motion(mover.Id, [halt]), Models: [mover.Id]);
        var mined = new LogLine(0, "", null, Models: [mover.Id])
        {
            Changes = [new StatusChange(mover.Id, Rules.Core.State.ModelStatus.Standing, Rules.Core.State.ModelStatus.OutOfAction, halt)],
        };
        var plan = Choreography.Of([move, mined], id => id == mover.Id ? start : null);
        var glide = plan.Beats.FirstOrDefault(b => b.Kind == BeatKind.Glide);
        var casualty = plan.Beats.FirstOrDefault(b => b.Kind == BeatKind.Casualty);
        if (glide is null || casualty is null)
        {
            Check("board-casualty-mid-move", false, $"the plan has no glide or no casualty: {string.Join(" ", plan.Beats.Select(b => b.Kind))}");
            return;
        }
        const double k = 20;
        // The update's beats (no lines: nothing for the dice tray), stretched k times, with `now` at the moment given.
        Choreography At(double moment) => new([], [.. plan.Beats.Select(b => b with { Start = b.Start * k - moment, Seconds = b.Seconds * k })]);
        double Flat(Vector3 a, TablePoint p) => Math.Sqrt((a.X - p.X) * (a.X - p.X) + (a.Z - p.Y) * (a.Z - p.Y));
        var riding = board.CasualtiesRiding;
        var terrain = board.TerrainBuilds;

        board.PlayForCheck(At(-5));
        await Step(1);
        var waiting = board.CasualtyOf(mover.Id);
        var waitsAtStart = waiting is { } w && Flat(w.At, start) < 0.05 && w.Tilt < 0.05f;
        board.FinishAnimations();
        await Step(1);

        var ghostWalks = board.GhostWalkFrames;
        board.PlayForCheck(At((glide.Start + glide.Seconds / 2) * k));
        await Step(1);
        var half = board.CasualtyOf(mover.Id);
        // Walk cycle (2026-11-26): a casualty figure with a skeleton walks its move (a figure without one glides).
        var walksIt = board.GhostWalkFrames > ghostWalks || !board.CasualtyHasSkeleton(mover.Id);
        var drawn = board.DrawnAt(mover.Id);
        var length = Math.Sqrt((halt.X - start.X) * (halt.X - start.X) + (halt.Y - start.Y) * (halt.Y - start.Y));
        var onTheWay = half is { } h && Flat(h.At, start) > 0.3 && Flat(h.At, halt) > 0.3 && Math.Abs(Flat(h.At, start) + Flat(h.At, halt) - length) < 0.05 && h.Tilt < 0.05f;
        var withItsGlide = half is { } hg && drawn is { } d && Math.Abs(hg.At.X - d.X) < 0.05 && Math.Abs(hg.At.Z - d.Y) < 0.05;
        var playing = board.Gliding;
        board.FinishAnimations();
        await Step(1);
        var cleaned = board.CasualtyNodes == 0 && board.GhostsShowing == 0 && !board.Gliding
            && board.DrawnAt(mover.Id) is { } back && Math.Abs(back.X - mover.X) < 0.01 && Math.Abs(back.Y - mover.Y) < 0.01;

        board.PlayForCheck(At((casualty.Start + Choreography.FallSeconds / 2) * k));
        await Step(1);
        var falling = board.CasualtyOf(mover.Id);
        var fallsAtHalt = falling is { } f && Flat(f.At, halt) < 0.05 && f.Tilt is > 0.1f and < 1.5f;
        board.FinishAnimations();
        await Step(1);
        var rode = board.CasualtiesRiding - riding;

        var speed = board.Animation;
        board.Animation = AnimationSpeed.Off;
        board.PlayForCheck(Choreography.Of([move, mined], id => id == mover.Id ? start : null, AnimationSpeed.Off));
        await Step(2);
        var offQuiet = board.CasualtyNodes == 0 && !board.Gliding;
        board.Animation = speed;
        await Frames(1);
        Check("board-casualty-mid-move", walksIt && waitsAtStart && onTheWay && withItsGlide && playing && cleaned && fallsAtHalt && rode == 3 && offQuiet && board.TerrainBuilds == terrain,
            $"{mover.Id.Value} from ({start.X:0.00}, {start.Y:0.00}) halted at ({halt.X:0.00}, {halt.Y:0.00}); before the move: {waiting} at the start {waitsAtStart}; "
            + $"half way: {half}, on the way {onTheWay}, where its glide draws the model ({drawn}) {withItsGlide}; finished at once half way: none left and the model "
            + $"where the server has it {cleaned}; half way through the fall: {falling} at the halt {fallsAtHalt}; travelled first {rode} of 3; Off draws none {offQuiet}; "
            + $"terrain builds {terrain} -> {board.TerrainBuilds}; walked its move {walksIt}");
    }

    // Audit item T1 (board-fast-effects): in Fast, a shot's flash and hit puff, a miss's dirt, a blow's sparks and a
    // charge's impact dust are drawn as long as their beat lasts (half of Full) instead of their full length. Each
    // update is laid out by Choreography.Of from made-up lines shaped as the client's (a hit and a miss between two
    // models on the table, a blow and a charge that reaches) and played through the battlefield (PlayForCheck; nothing
    // is sent, the server's state is untouched) once in Full and once in Fast. Each set-length effect was drawn for its
    // Full length in Full and half of it in Fast; the battlefield is clear sooner in Fast than in Full; finishing a Fast
    // update at once still leaves it clear within a moment; with Animations Off nothing is drawn.
    private async Task FastEffectsCheck(BoardView board)
    {
        await Until(() => !board.Gliding && board.EffectsShowing == 0 ? "idle" : null, 5, "fast-idle");
        var models = board.Scene?.Models.Where(m => m.Status == Rules.Core.State.ModelStatus.Standing).ToList() ?? [];
        if (models.Count < 2)
        {
            Check("board-fast-effects", false, $"needs two standing models: {models.Count}");
            return;
        }
        var (a, b) = (models[0], models[1]);
        LogLine Shot(bool hit) => new(0, "", null, Models: [a.Id, b.Id])
        {
            Effects = [new(EffectKind.MuzzleFlash, a.Id), new(hit ? EffectKind.HitPuff : EffectKind.DirtPuff, b.Id)],
        };
        var blow = new LogLine(0, "", null, Models: [a.Id, b.Id]) { Effects = [new(EffectKind.HitPuff, b.Id)] };
        var charge = new LogLine(0, "", null, Motion: new Motion(a.Id, [new TablePoint(a.X, a.Y)], b.Id, true), Models: [a.Id]);
        var updates = new[] { ("hit", new[] { Shot(true) }), ("miss", new[] { Shot(false) }), ("blow", new[] { blow }), ("charge", new[] { charge }) };
        TablePoint Drawn(Client.Core.ModelShape m) => new(m.X, m.Y);
        // Where the charge starts: 3" back from the target, so it glides in and reaches.
        var back = new TablePoint(b.X + (a.X - b.X) * 3 / Math.Max(0.1, Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y))), b.Y + (a.Y - b.Y) * 3 / Math.Max(0.1, Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y))));
        Func<Rules.Core.State.ModelId, TablePoint?> at = id => id == a.Id ? back : id == b.Id ? Drawn(b) : null;
        var speed = board.Animation;
        var lengths = new Dictionary<(string, AnimationSpeed), List<float>>();
        var clear = new Dictionary<(string, AnimationSpeed), double>();
        var problems = new List<string>();
        foreach (var mode in new[] { AnimationSpeed.Full, AnimationSpeed.Fast })
        {
            board.Animation = mode;
            foreach (var (name, lines) in updates)
            {
                var plan = Choreography.Of(lines, at, mode);
                var kinds = plan.Beats.Where(x => Choreography.FullSeconds(x.Kind) is not null).ToList();
                board.EffectLengths.Clear();
                var started = Time.GetTicksMsec();
                board.PlayForCheck(plan);
                // Each set-length effect, as it comes due: how long it was drawn for.
                for (var i = 0; i < 600 && (board.Gliding || board.EffectsShowing > 0); i++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                var drawn = board.EffectLengths.ToList();
                clear[(name, mode)] = (Time.GetTicksMsec() - started) / 1000.0;
                lengths[(name, mode)] = drawn;
                var wanted = kinds.Select(x => (float)(Choreography.FullSeconds(x.Kind)!.Value * (x.Kind == BeatKind.MuzzleFlash ? 2 : 1) * (mode == AnimationSpeed.Fast ? 0.5 : 1))).ToList();
                if (drawn.Count != wanted.Count || drawn.Zip(wanted).Any(p => Math.Abs(p.First - p.Second) > 0.01f))
                {
                    problems.Add($"{name} {mode}: drawn [{string.Join(" ", drawn.Select(d => d.ToString("0.00")))}] wanted [{string.Join(" ", wanted.Select(w => w.ToString("0.00")))}]");
                }
            }
        }
        // Interrupted: a Fast hit finished at once while its effects show (from its flash on): clear within a moment.
        board.Animation = AnimationSpeed.Fast;
        board.PlayForCheck(Choreography.Of([Shot(true)], at, AnimationSpeed.Fast));
        for (var i = 0; i < 240 && board.EffectsShowing == 0; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        var showingAtCut = board.EffectsShowing;
        board.FinishAnimations();
        var cut = Time.GetTicksMsec();
        for (var i = 0; i < 240 && (board.Gliding || board.EffectsShowing > 0); i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        var cutClear = (Time.GetTicksMsec() - cut) / 1000.0;
        var cutOk = showingAtCut > 0 && !board.Gliding && board.EffectsShowing == 0 && cutClear < 1.5;
        // Off: nothing drawn.
        board.Animation = AnimationSpeed.Off;
        var offBefore = board.EffectsShowing;
        board.PlayForCheck(Choreography.Of([Shot(true), blow], at, AnimationSpeed.Off));
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var offQuiet = board.EffectsShowing == offBefore && board.EffectsShowing == 0;
        board.Animation = speed;
        board.FinishAnimations();
        await Frames(1);
        var sooner = updates.All(u => clear[(u.Item1, AnimationSpeed.Fast)] < clear[(u.Item1, AnimationSpeed.Full)]);
        Check("board-fast-effects", problems.Count == 0 && sooner && cutOk && offQuiet,
            string.Join("; ", updates.Select(u => $"{u.Item1}: Full [{string.Join(" ", lengths[(u.Item1, AnimationSpeed.Full)].Select(d => d.ToString("0.00")))}] s, clear {clear[(u.Item1, AnimationSpeed.Full)]:0.00} s; "
                + $"Fast [{string.Join(" ", lengths[(u.Item1, AnimationSpeed.Fast)].Select(d => d.ToString("0.00")))}] s, clear {clear[(u.Item1, AnimationSpeed.Fast)]:0.00} s"))
            + $"; Fast clears sooner {sooner}; a Fast hit finished at once with {showingAtCut} effect squares showing clear in {cutClear:0.00} s {cutOk}; Off draws nothing {offQuiet}"
            + (problems.Count == 0 ? "" : "; " + string.Join(" | ", problems)));
    }

    // Bodies (board-bodies, optional: only when the match put models Out of Action; Jason, 2026-11-23: "bodies lay on the
    // ground, not disappear"): at the end of a real match every model Out of Action has exactly one body, lying (tipped
    // about 90 degrees), darkened, without its base, at the last place the server's table had it, and no body stands for
    // a model on the table. Then the bodies are drawn again directly (as with Animations Off, a catch-up or a rejoin,
    // where no casualty figure plays) and each lies at the same place, as tipped and as dark as before.
    private void BodiesCheck(BoardView board)
    {
        if (board.Scene is not { Fallen.Count: > 0 } scene)
        {
            return;
        }
        var problems = new List<string>();
        var looks = new Dictionary<Rules.Core.State.ModelId, (Vector3 At, float Tilt, float Shade, bool BaseShown, float Fade, bool Pool, Vector3 Lies)>();
        foreach (var fallen in scene.Fallen)
        {
            if (board.BodyLook(fallen.Id) is not { } look)
            {
                problems.Add($"{fallen.Id.Value}: no body");
                continue;
            }
            looks[fallen.Id] = look;
            // Body polish: a blood pool under it, and drawn see-through exactly while a model on the table stands on it.
            // (Where the body lies: a ragdoll thrown by a hit lies off its place, 2026-11-24.)
            var underfoot = scene.Models.Any(m => Math.Sqrt((m.X - look.Lies.X) * (m.X - look.Lies.X) + (m.Y - look.Lies.Z) * (m.Y - look.Lies.Z)) < m.Radius + fallen.Radius * 0.7);
            // (2026-11-26, Windows run: a body slumped over a sandbag ring lay with its trunk 0.76 rad over and its hips
            // 0.66" up, leaning on the bags' side: since the terrain-aware ragdoll of 2026-11-25 a body may slump against cover.
            // Lying flat, or slumped: a joint on what is under it, its neck or head propped on something raised, the trunk
            // well over.)
            var support = board.BodySupport(fallen.Id);
            var down = look.Tilt is >= 1.2f and <= 2.6f || (support is { Lowest: < 0.3f, Propped: true } && look.Tilt is >= 0.5f and <= 2.6f);
            if (new Vector2(look.At.X - (float)fallen.X, look.At.Z - (float)fallen.Y).Length() > 0.01f || !down || look.BaseShown
                || Math.Abs(look.Shade - BoardView.BodyShade) > 0.02f || !look.Pool || Math.Abs(look.Fade - (underfoot ? BoardView.BodyUnderfoot : 1f)) > 0.01f)
            {
                problems.Add($"{fallen.Id.Value}: {look}, support {(support is { } su ? $"lowest joint {su.Lowest:0.00}\" up, propped {su.Propped}" : "?")}, Down before {board.BodyHistory(fallen.Id).WasDown}, bases beside {board.BodyHistory(fallen.Id).Beside} (wanted at ({fallen.X:0.00}, {fallen.Y:0.00}), lying (tilt 1.2 to 2.6, or slumped on cover: a joint within 0.3\", neck or head propped, tilt from 0.5), shade {BoardView.BodyShade}, no base, a pool, fade {(underfoot ? BoardView.BodyUnderfoot : 1f)})");
            }
        }
        var extra = board.Bodies.Where(id => scene.Fallen.All(f => f.Id != id)).Select(id => id.Value).ToList();
        var laidBefore = board.BodiesLaid;
        board.RelayBodies();
        var redrawn = 0;
        foreach (var (id, was) in looks)
        {
            if (board.BodyLook(id) is { } now && now.At.DistanceTo(was.At) < 0.01f && Math.Abs(now.Tilt - was.Tilt) < 0.05f && Math.Abs(now.Shade - was.Shade) < 0.02f && !now.BaseShown && now.Pool && Math.Abs(now.Fade - was.Fade) < 0.01f)
            {
                redrawn++;
            }
            else
            {
                problems.Add($"{id.Value} drawn directly: {board.BodyLook(id)} (was {was})");
            }
        }
        Check("board-bodies", problems.Count == 0 && extra.Count == 0 && board.Bodies.Count == scene.Fallen.Count && board.BodiesLaid - laidBefore == looks.Count,
            $"{scene.Fallen.Count} models Out of Action, {board.Bodies.Count} bodies; bodies of models on the table [{string.Join(",", extra)}]; "
            + $"drawn directly again {redrawn} of {looks.Count} alike; {string.Join(" | ", problems.Take(4))}");
    }

    // Animation stage A3 (board-casualty-sequence, optional: only when the match took models Down, stood them up or put
    // them Out of Action while this window watched): every such change seen live started its fall, rise or going figure,
    // and at the end no casualty figure is left and no model is still drawn standing until its fall.
    private void CasualtySequenceCheck(BoardView board)
    {
        var changes = board.StatusLines.Where(l => !l.Replayed).Sum(l => l.Count);
        if (changes == 0)
        {
            return;
        }
        var started = board.FallsStarted + board.RisesStarted + board.CasualtiesStarted;
        Check("board-casualty-sequence", started == changes && board.CasualtyNodes == 0 && board.GhostsShowing == 0 && board.HeldStanding == 0 && !board.Gliding,
            $"{changes} status changes seen live; {board.FallsStarted} falls, {board.RisesStarted} rises, {board.CasualtiesStarted} going figures "
            + $"({board.GhostsFreed} freed); casualty figures left {board.CasualtyNodes}, held standing {board.HeldStanding}, still playing {board.Gliding}");
    }

    // Animation stage A4 (board-blast-effects): a made-up update played through the battlefield (PlayForCheck; never in
    // play; nothing is sent and the server's state is never touched): one of this window's models lobs a grenade at an
    // enemy, a weapon's blast, a mine and a Martyrdom Device go off at three points between them, an attack scatters from
    // the first point to the second with dust where it fell, and the enemy gets SHRAPNEL, GAS and FIRE bursts (each over
    // 20 s, so a slow frame cannot end them). While it plays, the grenade flies from the thrower's hand to the enemy, the
    // last explosion is at its point and radius, every burst is drawn, no more than MaxEffects squares show, and the
    // terrain and an untouched model keep their nodes; each explosion draws its blast ring (stage A5). Finishing at once
    // (as a command sent does) hurries every effect to its end, leaving nothing showing a moment later; with Animations
    // Off the same explosions and bursts play nothing.
    private async Task BlastEffectsCheck(BoardView board)
    {
        await Until(() => !board.Gliding && board.EffectsShowing == 0 ? "idle" : null, 5, "blast-idle");
        async Task Step(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        if (board.Scene is not { } scene || scene.Models.FirstOrDefault(m => m.Yours) is not { } thrower
            || scene.Models.FirstOrDefault(m => !m.Yours) is not { } enemy)
        {
            Check("board-blast-effects", false, "no model of each seat on the battlefield");
            return;
        }
        var selected = board.Selected?.Id;
        var untouched = scene.Models.FirstOrDefault(m => m.Id != thrower.Id && m.Id != enemy.Id && m.Id != selected);
        var untouchedNodes = untouched is null ? [] : board.NodeIdsOf(untouched.Id).ToList();
        var terrain = board.TerrainBuilds;
        TablePoint Between(double f) => new(thrower.X + (enemy.X - thrower.X) * f, thrower.Y + (enemy.Y - thrower.Y) * f);
        var (p1, p2, p3) = (Between(0.3), Between(0.5), Between(0.7));
        var (lobs, explosions, markers, stopped, rings) = (board.LobsDrawn, board.ExplosionsDrawn, board.MarkersDrawn, board.EffectsStopped, board.RingsDrawn);
        var plan = new Choreography([],
        [
            new Beat(0, BeatKind.Lob, 0, 20.0, thrower.Id, enemy.Id, Hit: true),
            new Beat(0, BeatKind.Explosion, 0, 20.0, thrower.Id, At: p1, Size: 2),
            new Beat(0, BeatKind.MineBlast, 0, 20.0, thrower.Id, At: p2, Size: 1),
            new Beat(0, BeatKind.MartyrBlast, 0, 20.0, thrower.Id, At: p3, Size: 3),
            new Beat(0, BeatKind.Scatter, 0, 20.0, thrower.Id, From: p1, At: p2, Size: 2),
            new Beat(0, BeatKind.Dust, 0, 20.0, thrower.Id, At: p1),
            new Beat(0, BeatKind.Shrapnel, 0, 20.0, enemy.Id),
            new Beat(0, BeatKind.Gas, 0, 20.0, enemy.Id),
            new Beat(0, BeatKind.Fire, 0, 20.0, enemy.Id),
        ]);
        board.PlayForCheck(plan);
        await Step(1);
        var showing = board.EffectsShowing;
        var lob = board.LastLob;
        var lobOk = board.LobsDrawn == lobs + 1 && lob is { } l && new Vector2(l.From.X, l.From.Z).DistanceTo(new Vector2((float)thrower.X, (float)thrower.Y)) < 0.05f
            && new Vector2(l.To.X, l.To.Z).DistanceTo(new Vector2((float)enemy.X, (float)enemy.Y)) < 0.05f;
        var last = board.LastExplosion;
        var blastOk = board.ExplosionsDrawn == explosions + 3 && last is { } x && x.Kind == BeatKind.MartyrBlast && Math.Abs(x.Radius - 3) < 0.001f
            && new Vector2(x.At.X, x.At.Z).DistanceTo(new Vector2((float)p3.X, (float)p3.Y)) < 0.01f;
        var markersOk = board.MarkersDrawn == markers + 3;
        // Stage A5: each explosion draws its blast ring, the last at its point with the server's radius.
        var ring = board.LastRing;
        var ringsOk = board.RingsDrawn == rings + 3 && ring is { } rg && Math.Abs(rg.Radius - 3) < 0.001f
            && new Vector2(rg.At.X, rg.At.Z).DistanceTo(new Vector2((float)p3.X, (float)p3.Y)) < 0.01f;
        var untouchedKept = untouched is null || board.NodeIdsOf(untouched.Id).SequenceEqual(untouchedNodes);
        var terrainKept = board.TerrainBuilds == terrain;
        // Stage A5: finishing at once hurries every effect to its end within BoardView.HurrySeconds (not cut off): the
        // battlefield is clear a moment later (within 2 s here, at the slow frames of software rendering).
        var clock = System.Diagnostics.Stopwatch.StartNew();
        board.FinishAnimations();
        while (board.EffectsShowing > 0 && clock.ElapsedMilliseconds < 4000)
        {
            await Step(1);
        }
        var settled = clock.ElapsedMilliseconds;
        var cleaned = board.EffectsShowing == 0 && board.EffectsStopped > stopped && !board.Gliding && settled <= 2000;
        var speed = board.Animation;
        board.Animation = AnimationSpeed.Off;
        var fx = new LogLine(0, "", null, Models: [thrower.Id, enemy.Id])
        {
            Fx = new BattleFx(false, null, [new BlastCue(BlastStyle.Weapon, p1, 2)], [new MarkerCue(enemy.Id, MarkerStyle.Gas)]),
        };
        board.PlayForCheck(Choreography.Of([fx], _ => null, board.Animation));
        await Step(2);
        var offQuiet = board.EffectsShowing == 0 && board.ExplosionsDrawn == explosions + 3 && !board.Gliding;
        board.Animation = speed;
        await Frames(1);
        Check("board-blast-effects", showing > 20 && showing <= BoardView.MaxEffects && lobOk && blastOk && markersOk && ringsOk && untouchedKept && terrainKept && cleaned && offQuiet,
            $"{showing} effect squares showing (at most {BoardView.MaxEffects}); grenade {lob} from {thrower.Id.Value} at ({thrower.X:0.0}, {thrower.Y:0.0}) to {enemy.Id.Value} at ({enemy.X:0.0}, {enemy.Y:0.0}): {lobOk}; "
            + $"explosions drawn {board.ExplosionsDrawn - explosions}, last {last} (wanted MartyrBlast at {p3}, radius 3): {blastOk}; marker bursts {board.MarkersDrawn - markers}; "
            + $"blast rings {board.RingsDrawn - rings}, last {ring}: {ringsOk}; {untouched?.Id.Value ?? "no other model"} kept its nodes {untouchedKept}; terrain builds {terrain} -> {board.TerrainBuilds}; "
            + $"finished at once: hurried {board.EffectsStopped - stopped}, clear after {settled} ms, showing {board.EffectsShowing}, still playing {board.Gliding}; Off plays nothing {offQuiet}");
    }

    // Animation stage A4 (board-blast-sequence, optional: only when the window saw explosions or marker bursts live):
    // every explosion and burst of an event seen live came due once (drawn, or shown at once by a command sent meanwhile),
    // and at the end nothing is still showing.
    private void BlastSequenceCheck(BoardView board)
    {
        var live = board.FxLines.Where(l => !l.Replayed).ToList();
        if (live.Count == 0)
        {
            return;
        }
        var (blasts, markers) = (live.Sum(l => l.Blasts), live.Sum(l => l.Markers));
        Check("board-blast-sequence", board.BlastBeats == blasts && board.MarkerBeats == markers && board.EffectsShowing == 0 && !board.Gliding,
            $"{live.Count} events seen live with {blasts} explosions and {markers} marker bursts; {board.BlastBeats} explosion and {board.MarkerBeats} burst beats came due "
            + $"({board.ExplosionsDrawn} explosions and {board.MarkersDrawn} bursts drawn, {board.LobsDrawn} grenades thrown); still showing {board.EffectsShowing}, playing {board.Gliding}");
    }

    // Animation stage A1 (board-shot-sequence): every shot this window saw live came due as a tracer beat, once (drawn, or
    // shown at once when a command was sent meanwhile), and some were drawn; the battlefield is no longer playing anything.
    private void ShotSequenceCheck(BoardView board)
    {
        var shots = board.EffectLines.Count(l => !l.Replayed && l.Count == 2);
        Check("board-shot-sequence", shots > 0 && board.TracerBeats == shots && board.TracersDrawn > 0 && !board.Gliding,
            $"{shots} shots seen live, {board.TracerBeats} tracer beats, {board.TracersDrawn} drawn (last {board.LastTracer}), {board.FlinchesStarted} flinches; still playing: {board.Gliding}");
    }

    // Animation stage A0 (board-frame-time): the battlefield's own time per frame, idle and while animating, and per server
    // update over a whole match, for comparing a change with the numbers before it (software rendering is slow, so the
    // numbers are compared on the same machine, never against a fixed limit). It fails only when nothing was measured.
    private void FrameTimeCheck(BoardView board)
    {
        var times = board.Times;
        Check("board-frame-time", times.IdleFrames > 0 && times.Shows > 0, times.ToString());
    }

    // Graphics stage G5 (event-effects): each shot and blow this window saw as it happened played its effects (a flash at
    // the shooter, a puff where the target was hit or missed), exactly once; events it caught up on (rejoin) played none.
    private void EffectEndCheck(BoardView board)
    {
        var problems = new List<string>();
        var played = board.EffectsPlayed.GroupBy(p => p.Seq).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (seq, count, replayed) in board.EffectLines)
        {
            var got = played.GetValueOrDefault(seq);
            if (replayed ? got != 0 : got != count)
            {
                problems.Add($"[{seq}] {(replayed ? "caught up" : "live")}: {got} played of {count}");
            }
        }
        var twice = board.EffectLines.GroupBy(l => l.Seq).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        var live = board.EffectLines.Count(l => !l.Replayed);
        Check("event-effects", live > 0 && problems.Count == 0 && twice.Count == 0,
            $"{board.EffectLines.Count} events with effects ({live} live, {board.EffectLines.Count - live} caught up), {board.EffectsPlayed.Count} effects played; taken in twice: {string.Join(",", twice)}; {string.Join(" / ", problems.Take(5))}");
    }

    // The faces the combat log lists for a roll: "rolled 5, 2, 6; kept ...", "D6 4", or a roll-off's rounds.
    private static List<int> LogFaces(string dice)
    {
        string part;
        if (dice.StartsWith("rolled ", StringComparison.Ordinal))
        {
            part = dice[7..dice.IndexOf(';')];
            return [.. part.Split(", ").Select(x => int.Parse(x, System.Globalization.CultureInfo.InvariantCulture))];
        }
        if (dice.StartsWith("D6 ", StringComparison.Ordinal))
        {
            return [int.Parse(dice[3..].Trim(), System.Globalization.CultureInfo.InvariantCulture)];
        }
        // "Seat One 3, Seat Two 3 (tie, rolled again); Seat One 2, Seat Two 5": the digit after each seat's name.
        var faces = new List<int>();
        for (var at = 0; (at = dice.IndexOf("Seat ", at, StringComparison.Ordinal)) >= 0; at += 5)
        {
            var space = dice.IndexOf(' ', at + 5);
            if (space > 0 && space + 1 < dice.Length && char.IsAsciiDigit(dice[space + 1]))
            {
                faces.Add(dice[space + 1] - '0');
            }
        }
        return faces;
    }

    private bool _combatMenuChecked;
    private bool _chargeButtonChecked;
    private bool _shootConfirmChecked;

    // Stage K6, battlefield UI 3 stage U1, in the pvp-a window: a click on the bar's Combat button opens the menu of
    // attacks beside the bar at once, before any target, titled with the friendly model that attacks: Shoot, Charge and
    // Fight, each enabled exactly when the rules open that action and accept at least one enemy as its target, a greyed one
    // with the rules' reason under it; nothing is sent (combat-menu). When Shoot is open on an enemy with no open charge:
    // Shoot, then a click on the enemy shows Confirm shoot beside it; one click on that sends (shoot-confirm-button). When
    // Charge is open: Charge, then a click on the enemy shows Confirm charge beside it, still sending nothing; one click
    // on that button sends the charge once, and the server's roll and move arrive (charge-confirm-button). True when this
    // step took the activation's action.
    private async Task<bool> CombatMenuStep(BoardView board)
    {
        var interaction = board.Interaction;
        var state = interaction.PreviewState;
        if (Hint() is null || !interaction.BarOffered.Contains(InteractionMode.Combat) || state.ActiveModel is not { } me || interaction.Pending is not null)
        {
            return false;
        }
        // Proposal P1: open the card (and let it lay out) first, so reading it later does not move the action bar and
        // the combat menu after their positions were taken.
        _ = Opened;
        await Frames(3);
        var seat = state.FindModel(me)!.Seat;
        bool Open(InteractionMode mode, Rules.Core.State.ModelId target, out string? why)
        {
            var kind = mode switch { InteractionMode.Shoot => PreviewKind.Shoot, InteractionMode.Charge => PreviewKind.Charge, _ => PreviewKind.Fight };
            var preview = Previews.Target(state, seat, kind, me, target);
            var refused = Previews.ActionOpen(state, seat, me, kind) ?? preview.Refusal;
            why = refused is null ? null : $"{refused.Text} ({refused.RuleRef})";
            return refused is null && preview.Legal;
        }
        // The enemies on the battlefield (Interaction.Targets is empty until an action names the acting model).
        var targets = board.Scene?.Models.Where(m => !m.Yours).Select(m => m.Id).ToList() ?? [];
        var chargeable = _chargeButtonChecked ? [] : targets.Where(t => Open(InteractionMode.Charge, t, out _)).ToList();
        var shootable = _shootConfirmChecked ? [] : targets.Where(t => Open(InteractionMode.Shoot, t, out _)).ToList();
        if (_combatMenuChecked && chargeable.Count == 0 && shootable.Count == 0)
        {
            return false;
        }
        await MouseOn(board);
        await Frames(2);
        var events = Lines(LogText()).Count;
        var sent = interaction.SentCount;
        var lastCommand = Section("LAST COMMAND");
        if (board.BarButtonAt("Combat") is not { } combatButton)
        {
            Check("combat-menu", false, $"no Combat button on the bar: {string.Join(" / ", board.BarLabels)}");
            _combatMenuChecked = true;
            return false;
        }
        // Battlefield UI 3, stage U1: the Combat button opens the menu of attacks at once, before any target.
        await ClickAt(combatButton);
        var opened = await Until(() => interaction.Mode == InteractionMode.Combat && board.CombatMenuShown.Count > 0 && board.CombatMenuRect is not null ? "ok" : null, 3, "combat-menu") is not null;
        // An enemy a click on its base picks (by the battlefield's own pick), clear of the HUD strip; if none is in view,
        // the camera is centred on the first one (as a double-click would) and it is looked for again.
        // Stage N3: and on no box over the battlefield (run 268: the click on b1 landed on one).
        Vector2? Pickable(Rules.Core.State.ModelId id) =>
            board.Scene?.Find(id) is { } m && board.ScreenOf(m.X, m.Y, m.Standing) is { } p && p.Y > board.TopInset + 8
            && board.GetRect().Size is var size && p.X > 8 && p.X < size.X - 8 && p.Y < size.Y - 8 && Clickable(board, p)
            && (board.CombatMenuRect is not { } menuNow || !menuNow.Grow(6).HasPoint(board.GetGlobalTransformWithCanvas() * p)) && board.ModelAt(p)?.Id == id ? p : null;
        if (!_combatMenuChecked)
        {
            _combatMenuChecked = true;
            var shown = board.CombatMenuShown;
            var problems = new List<string>();
            if (!opened)
            {
                problems.Add($"menu not opened by the Combat button: mode {interaction.Mode}, target {interaction.Target?.Value}");
            }
            else
            {
                // The rules' own verdict on each attack, before any target: the action is open and at least one enemy is
                // accepted as its target; else the rules' reason.
                var expected = new[] { InteractionMode.Shoot, InteractionMode.Charge, InteractionMode.Fight }.Select(m =>
                {
                    var kind = m switch { InteractionMode.Shoot => PreviewKind.Shoot, InteractionMode.Charge => PreviewKind.Charge, _ => PreviewKind.Fight };
                    if (Previews.ActionOpen(state, seat, me, kind) is { } closed)
                    {
                        return (Label: Interaction.Words(m), Enabled: false, Why: (string?)$"{closed.Text} ({closed.RuleRef})", Refusals: new List<string>());
                    }
                    var verdicts = targets.Select(t => Previews.Target(state, seat, kind, me, t)).ToList();
                    return (Label: Interaction.Words(m), Enabled: verdicts.Any(v => v.Legal), Why: (string?)null,
                        Refusals: verdicts.Where(v => v.Refusal is not null).Select(v => $"No enemy can be the target: {v.Refusal!.Text} ({v.Refusal.RuleRef})").ToList());
                }).ToList();
                if (shown.Count != 3)
                {
                    problems.Add($"{shown.Count} entries");
                }
                for (var i = 0; i < Math.Min(3, shown.Count); i++)
                {
                    var (label, enabled, why) = shown[i];
                    var want = expected[i];
                    var whyOk = enabled ? why is null : want.Why is not null ? why == want.Why : why is not null && want.Refusals.Contains(why);
                    if (label != want.Label || enabled != want.Enabled || !whyOk)
                    {
                        problems.Add($"{label} {(enabled ? "open" : $"greyed ({why})")} but the rules: {want.Label} {(want.Enabled ? "open" : $"refused ({want.Why ?? string.Join(" | ", want.Refusals.Distinct())})")}");
                    }
                }
                if (interaction.Target is not null)
                {
                    problems.Add($"a target was chosen: {interaction.Target.Value.Value}");
                }
                // Beside the bar (above or below it), inside the battlefield, naming the friendly model that attacks.
                var menu = board.CombatMenuRect!.Value;
                var bar = board.BarRect is { } barRect ? new Rect2(board.GetGlobalTransformWithCanvas() * barRect.Position, barRect.Size) : (Rect2?)null;
                if (!board.GetGlobalRect().Encloses(menu) || bar is { } br && (menu.Intersects(br) || Math.Min(Math.Abs(menu.End.Y - br.Position.Y), Math.Abs(menu.Position.Y - br.End.Y)) > 12))
                {
                    problems.Add($"menu at {menu}, not next to the bar {bar} inside the battlefield {board.GetGlobalRect()}");
                }
                if (board.CombatMenuTitle is not { } title || !title.StartsWith($"{UnitPanel.ShortId(me)} · ", StringComparison.Ordinal))
                {
                    problems.Add($"menu title \"{board.CombatMenuTitle}\" does not name the attacking model {me.Value}");
                }
            }
            if (interaction.SentCount != sent || Lines(LogText()).Count != events || Section("LAST COMMAND") != lastCommand)
            {
                problems.Add("something was sent");
            }
            Check("combat-menu", problems.Count == 0,
                $"{board.CombatMenuTitle}: {string.Join(" / ", board.CombatMenuShown.Select(e => $"{e.Label} {(e.Enabled ? "open" : $"greyed: {e.Why}")}"))}; {(problems.Count == 0 ? "the rules' own verdicts before any target, beside the bar, nothing sent" : string.Join("; ", problems))}");
            await Shot("pvp-a-combat-menu");
        }
        // The enemy to attack: one the rules accept for a charge (else a shot), on screen.
        var ordered = chargeable.Concat(shootable).Distinct().ToList();
        if (ordered.Count > 0 && !ordered.Any(t => Pickable(t) is not null))
        {
            board.CentreOn(ordered[0]);
            await Until(() => ordered.Any(t => Pickable(t) is not null) ? "ok" : null, 3, "enemy-in-view");
        }
        var enemy = ordered.Where(t => Pickable(t) is not null).Select(t => board.Scene?.Find(t)).FirstOrDefault();
        if (opened && enemy is not null && !chargeable.Contains(enemy.Id) && shootable.Contains(enemy.Id) && board.CombatButtonAt(InteractionMode.Shoot) is { } shootEntry)
        {
            _shootConfirmChecked = true;
            return await ShootConfirmStep(board, enemy, shootEntry, lastCommand, events, sent, Pickable);
        }
        if (!opened || enemy is null || !chargeable.Contains(enemy.Id) || board.CombatButtonAt(InteractionMode.Charge) is not { } chargeEntry)
        {
            await KeyPress(Key.Escape);
            await KeyPress(Key.Escape);
            await MouseOff(board);
            return false;
        }
        _chargeButtonChecked = true;
        // Run 317: the click meant for Charge chose Shoot (the entry above it), as if the menu had moved after its place
        // was read. The place is read again until two reads a few frames apart agree, then clicked.
        for (var reads = 0; reads < 10; reads++)
        {
            await Frames(3);
            if (board.CombatButtonAt(InteractionMode.Charge) is not { } settled)
            {
                break;
            }
            var moved = settled.DistanceTo(chargeEntry) > 1;
            chargeEntry = settled;
            if (!moved)
            {
                break;
            }
            Write($"TRACE charge entry moved to {settled}");
        }
        // Stage U1: Charge first (no target yet, nothing sent), then a click on the enemy shows Confirm charge beside it.
        await ClickAt(chargeEntry);
        string? ChargeChosen() => interaction.Mode == InteractionMode.Charge && interaction.Target is null && board.ConfirmChargeAt is null ? "ok" : null;
        var chosenFirst = await Until(ChargeChosen, 3, "charge-chosen") is not null;
        // Run 305: the click reached the Charge entry (shown under the pointer) but was not taken, and the menu stayed
        // open with nothing chosen and nothing sent. A person clicks again; so does the check, once, on the entry where
        // it is now. The steps after it still have to pass as before.
        var chargeClicks = 1;
        if (!chosenFirst && interaction.Mode == InteractionMode.Combat && interaction.Target is null && interaction.SentCount == sent
            && board.CombatButtonAt(InteractionMode.Charge) is { } chargeAgain)
        {
            chargeClicks = 2;
            await ClickAt(chargeAgain);
            chosenFirst = await Until(ChargeChosen, 3, "charge-chosen-again") is not null;
        }
        if (Pickable(enemy.Id) is { } enemyAt)
        {
            await ClickAt(board.GetGlobalTransformWithCanvas() * enemyAt);
        }
        var ready = chosenFirst && await Until(() => interaction.Mode == InteractionMode.Charge && interaction.Target == enemy.Id && board.ConfirmChargeAt is not null ? "ok" : null, 3, "confirm-charge") is not null;
        var preview = interaction.Preview;
        var notYet = interaction.SentCount == sent && Lines(LogText()).Count == events;
        var box = board.ConfirmChargeAt;
        var beside = box is { } b && board.ScreenOf(enemy.X, enemy.Y, enemy.Standing) is { } p
            && b.DistanceTo(board.GetGlobalTransformWithCanvas() * p) < 260 && board.GetGlobalRect().HasPoint(b);
        var answer = "NOT SENT";
        if (ready && box is { } button)
        {
            await ClickAt(button);
            answer = await AnswerAfter(lastCommand, events);
            Answer("Charge", answer);
        }
        var newLines = Lines(LogText()).Skip(events).ToList();
        var charged = newLines.Any(l => l.Contains(" charges ", StringComparison.Ordinal) || l.Contains("CHARGE", StringComparison.Ordinal));
        Check("charge-confirm-button", ready && notYet && beside && answer.StartsWith("DONE:", StringComparison.Ordinal) && preview is { Kind: PreviewKind.Charge, Legal: true }
            && answer.Contains(Interaction.Describe(preview), StringComparison.Ordinal) && interaction.SentCount == sent + 1 && newLines.Count > 0,
            $"Charge chosen with {chargeClicks} click{(chargeClicks == 1 ? "" : "s")}; Confirm charge shown beside {enemy.Name}: {ready} at {box} ({beside}); nothing sent before it: {notYet}; one click: {answer}; sent {sent} -> {interaction.SentCount}; events: {string.Join(" / ", newLines.Take(4))} (charge line: {charged})");
        await Shot("pvp-a-charge-confirm");
        await MouseOff(board);
        if (answer.StartsWith("DONE:", StringComparison.Ordinal))
        {
            await Until(() => Hint() is not null ? "ok" : null, 20, "charge-resolved");
            await AfterCharge(board, enemy.Id);
        }
        return true;
    }

    // Stage N1 (pvp-a): Shoot in the Combat menu shows the shot's preview and a Confirm shoot button beside the target,
    // sending nothing; one click on that button sends the shot once and the server's events arrive (shoot-confirm-button).
    private async Task<bool> ShootConfirmStep(BoardView board, ModelShape enemy, Vector2 shootEntry, string lastCommand, int events, int sent, Func<Rules.Core.State.ModelId, Vector2?> pickable)
    {
        var interaction = board.Interaction;
        // Stage U1: Shoot first (no target yet), then a click on the enemy shows Confirm shoot beside it.
        await ClickAt(shootEntry);
        var chosenFirst = await Until(() => interaction.Mode == InteractionMode.Shoot && interaction.Target is null && board.ConfirmAttackAt is null ? "ok" : null, 3, "shoot-chosen") is not null;
        if (pickable(enemy.Id) is { } enemyAt)
        {
            await ClickAt(board.GetGlobalTransformWithCanvas() * enemyAt);
        }
        var ready = chosenFirst && await Until(() => interaction.Mode == InteractionMode.Shoot && interaction.Target == enemy.Id && board.ConfirmAttackAt is not null ? "ok" : null, 3, "confirm-shoot") is not null;
        await Frames(2);
        var preview = interaction.Preview;
        var notYet = interaction.SentCount == sent && interaction.Pending is null && Lines(LogText()).Count == events && Section("LAST COMMAND") == lastCommand;
        var text = board.ConfirmAttackText;
        var box = board.ConfirmAttackAt;
        var beside = box is { } b && board.ScreenOf(enemy.X, enemy.Y, enemy.Standing) is { } p
            && b.DistanceTo(board.GetGlobalTransformWithCanvas() * p) < 260 && board.GetGlobalRect().HasPoint(b);
        var answer = "NOT SENT";
        if (ready && box is { } button)
        {
            await ClickAt(button);
            answer = await AnswerAfter(lastCommand, events);
            Answer("Shoot", answer);
        }
        var newLines = Lines(LogText()).Skip(events).ToList();
        Check("shoot-confirm-button", ready && notYet && beside && text == "Confirm shoot" && preview is { Kind: PreviewKind.Shoot, Legal: true }
            && answer.StartsWith("DONE:", StringComparison.Ordinal) && answer.Contains(Interaction.Describe(preview), StringComparison.Ordinal)
            && interaction.SentCount == sent + 1 && newLines.Count > 0,
            $"\"{text}\" shown beside {enemy.Name}: {ready} at {box} ({beside}); nothing sent before it: {notYet}; one click: {answer}; sent {sent} -> {interaction.SentCount}; events: {string.Join(" / ", newLines.Take(4))}");
        await Shot("pvp-a-shoot-confirm");
        await MouseOff(board);
        return true;
    }

    // Stage K7 (pvp-a): after a charge the server accepted, the Combat menu opens on the charged enemy exactly when the
    // rules let the charger Fight it now (fight-opens-after-charge, checked after every charge). The first time it
    // opens, Fight in the menu shows Confirm fight (stage N1: nothing sent yet) and one click on that sends the fight once, and the server's rolls are shown in the dice display
    // and the combat log (fight-from-combat-menu). Otherwise the Fight key plays on as before.
    private int _chargesLooked;
    private int _chargeOpenMismatch;
    private string? _chargeMismatchNote;
    private bool _fightFromMenuChecked;
    private Rules.Core.State.ModelId? _chargedTarget;

    private async Task AfterCharge(BoardView board, Rules.Core.State.ModelId charged)
    {
        var interaction = board.Interaction;
        await Frames(3);
        var state = interaction.PreviewState;
        var mayFight = false;
        if (Hint() is not null && state.ActiveModel is { } me && state.Pending is null && state.FindModel(me) is { } model)
        {
            mayFight = Previews.ActionOpen(state, model.Seat, me, PreviewKind.Fight) is null
                && Previews.Target(state, model.Seat, PreviewKind.Fight, me, charged).Legal;
        }
        // Stage U1: Fight is chosen on the charged enemy, with Confirm fight beside it (nothing sent).
        var opened = await Until(() => interaction.Mode == InteractionMode.Fight && interaction.FromCombat && interaction.Target == charged && board.ConfirmAttackText == "Confirm fight" ? "ok" : null, mayFight ? 3 : 1, "fight-after-charge") is not null;
        _chargesLooked++;
        if (opened != mayFight)
        {
            _chargeOpenMismatch++;
            _chargeMismatchNote ??= $"charged {charged.Value}: rules let it Fight {mayFight}, Fight chosen on it {opened} (mode {interaction.Mode}, target {interaction.Target?.Value})";
        }
        if (opened && !_fightFromMenuChecked)
        {
            _fightFromMenuChecked = true;
            var preview = interaction.Preview;
            var sent = interaction.SentCount;
            var before = Section("LAST COMMAND");
            var events = Lines(LogText()).Count;
            var rolls = board.Dice.Feed.Shown.Count;
            var logDice = LogDiceCount();
            // The dice display may be Off at this moment (the dice-off check turns it off until a roll comes in); then
            // the rolls are only in the combat log, as that setting promises.
            var diceOff = ((Main)_main).CurrentSettings.Dice == ClientSettings.DiceChoices - 1;
            // Stage U1: after the charge, Fight is already chosen on the charged enemy with Confirm fight beside it, and
            // nothing was sent; one click on it sends the fight.
            var confirmShown = board.ConfirmAttackText == "Confirm fight" && preview is { Kind: PreviewKind.Fight, Legal: true };
            var notYet = interaction.SentCount == sent && interaction.Pending is null && Section("LAST COMMAND") == before;
            var answer = "NOT SENT";
            if (confirmShown && board.ConfirmAttackAt is { } confirmFight)
            {
                await ClickAt(confirmFight);
                answer = await AnswerAfter(before, events);
            }
            Answer("Fight", answer);
            await Until(() => LogDiceCount() > logDice && (diceOff || board.Dice.Feed.Shown.Count > rolls) ? "ok" : null, 5, "fight-dice");
            var newLines = Lines(LogText()).Skip(events).ToList();
            var newRolls = board.Dice.Feed.Shown.Skip(rolls).ToList();
            var rollsOk = LogDiceCount() > logDice && (diceOff ? newRolls.Count == 0 : newRolls.Count > 0);
            Check("fight-from-combat-menu", confirmShown && notYet && answer.StartsWith("DONE:", StringComparison.Ordinal)
                && answer.Contains(Interaction.Describe(preview!), StringComparison.Ordinal) && interaction.SentCount == sent + 1
                && newLines.Count > 0 && rollsOk,
                $"dice display {(diceOff ? "Off (rolls only in the log)" : "on")}, {LogDiceCount() - logDice} new rolls in the log; Fight chosen on the charged enemy, Confirm fight shown: {confirmShown}, nothing sent before it: {notYet}; one click on it: {answer}; sent {sent} -> {interaction.SentCount}; "
                + $"rolls shown: {string.Join(" / ", newRolls.Take(4).Select(r => $"{r.Roll.Title} {string.Join(",", r.Roll.Dice.Select(d => d.Value))} {r.Roll.Result}"))}; events: {string.Join(" / ", newLines.Take(4))}");
            await Shot("pvp-a-fight-from-menu");
            await MouseOff(board);
            return;
        }
        if (opened)
        {
            // Back to the Combat menu, then out.
            await KeyPress(Key.Escape);
            await KeyPress(Key.Escape);
        }
        await PvpTarget(board, Key.X, "Fight");
    }

    private void FightAfterChargeEnd()
    {
        Check("fight-opens-after-charge", _chargeOpenMismatch == 0,
            $"{_chargesLooked} accepted charges looked at, {_chargeOpenMismatch} where Fight being chosen on the charged enemy disagreed with the rules' Fight check{(_chargeMismatchNote is null ? "" : $"; first: {_chargeMismatchNote}")}");
    }

    // An action's key; Charge is C (Combat) and then 2. Stage U1: the attack first, then N chooses the nearest enemy
    // (C, 2, N for a charge).
    private async Task ActionKey(Key action)
    {
        await KeyPress(action);
        if (action == Key.C)
        {
            await KeyPress(Key.Key2);
        }
        await KeyPress(Key.N);
    }

    // Stage N1 (host): after S, and after C, no target is chosen, nothing is previewed and nothing is sent.
    private async Task NoAutoTargetCheck(BoardView board, string lastCommand)
    {
        var interaction = board.Interaction;
        await Frames(2);
        var shoot = (interaction.Mode, interaction.Target, interaction.Preview, interaction.Pending, Section("LAST COMMAND") == lastCommand, board.ConfirmAttackAt);
        await KeyPress(Key.Escape);
        await KeyPress(Key.C);
        await Frames(2);
        var combat = (interaction.Mode, interaction.Target, interaction.Preview, interaction.Pending, Section("LAST COMMAND") == lastCommand, board.CombatMenuRect);
        await KeyPress(Key.Escape);
        await KeyPress(Key.S);
        await Frames(2);
        // Stage U1: after C the menu of attacks is open at once, still with no target, no preview and nothing sent.
        Check("combat-no-auto-target", shoot is (InteractionMode.Shoot, null, null, null, true, null) && combat is (InteractionMode.Combat, null, null, null, true, not null)
            && interaction.Mode == InteractionMode.Shoot,
            $"after S: mode {shoot.Mode}, target {shoot.Target?.Value ?? "none"}, preview {shoot.Preview?.Headline ?? "none"}, sent nothing {shoot.Item5 && shoot.Pending is null}, confirm box {shoot.ConfirmAttackAt?.ToString() ?? "hidden"}; "
            + $"after C: mode {combat.Mode}, target {combat.Target?.Value ?? "none"}, preview {combat.Preview?.Headline ?? "none"}, sent nothing {combat.Item5 && combat.Pending is null}, menu {combat.CombatMenuRect?.ToString() ?? "closed"}");
    }

    private async Task<string?> PvpTarget(BoardView board, Key action, string name)
    {
        if (Hint() is null || !await FocusByTab(board, 80))
        {
            return null;
        }
        var interaction = board.Interaction;
        await MouseOff(board);
        await ActionKey(action);
        if (_role == "pvp-a" && interaction.Mode == InteractionMode.Fight)
        {
            await Frames(2);
            FightTargetsSample(board);
        }
        if (_role == "pvp-a" && interaction.IsTarget)
        {
            await Frames(2);
            SightIconsSample(board);
        }
        var count = interaction.Mode == InteractionMode.None ? 0 : interaction.Targets().Count;
        for (var i = 0; i < count && interaction.Preview is not { Legal: true }; i++)
        {
            await KeyPress(Key.N);
        }
        if (interaction.Preview is not { Legal: true })
        {
            await KeyPress(Key.Escape);
            return null;
        }
        if (!_diceChecked && interaction.Preview is { Kind: PreviewKind.Shoot or PreviewKind.Fight, Target: { } aimed } attack)
        {
            // XCOM-style UX, improvement 1: the first legal attack preview shows its dice in the panel, as the rules
            // count them (the Client.Core tests check every number against the rules); no odds.
            _diceChecked = true;
            var diceLines = attack.Dice?.Lines(attack.Model, aimed) ?? [];
            Check("pvp-preview-dice", diceLines.Count > 0 && diceLines.All(PanelHas) && PanelHas("Hit roll: ") && PanelHas("Injury roll: ") && !PanelHas("%"),
                $"{name}: {string.Join(" | ", diceLines)}; panel: {PanelText.Replace('\n', '|')}");
        }
        _chargedTarget = name == "Charge" ? interaction.Preview?.Target : null;
        var before = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        await KeyPress(Key.Space);
        var answer = await AnswerAfter(before, events);
        Answer(name, answer);
        await Frames(3);
        if (_role == "pvp-a" && answer.StartsWith("DONE:", StringComparison.Ordinal))
        {
            // Also look at the dice right after this window's own roll, while its box is fresh: at the start of the next
            // activation a box has often only a second or two left, too little for the click and fade checks.
            await CheckDiceTray(board);
        }
        return answer;
    }

    // Seat One's first activation: a Move far beyond the model's reach. The preview refuses it, the first Space sends
    // nothing, the second sends it anyway, and the server refuses it: no event, the model stays where it was.
    private async Task PvpRefusedMidMatch(BoardView board)
    {
        _pvpRefusalChecked = true;
        var interaction = board.Interaction;
        var me = board.Scene?.Models.FirstOrDefault(m => m.Active);
        if (me is null || !await FocusByTab(board, 80))
        {
            Check("pvp-refused-mid-match", false, $"no active model of this seat on the battlefield, or Tab never reached it; focus on {Describe(Focused())}");
            return;
        }
        await MouseOff(board);
        await KeyPress(Key.M);
        var away = me.X < 18 ? Key.Right : Key.Left;
        for (var i = 0; i < 10; i++)
        {
            await KeyPress(away, shift: true);
        }
        var preview = interaction.Preview;
        var before = Section("LAST COMMAND");
        var events = Lines(LogText()).Count;
        await KeyPress(Key.Space);
        var notSent = interaction.Pending is null && (interaction.Notice ?? "").StartsWith("Not sent: the preview says the server would refuse.", StringComparison.Ordinal);
        await KeyPress(Key.Space);
        var answer = await Answered(before);
        await Frames(5);
        var after = board.Scene?.Find(me.Id);
        Check("pvp-refused-mid-match", preview?.Refusal is not null && notSent && answer.StartsWith("REFUSED BY THE RULES:", StringComparison.Ordinal)
            && Lines(LogText()).Count == events && after is not null && Near(new TablePoint(after.X, after.Y), me.X, me.Y) && Hint() is not null,
            $"{preview?.Headline}; first Space: {(notSent ? "not sent" : interaction.Notice)}; answer: {answer}; events {events} -> {Lines(LogText()).Count}; model at {after?.X},{after?.Y} (was {me.X},{me.Y})");
        // Proposal G: a short REFUSED over the model; the reason and its page in the panel.
        var note = board.NoteTexts.FirstOrDefault(n => n == $"{me.Id.Value}: REFUSED");
        Check("pvp-server-refusal-note", note is not null && answer.StartsWith("REFUSED BY THE RULES:", StringComparison.Ordinal)
            && InPanel(board, "REFUSED BY THE RULES:") && PanelText.Contains(" p. ", StringComparison.Ordinal),
            $"notes: {string.Join(" / ", board.NoteTexts)}; answer: {answer}; panel: {PanelText.Replace('\n', '|')}");
        await CloseShot(board, me.Id, $"{_role}-refused-mid-match");
        await KeyPress(Key.Escape);
    }

    // ---- towers (towers proposal, stage T4; gvt-a plays "ranged-towers") ----

    // Trench-maps stage S3 (trench-drawn, gvt-a at its first activation, on the default tower map): the six trenches are
    // drawn as pits at the rules' 1" depth with nothing above the ground, no ground box covers a trench part, the ground
    // and the trench parts together cover the table exactly, every model the scene puts below the ground stands on a
    // trench's floor, and each trench's panel words say what it does.
    private void TrenchDrawnCheck(BoardView board, BoardScene scene)
    {
        var trenches = scene.Terrain.Where(t => t.Trench).ToList();
        var problems = new List<string>();
        foreach (var trench in trenches)
        {
            if (!board.PitsDrawn.TryGetValue(trench.Id, out var floor) || Math.Abs(floor + trench.Depth) > 1e-9 || trench.Height != 0)
            {
                problems.Add($"{trench.Id} not drawn as a pit {trench.Depth}\" deep");
            }
            if (!trench.Label.StartsWith($"Trench, {BoardScene.Inch(trench.Depth)} deep", StringComparison.Ordinal))
            {
                problems.Add($"{trench.Id} says '{trench.Label}'");
            }
        }
        var holes = TrenchPits.Holes(scene);
        foreach (var cell in board.GroundCells)
        {
            if (holes.FirstOrDefault(h => h.X0 < cell.X1 - 1e-9 && cell.X0 < h.X1 - 1e-9 && h.Y0 < cell.Y1 - 1e-9 && cell.Y0 < h.Y1 - 1e-9) is { Width: > 0 } hole)
            {
                problems.Add($"ground {cell} covers trench part {hole}");
            }
        }
        var covered = board.GroundCells.Sum(c => c.Width * c.Depth) + holes.Sum(h => h.Width * h.Depth);
        if (Math.Abs(covered - scene.Width * scene.Depth) > 1e-6)
        {
            problems.Add($"ground and trenches cover {covered:0.000} sq in of {scene.Width * scene.Depth:0.000}");
        }
        foreach (var model in scene.Models.Where(m => m.Standing < 0))
        {
            if (TrenchPits.At(scene, model.X, model.Y) is not { } trench || Math.Abs(model.Standing + trench.Depth) > 1e-9)
            {
                problems.Add($"{model.Id.Value} drawn {model.Standing}\" down outside a trench floor");
            }
        }
        Check("trench-drawn", trenches.Count == 6 && trenches.All(t => t.Depth == 1) && problems.Count == 0,
            $"{trenches.Count} trenches ({string.Join(", ", trenches.Select(t => $"{t.Id} {t.Parts.Count} part{(t.Parts.Count == 1 ? "" : "s")}"))}), {board.GroundCells.Count} ground boxes around them, " +
            $"{scene.Models.Count(m => m.Standing < 0)} models in a trench; {(problems.Count == 0 ? "pits at 1\" with the ground around them exactly" : string.Join("; ", problems))}");
    }

    private bool _towerDrawnChecked;
    private bool _towerClimbed;
    private bool _towerDescended;
    private int _towerApproaches;
    private Rules.Core.State.ModelId? _climber;

    // At its first activation: both towers drawn at the rules' height with their ladders on opposite sides and their
    // marks. Then the first model of this window's to activate, at each of its activations: a Move by mouse to a platform
    // top when the movement area reaches one (the preview routes it by a ladder; the server must put the model where the
    // preview said, on the tower), else towards the nearest ladder's foot; once on the tower, at its next activation, a
    // Move by mouse back down to the ground. True when this activation's action was taken here.
    private async Task<bool> TowerStep(BoardView board)
    {
        if (board.Scene is not { } scene)
        {
            return false;
        }
        var towers = scene.Terrain.Where(t => t.Tower).ToList();
        if (!_towerDrawnChecked)
        {
            _towerDrawnChecked = true;
            TrenchDrawnCheck(board, scene);
            var labels = All(board).OfType<Label3D>().Where(l => !l.IsQueuedForDeletion() && l.Visible).Select(l => l.Text).ToList();
            var sides = towers.Select(t => string.Join("+", t.Ladders.Select(l => l.SideWord).Order(StringComparer.Ordinal))).ToList();
            Check("tower-drawn", towers.Count == 2 && board.TowersDrawn.Order(StringComparer.Ordinal).SequenceEqual(towers.Select(t => t.Id).Order(StringComparer.Ordinal))
                && board.LaddersDrawn == 4 && towers.All(t => t.Height == 2 && t.Ladders.Count == 2) && sides.All(x => x == "east+west")
                && towers.All(t => labels.Contains(t.TowerMark)) && towers.All(t => t.Label.Contains("reached by its ladders", StringComparison.Ordinal)),
                $"towers {string.Join(",", towers.Select(t => $"{t.Id} {t.Height}\" {string.Join("+", t.Ladders.Select(l => l.SideWord))}"))}; drawn {string.Join(",", board.TowersDrawn)} with {board.LaddersDrawn} ladders; marks shown: {string.Join(",", towers.Select(t => labels.Contains(t.TowerMark)))}");
        }
        if (towers.Count == 0 || _towerDescended)
        {
            return false;
        }
        var interaction = board.Interaction;
        if (scene.Models.FirstOrDefault(m => m.Active && m.Yours) is not { } me || me.Status != Rules.Core.State.ModelStatus.Standing
            || !interaction.Offered.Contains(InteractionMode.Move))
        {
            return false;
        }
        // One model climbs: of this window's standing models, the one nearest a ladder's foot when the first of them
        // activates (a match has four turns, so the climber must start near); the others play as usual.
        _climber ??= scene.Models.Where(m => m.Yours && m.Status == Rules.Core.State.ModelStatus.Standing && m.TowerId is null)
            .OrderBy(m => towers.SelectMany(t => t.Ladders).Min(l => Math.Sqrt((l.At.X - m.X) * (l.At.X - m.X) + (l.At.Y - m.Y) * (l.At.Y - m.Y))))
            .ThenBy(m => m.Id.Value, StringComparer.Ordinal).Select(m => (Rules.Core.State.ModelId?)m.Id).FirstOrDefault() ?? me.Id;
        var onTower = me.TowerId is not null;
        if (me.Id != _climber || (_towerClimbed ? !onTower : onTower))
        {
            return false;
        }
        // While approaching, a Dash follows the Move in the same activation (when the Move was only an approach).
        var took = false;
        foreach (var mode in new[] { InteractionMode.Move, InteractionMode.Dash })
        {
            if (board.Scene?.Find(me.Id) is not { Status: Rules.Core.State.ModelStatus.Standing } now || !board.Interaction.Offered.Contains(mode)
                || ((Main)_main).ServerState?.ActiveModel != me.Id)
            {
                break;
            }
            var (sent, what) = await TowerMove(board, now, towers, mode);
            took |= sent;
            if (!sent || what != "approach")
            {
                break;
            }
            await Frames(10);
        }
        return took;
    }

    // One Move or Dash of the climber by mouse (see TowerStep): returns whether something was sent and what it was
    // ("approach", "climb" or "descend").
    private async Task<(bool Sent, string What)> TowerMove(BoardView board, ModelShape me, List<TerrainShape> towers, InteractionMode mode)
    {
        var scene = board.Scene!;
        var interaction = board.Interaction;
        var onTower = me.TowerId is not null;
        double Level(double x, double y) => towers.FirstOrDefault(t => t.Area.X0 < x && x < t.Area.X1 && t.Area.Y0 < y && y < t.Area.Y1)?.Height ?? 0;
        double Distance(double x0, double y0, double x1, double y1) => Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        bool Free(TablePoint p) => scene.Models.All(m => m.Id == me.Id || Distance(m.X, m.Y, p.X, p.Y) > m.Radius + me.Radius + 0.3);
        // A ladder's foot for this base: the ladder's point, a radius out from its side.
        (double X, double Y) Foot(LadderShape l) => l.Side switch
        {
            Rules.Core.Geometry.Side.West => (l.At.X - me.Radius, l.At.Y),
            Rules.Core.Geometry.Side.East => (l.At.X + me.Radius, l.At.Y),
            Rules.Core.Geometry.Side.South => (l.At.X, l.At.Y - me.Radius),
            _ => (l.At.X, l.At.Y + me.Radius),
        };
        await MouseOff(board);
        await KeyPress(mode == InteractionMode.Move ? Key.M : Key.D);
        if (interaction.Mode != mode)
        {
            await KeyPress(Key.Escape);
            return (false, "");
        }
        // Stage T6: the way down is by a side, with K (a Risky Success Roll, p. 39), not by a ladder.
        if (onTower)
        {
            await KeyPress(Key.K);
            if (!interaction.ClimbSides)
            {
                await KeyPress(Key.Escape);
                return (false, "");
            }
        }
        var area = interaction.ReachArea();
        TablePoint? goal = null;
        var what = "approach";
        if (!onTower)
        {
            var tops = area.Where(p => Level(p.X, p.Y) > 0 && Free(p)).ToList();
            if (tops.Count > 0 && mode == InteractionMode.Dash)
            {
                // The climb is checked with a Move (a Dash's own Risky roll could stop it): wait for the next activation.
                await KeyPress(Key.Escape);
                return (false, "");
            }
            if (tops.Count > 0)
            {
                var tower = towers.First(t => Level(tops[0].X, tops[0].Y) > 0 && t.Area.Contains(tops[0].X, tops[0].Y));
                goal = tops.OrderBy(p => Distance(p.X, p.Y, tower.Area.CentreX, tower.Area.CentreY)).First();
                what = "climb";
            }
            else if (_towerApproaches < 8)
            {
                var foot = towers.SelectMany(t => t.Ladders).Select(Foot).OrderBy(f => Distance(me.X, me.Y, f.X, f.Y)).First();
                goal = area.Where(p => Level(p.X, p.Y) == 0 && Free(p)).OrderBy(p => Distance(p.X, p.Y, foot.X, foot.Y)).Select(p => (TablePoint?)p).FirstOrDefault();
                _towerApproaches++;
            }
        }
        else
        {
            // The nearest ground spot whose way down is a side climb: where the shortest way across a side is at a
            // ladder, the route takes the ladder (no roll), which is not what this check is for. The camera centres on
            // the climber first, and a spot the tower hides on screen is skipped: a click there lands on the platform
            // (Windows run at ba86efb, (18, 27.5) behind tower-n).
            board.CentreOn(me.Id);
            await Frames(3);
            foreach (var p in area.Where(p => Level(p.X, p.Y) == 0 && Free(p) && Picks(board, p.X, p.Y, 0)).OrderBy(p => Distance(p.X, p.Y, me.X, me.Y)).Take(60))
            {
                interaction.SetCursor(p.X, p.Y);
                if (interaction.Preview is { Legal: true } side && side.Facts.Contains(Previews.SideClimbFact))
                {
                    goal = p;
                    break;
                }
            }
            what = "descend";
        }
        if (goal is not { } spot)
        {
            await KeyPress(Key.Escape);
            return (false, "");
        }
        // The cursor there first, so the path, any climb and the ghost are drawn; then a mouse click on that spot (on
        // the platform top for a climb) sends the move when the preview says the server would accept it.
        interaction.SetCursor(spot.X, spot.Y);
        await Frames(3);
        var shown = interaction.Preview;
        var climbsDrawn = board.Climbs;
        var ghost = board.GhostAt;
        var height = Level(spot.X, spot.Y);
        if (shown is not { Legal: true })
        {
            await KeyPress(Key.Escape);
            return (false, "");
        }
        if (!OnBoardScreen(board, spot.X, spot.Y, height))
        {
            board.CentreOn(me.Id);
            await Frames(3);
        }
        // A click must land on the spot chosen: not on a platform drawn in front of a ground spot.
        if (!Picks(board, spot.X, spot.Y, height))
        {
            Write($"DUMP tower {me.Id.Value} {what}: ({spot.X}, {spot.Y}) is hidden on screen, not clicked");
            await KeyPress(Key.Escape);
            return (false, "");
        }
        var before = Section("LAST COMMAND");
        var rollsBefore = Lines(LogText()).Count(l => l.Contains("climb roll", StringComparison.Ordinal));
        Preview? atPress = null;
        if (board.ScreenOf(spot.X, spot.Y, height) is { } local)
        {
            await MouseOn(board);
            var global = board.GetGlobalTransformWithCanvas() * local;
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = global, GlobalPosition = global });
                await Frames(2);
                if (pressed)
                {
                    atPress = interaction.Preview;
                }
            }
            await MouseOff(board);
        }
        // The preview the click sent: the one shown as the button went down, else after it came up, else the one at the
        // cursor before the click (once the server answers quickly the preview is already cleared, run 222).
        var sent = atPress is { Path.Count: > 0 } ? atPress : interaction.Preview is { Path.Count: > 0 } up ? up : shown;
        var answer = await Answered(before);
        Answer(mode == InteractionMode.Move ? "Move" : "Dash", answer);
        await Frames(3);
        var after = board.Scene?.Find(me.Id);
        var server = ((Main)_main).ServerState?.FindModel(me.Id)?.Position;
        var end = sent?.Path.Count > 0 ? sent.Path[^1] : null;
        var landed = server is { } pos && end is not null && Near(TablePoint.Of(pos), end.At.X, end.At.Y, 0.05);
        var heights = sent?.Path.Select(m => m.Height).ToList() ?? [];
        var detail = $"{me.Id.Value} {what} to ({spot.X}, {spot.Y}): preview path {string.Join(" ", sent?.Path.Select(m => $"({m.At.X},{m.At.Y})@{m.Height}") ?? [])}, " +
            $"{sent?.Used:0.000}\" used; climbs drawn {climbsDrawn}; ghost {ghost}; answer {answer}; server put it at {(server is { } q ? TablePoint.Of(q).ToString() : "?")}, " +
            $"drawn standing {after?.Standing} on {after?.TowerId ?? "the ground"}; panel: {PanelText.Replace('\n', '|')}";
        Write($"DUMP tower {detail}");
        var done = answer.StartsWith("DONE:", StringComparison.Ordinal) && landed && sent is { Legal: true };
        if (what == "climb")
        {
            _towerClimbed = done;
            Check("tower-climb", done && heights.Contains(0) && heights.Contains(2) && climbsDrawn > 0 && ghost is not null
                && after is { Standing: 2, TowerId: not null } && sent!.Facts.Any(f => f.Contains("ladder climb", StringComparison.Ordinal))
                && PanelText.Contains(UnitPanel.TowerPrefix, StringComparison.Ordinal), detail);
            if (!done)
            {
                // One try: the check has reported; the rest of the match plays as usual.
                _towerDescended = true;
            }
        }
        else if (what == "descend")
        {
            // Down a side: the newest climb roll in the combat log decides. On a Success the model is on the ground where
            // the preview ended; on a Failure it stays on the platform where the climb starts (the last point before the
            // height changes) and its activation ends (p. 39, U75).
            _towerDescended = true;
            // The roll may wait for the opponent's Blood Marker decision: wait for its row, then read where the model is.
            var roll = await Until(() => Lines(LogText()).Where(l => l.Contains("climb roll", StringComparison.Ordinal)).Skip(rollsBefore).LastOrDefault(), 30, "tower-climb-roll") ?? "";
            await Frames(10);
            server = ((Main)_main).ServerState?.FindModel(me.Id)?.Position;
            after = board.Scene?.Find(me.Id);
            landed = server is { } pos2 && end is not null && Near(TablePoint.Of(pos2), end.At.X, end.At.Y, 0.05);
            var failed = roll.EndsWith("Failure.", StringComparison.Ordinal);
            var marks = sent?.Path ?? [];
            var change = Enumerable.Range(1, Math.Max(0, marks.Count - 1)).FirstOrDefault(i => marks[i].Height != marks[i - 1].Height);
            TablePoint? stop = change > 0 ? marks[change - 1].At : null;
            var stayed = failed && stop is not null && server is { } at && Near(TablePoint.Of(at), stop.Value.X, stop.Value.Y, 0.05) && after is { Standing: 2, TowerId: not null };
            var down = !failed && landed && after is { Standing: 0, TowerId: null };
            Check("tower-descend", answer.StartsWith("DONE:", StringComparison.Ordinal) && sent is { Legal: true } && heights.Contains(0) && heights.Contains(2)
                && climbsDrawn > 0 && sent.Facts.Contains(Previews.SideClimbFact) && roll.Length > 0 && (stayed || down), $"{detail}; roll: {roll}");
        }
        return (answer.StartsWith("DONE:", StringComparison.Ordinal) || Section("LAST COMMAND") != before, what);
    }

    // Both seats at the end: the outcome as this seat sees it, the final state hash and the event count, all from the
    // screen, and nothing left to send. The runner compares the two windows with each other and with the signed record.
    private async Task PvpEnd()
    {
        await ResultDetailsCheck();
        var result = await Until(() => Section("RESULT OF THE MATCH") is { Length: > 0 } r ? r : null, 30, "pvp-result") ?? "";
        string? Value(string prefix) => result.Split('\n').FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
        var hash = Value("Final state hash: ") is { Length: 64 } h && h.All(char.IsAsciiHexDigitLower) ? h : null;
        var events = Value("Events: ") is { } e && int.TryParse(e, out var n) ? n : -1;
        await Frames(5);
        var lines = Lines(LogText());
        var (inOrder, order) = OnceEachInOrder(lines);
        var ended = lines.LastOrDefault(l => l.Contains("MATCH ENDED", StringComparison.Ordinal)) ?? "";
        var seat = _role is "pvp-a" or "gvt-a" or "tm-a" ? "One" : "Two";
        var expected = ended.Contains("MATCH ENDED: draw", StringComparison.Ordinal) ? "Draw" : ended.Contains($"MATCH ENDED: {seat} wins", StringComparison.Ordinal) ? "You won" : "You lost";
        Check("pvp-match-completed", ended.Length > 0 && result.StartsWith($"Result: {expected}", StringComparison.Ordinal) && hash is not null
            && inOrder && lines[^1] == ended && lines[^1].StartsWith($"[{events}] ", StringComparison.Ordinal),
            $"{result.Replace('\n', '|')} || {ended} || {order}");
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        // XCOM-style UX, improvement 2: each label on the battlefield carries its model's Blood Markers as the server's
        // state has them ("•2"); checked through the whole match, here at the end too.
        CheckBloodLabels(board);
        CheckPanelState(board);
        CheckObjectivesNow(board);
        CheckHudStrip(board);
        await CheckMeleeLinks(board);
        await CheckDiceTray(board);
        DiceEndChecks(board);
        if (_role == "pvp-a")
        {
            SoundEndChecks(board);
        }
        if (_role is "pvp-a" or "gvt-a")
        {
            Check("hud-on-battlefield", _stripSamples > 0 && _stripProblems.Count == 0,
                $"{_stripSamples} looks at the HUD strip; {string.Join(" / ", _stripProblems.Take(5))}");
            Check("hud-objectives-now", _objectiveSamples > 0 && _objectiveProblems.Count == 0,
                $"{_objectiveSamples} looks at the HUD and the objective marks; {string.Join(" / ", _objectiveProblems.Take(5))}");
            Check("pvp-panel-follows-state", _panelSamples > 0 && _panelProblems.Count == 0,
                $"{_panelSamples} looks at the panel; {string.Join(" / ", _panelProblems.Take(5))}");
            Check("panel-engaged-with", _engagedSamples > 0 && _engagedProblems.Count == 0,
                $"{_engagedSamples} looks, {_engagedSeen} at an engaged unit; {string.Join(" / ", _engagedProblems.Take(4))}");
            if (_role == "pvp-a")
            {
                Check("board-melee-links", _linkSamples > 0 && _linkedSamples > 0 && _linkProblems.Count == 0,
                    $"{_linkSamples} looks, {_linkedSamples} with engaged models; {string.Join(" / ", _linkProblems.Take(5))}");
                DiceWhyEnd(board);
                await LogActionCheck();
                if (_chargesLooked > 0)
                {
                    FightAfterChargeEnd();
                }
                if (_sightSamples > 0)
                {
                    Check("board-target-icons", _sightProblems.Count == 0,
                        $"{_sightSamples} looks in target modes, {_sightIconsChecked} icons checked against the rules' sight and cover; {string.Join(" / ", _sightProblems.Take(4))}");
                }
                if (_fightSamples > 0)
                {
                    Check("board-fight-targets", _fightProblems.Count == 0,
                        $"{_fightSamples} looks in Fight, {_fightLegal} targets the rules accept (each ringed and tagged {BoardView.EngagedTag}), {_fightRefused} refused (grey and crossed); {string.Join(" / ", _fightProblems.Take(4))}");
                }
            }
        }
        Check("pvp-labels-show-blood", _bloodLabelsChecked > 0 && _bloodLabelProblems.Count == 0,
            $"{_bloodLabelsChecked} labels checked, {_bloodLabelsWithMarkers} with markers; {string.Join(" / ", _bloodLabelProblems.Take(5))}");
        Check("pvp-nothing-to-send", Hint() is null && (board is null || board.Interaction.Available.Count == 0),
            $"actions: {Section("ALL CHOICES").Replace('\n', '|')}");
        await Shot($"{_role}-match-ended");
        // The event list, scrolled into view, for the report (stage N3: its drawer opened).
        ((Main)_main).OpenLog(true);
        await Frames(4);
        if (EventList() is { } eventList)
        {
            for (Node? up = eventList.GetParent(); up is not null; up = up.GetParent())
            {
                if (up is ScrollContainer outer)
                {
                    outer.EnsureControlVisible(eventList);
                    break;
                }
            }
            await Frames(3);
            await Shot($"{_role}-event-list");
        }
        Write($"DUMP pvp-end final_hash={hash ?? ""}");
        Write($"DUMP pvp-end events={events}");
        Write($"DUMP pvp-end result={Value("Result: ") ?? ""}");
        Write($"DUMP pvp-end ended={ended}");
        Write($"DUMP pvp-end answers={string.Join(", ", _pvpAnswers.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => $"{a.Key} {a.Value}"))}");
        Write($"DUMP pvp-end log={string.Join("|", lines)}");
        Write($"DUMP pvp-end strip={Strip()}");
        Write($"DUMP pvp-end dice={string.Join("|", (board?.Dice.Feed.Shown ?? []).Select(r => $"{r.Seq}:{string.Join(",", r.Roll.Faces)}:{r.Roll.Result}{(r.FollowUp is null ? "" : " " + r.FollowUp)}"))}");
        Write($"DUMP pvp-end dice_replayed={board?.ReplayedUpTo ?? 0}");
        Write($"DUMP pvp-end dice_skipped={string.Join(",", (board?.Skipped ?? []).Select(r => $"{r.From}-{r.To}"))}");
        // Stage D: one row per event line, in the same order and words, each with its kind's tag; the newest is marked.
        if (_main is Main screen)
        {
            var rows = screen.LogRows;
            var rowLines = rows.Select(r => r.Full.Split('\n')[0]).ToList();
            // Proposal G4: each row shows the compact line ("[41] A4 FIGHTS B3") under the same number, the narrator's line
            // on its tooltip; the newest is marked.
            var numbered = rows.All(r => r.Shown.StartsWith(r.Full[..(r.Full.IndexOf(']') + 1)] + " ", StringComparison.Ordinal));
            var verbs = new[] { " ACTIVATES", " MOVES ", " ENDS " }.Where(v => rows.Any(r => r.Shown.Contains(v, StringComparison.Ordinal))).ToList();
            Check("pvp-event-log-tags", rows.Count > 0 && rowLines.SequenceEqual(lines) && numbered && rows.All(r => r.Kind != EventKind.Other)
                && rows[^1].Marker == "▶" && rows[^1].Full.Contains("MATCH ENDED", StringComparison.Ordinal) && rows.Take(rows.Count - 1).All(r => r.Marker.Length == 0)
                && verbs.Count == 3,
                $"{rows.Count} rows, {lines.Count} lines, same order and words: {rowLines.SequenceEqual(lines)}; numbered alike: {numbered}; verbs seen: {string.Join(",", verbs)}; newest: {rows.LastOrDefault().Marker} {rows.LastOrDefault().Shown}; other: {string.Join(" / ", rows.Where(r => r.Kind == EventKind.Other).Take(3).Select(r => r.Shown))}; marked: {string.Join(" / ", rows.Take(rows.Count - 1).Where(r => r.Marker.Length > 0).Take(3).Select(r => $"{r.Marker} {r.Shown}"))}");
        }
        else
        {
            Check("pvp-event-log-tags", false, "the match screen was not found");
        }
        // Battlefield UI 3, stage U5 (log-outcome-marks): each row of a success shows ✓ after its number and each of a
        // failure ✕, every other row no mark, and the words after it are the row's own.
        if (_main is Main marked)
        {
            var rows = marked.LogRows;
            var outcomes = marked.LogOutcomes;
            var wrong = new List<string>();
            for (var i = 0; i < rows.Count && i < outcomes.Count; i++)
            {
                var number = rows[i].Full[..(rows[i].Full.IndexOf(']') + 1)] + " ";
                var after = rows[i].Shown.StartsWith(number, StringComparison.Ordinal) ? rows[i].Shown[number.Length..] : "";
                var mark = EventText.Mark(outcomes[i]);
                var ok = mark.Length == 0 ? !after.StartsWith('✓') && !after.StartsWith('✕') : after.StartsWith(mark + " ", StringComparison.Ordinal);
                if (!ok)
                {
                    wrong.Add($"{outcomes[i]}: {rows[i].Shown}");
                }
            }
            var (wins, losses) = (outcomes.Count(o => o == RowOutcome.Success), outcomes.Count(o => o == RowOutcome.Failure));
            Check("log-outcome-marks", rows.Count == outcomes.Count && wrong.Count == 0 && wins > 0 && losses > 0,
                $"{rows.Count} rows: {wins} ✓, {losses} ✕, {rows.Count - wins - losses} unmarked; wrong: {string.Join(" / ", wrong.Take(3))}");
        }
        Write($"DUMP pvp-end looks={(board?.Scene is { } final ? string.Join(",", final.Models.Select(m => $"{m.Id.Value}:{m.Look}:{m.Status}")) : "")}");
        SummaryCheck();
        if (_role == "gvt-a")
        {
            await RematchCheck();
        }
        Mark("ended");
    }

    // QoL I4: the summary under the result: VP (each turn's scoring adds up to the server's final VP), models Down
    // and Out of Action as the final state has them, and rolls passed and failed. Rematch only where this window
    // created the match; a window that joined is told to wait for the other's code.
    private void SummaryCheck()
    {
        var main = (Main)_main;
        if (main.ServerState is not { } state)
        {
            Check("match-summary", false, "no final state");
            return;
        }
        var lines = main.SummaryText.Split('\n');
        int Count(Rules.Core.State.Seat seat, Rules.Core.State.ModelStatus status) => StateCounts.Models(state, seat, status);
        var (one, two) = (Rules.Core.State.Seat.One, Rules.Core.State.Seat.Two);
        var models = $"Models at the end: Down A {Count(one, Rules.Core.State.ModelStatus.Down)}, B {Count(two, Rules.Core.State.ModelStatus.Down)} · Out of Action A {Count(one, Rules.Core.State.ModelStatus.OutOfAction)}, B {Count(two, Rules.Core.State.ModelStatus.OutOfAction)}";
        var vp = lines.Length > 0 && (lines[0].EndsWith($"total A {state.One.VictoryPoints}, B {state.Two.VictoryPoints}", StringComparison.Ordinal)
            || lines[0].StartsWith($"VP: A {state.One.VictoryPoints}, B {state.Two.VictoryPoints}", StringComparison.Ordinal));
        var creator = _role is "pvp-a" or "gvt-a";
        // A test match (Test Center option 2) offers no rematch: its windows are run by the test center.
        var rematch = _role.StartsWith("tm-", StringComparison.Ordinal) ? !main.RematchShown && main.RematchNoteText.Length == 0
            : creator ? main.CanRematch && main.RematchShown : !main.CanRematch && main.RematchNoteText.Length > 0;
        // Glorious Deeds (U96): when any was completed, its line comes right after the VP line.
        var deeds = MatchSummary.DeedsLine(state);
        var deedsShown = deeds is null || (lines.Length > 1 && lines[1] == deeds);
        if (deeds is not null && deedsShown)
        {
            lines = [lines[0], .. lines[2..]];
        }
        Check("match-summary", deedsShown && lines.Length == 3 && vp && lines[1] == models && lines[2].StartsWith("Rolls passed / failed (the server's dice): A ", StringComparison.Ordinal) && rematch,
            $"{main.SummaryText.Replace('\n', '|')}; final VP A {state.One.VictoryPoints}, B {state.Two.VictoryPoints}; {(creator ? "Rematch shown" : "joined: rematch note shown")}: {rematch}");
    }

    // QoL I4: Rematch starts the same scenario again as a new match with a new code, this window as Seat One. Then this
    // window leaves it (nobody plays it).
    private async Task RematchCheck()
    {
        var main = (Main)_main;
        var before = main.MatchCode;
        main.Rematch();
        var code = await Until(() => main.MatchCode is { } c && c != before && main.ServerState is { } st && st.Phase != Rules.Core.State.Phase.Ended ? c : null, 30, "rematch");
        var fresh = main.ServerState is { } s && s.Phase != Rules.Core.State.Phase.Ended && s.One.VictoryPoints == 0 && s.Two.VictoryPoints == 0;
        var seat = main.Seat;
        Check("rematch-creates", code is not null && fresh && seat == Rules.Core.State.Seat.One && main.SummaryText.Length == 0,
            $"code {before} -> {code ?? "none"}; a new match not started yet: {fresh}; seat {seat}; old summary gone: {main.SummaryText.Length == 0}");
        main.LeaveMatch();
        await Frames(10);
    }

    // ---- keyboard ----

    private async Task KeyPress(Key key, bool shift = false, bool ctrl = false)
    {
        // Windows run at e1e18f9 (2026-12-11): Tab and Shift+Tab now and then moved the focus nowhere or two steps, so the
        // Connect page's Back and Cancel were never reached (not seen on Linux at any window size). Godot's own Tab goes
        // to FindNext/PrevValidFocus; when the focus lands elsewhere, the press is noted (MARK input-tab-astray, with
        // whether the window had the system focus) and made again from where it started, at most twice. Where the game
        // itself moves the focus differently, the retries land in the same place and that result stands.
        var before = key == Key.Tab && !ctrl ? Focused() : null;
        var expected = before is null ? null : shift ? before.FindPrevValidFocus() : before.FindNextValidFocus();
        for (var attempt = 0; ; attempt++)
        {
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed, ShiftPressed = shift, CtrlPressed = ctrl });
                await Frames(2);
            }
            if (before is null || expected is null || Focused() == expected || attempt == 2
                || !GodotObject.IsInstanceValid(before) || !before.IsInsideTree() || !GodotObject.IsInstanceValid(expected) || !expected.IsInsideTree())
            {
                return;
            }
            Mark("input-tab-astray", $"{(shift ? "Shift+Tab" : "Tab")} from {Describe(before)}: wanted {Describe(expected)}, got {Describe(Focused())}; "
                + $"window has the system focus: {_main.GetWindow().HasFocus()}; try {attempt + 2} of 3");
            before.GrabFocus();
            await Frames(2);
        }
    }

    private async Task TypeText(string text)
    {
        foreach (var c in text)
        {
            var key = char.IsAsciiLetter(c) ? Key.A + (char.ToUpperInvariant(c) - 'A') : char.IsAsciiDigit(c) ? Key.Key0 + (c - '0') : Key.None;
            Input.ParseInputEvent(new InputEventKey { Keycode = key, Unicode = c, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { Keycode = key, Unicode = c, Pressed = false });
            await Frames(1);
        }
    }

    // Moves the focus with Tab (forward) until it is on the control; fails the check when it never gets there.
    private async Task<bool> FocusByTab(Control? target, int limit)
    {
        if (target is null || !GodotObject.IsInstanceValid(target))
        {
            return false;
        }
        // Read before anything awaits: the screen may free the button meanwhile (run 338: opening the Menu first let a
        // redraw dispose the hint button, and reading its text then threw).
        var text = target is Button b ? b.Text : null;
        var parent = target.GetParent();
        // Stage N3: a choice in the closed Menu: the Menu is opened first with the keyboard (Tab to its button, Enter), which
        // puts the focus on the Menu's first choice.
        if (((Main)_main).InClosedMenu(target))
        {
            await Press(((Main)_main).MenuButton, Key.Enter, null);
            await Frames(3);
        }
        // A button the screen rebuilt while Tab was pressed (the HUD's Leave is made again at each redraw) counts when the
        // focus is on its replacement: the same text in the same place in the tree (Windows runs at 099dbc8 and 50ac324:
        // the reopened window's Leave was replaced mid-way, and 60 Tabs went past the new one).
        bool Reached() => Focused() == target
            || (text is not null && (!GodotObject.IsInstanceValid(target) || target.IsQueuedForDeletion() || !target.IsInsideTree())
                && Focused() is Button now && now.Text == text && GodotObject.IsInstanceValid(parent) && now.GetParent() == parent);
        for (var i = 0; i < limit; i++)
        {
            if (Reached())
            {
                return true;
            }
            await KeyPress(Key.Tab);
        }
        return Reached();
    }

    private async Task Press(Control? target, Key key, string? id)
    {
        var reached = await FocusByTab(target, 60);
        if (id is not null)
        {
            Check(id, reached, reached ? $"Tab reached {Describe(target)}, then {key}" : $"Tab never reached {Describe(target)}");
        }
        if (reached)
        {
            await KeyPress(key);
        }
    }

    private async Task TypeInto(LineEdit? field, string text, string id, bool enter = false)
    {
        var reached = await FocusByTab(field, 60);
        if (reached)
        {
            await KeyPress(Key.A, ctrl: true);
            await TypeText(text);
            // Windows run at e1e18f9: the typed address never reached the field once. Typed again (focus kept on the
            // field) at most twice, each noted (MARK input-typing-lost).
            for (var attempt = 2; field!.Text != text && attempt <= 3 && GodotObject.IsInstanceValid(field) && field.IsInsideTree(); attempt++)
            {
                Mark("input-typing-lost", $"{Describe(field)} holds \"{field.Text}\", wanted \"{text}\"; focus {Describe(Focused())}; "
                    + $"window has the system focus: {_main.GetWindow().HasFocus()}; try {attempt} of 3");
                field.GrabFocus();
                await Frames(2);
                await KeyPress(Key.A, ctrl: true);
                await TypeText(text);
            }
            if (enter)
            {
                await KeyPress(Key.Enter);
            }
        }
        Check(id, reached && field!.Text == text, $"{Describe(field)} = \"{field?.Text}\"");
    }

    private async Task ChooseOption(OptionButton? option, string item, string? id)
    {
        var reached = await FocusByTab(option, 60);
        if (reached)
        {
            await KeyPress(Key.Enter);
            await Frames(3);
            for (var i = 0; i < option!.ItemCount && option.GetPopup().Visible && option.GetPopup().GetFocusedItem() is var at && (at < 0 || ItemName(option, at) != item); i++)
            {
                await KeyPress(Key.Down);
            }
            await KeyPress(Key.Enter);
        }
        if (id is not null)
        {
            Check(id, option is not null && ItemName(option, option.Selected) == item,
                $"{Describe(option)} selected \"{(option is null ? "" : ItemName(option, option.Selected))}\" with Enter, Down, Enter");
        }
    }

    private async Task TabTraversal(string screen)
    {
        var expected = Controls<Control>().Where(c => c.FocusMode == Control.FocusModeEnum.All && c.IsVisibleInTree()
            && !(c is BaseButton { Disabled: true }) && c.GetWindow() == _main.GetWindow()).ToList();
        if (Focused() is null)
        {
            await KeyPress(Key.Tab);
        }
        var start = Focused();
        var forward = new List<Control>();
        for (var i = 0; i < expected.Count + 5 && Focused() is { } now; i++)
        {
            forward.Add(now);
            await KeyPress(Key.Tab);
            if (Focused() == start)
            {
                break;
            }
        }
        var missing = expected.Except(forward).Select(Describe).ToList();
        Check($"tab-reaches-every-control-{screen}", start is not null && missing.Count == 0 && Focused() == start,
            $"{forward.Count} stops: {string.Join(" > ", forward.Select(Describe))}{(missing.Count == 0 ? "" : $"; never reached: {string.Join(", ", missing)}")}");
        var backward = new List<Control>();
        for (var i = 0; i < forward.Count; i++)
        {
            await KeyPress(Key.Tab, shift: true);
            backward.Add(Focused()!);
        }
        var reversed = Enumerable.Reverse(forward).ToList();
        Check($"shift-tab-reverses-{screen}", backward.SequenceEqual(reversed), $"{string.Join(" < ", backward.Select(Describe))}");
    }

    // ---- Stage M1: main menu ----

    // Opens the developer screen (the connect screen as it was) from the main menu's corner button.
    private async Task OpenDeveloperScreen()
    {
        var main = (Main)_main;
        await Until(() => main.ScreenShown == "menu" || main.ScreenShown is null ? "ok" : null, 10, "menu-shown");
        if (main.ScreenShown == "menu")
        {
            await Press(main.DeveloperButton, Key.Enter, null);
            await Until(() => main.ScreenShown == "developer" ? "ok" : null, 5, "developer-shown");
        }
    }

    // Every menu screen opens from the main menu and comes back with Back or Esc; the roster item only says it is not
    // available; nothing is connected or started on the way.
    // Stage M2: on the Play screen, what the player sees when connecting does not work: a bad address, a closed port
    // (with Retry), a server that never answers (Cancel, the timeout, and Back while connecting). Nothing is joined, and
    // what was typed stays. Leaves the Play screen as it found it.
    private async Task ConnectFeedbackCheck()
    {
        var main = (Main)_main;
        await Until(() => main.ScreenShown == "play" ? "ok" : null, 5, "connect-play");
        await PlayOnline(connect: true, "connect");
        var server = Field("ws://");
        var code = Field("", "match code");
        if (server is null || code is null)
        {
            Check("connect-feedback-fields", false, $"server field {Describe(server)}, code field {Describe(code)}");
            return;
        }
        var address = server.Text;
        code.Text = "ABCDEFGH";
        string Shown() => $"\"{main.ConnectMessageText}\", Cancel {main.CancelShown}, Retry {main.RetryShown}, screen {main.ScreenShown}, code \"{code.Text}\", focus {Describe(Focused())}";
        bool Kept(string typed) => server.Text == typed && code.Text == "ABCDEFGH" && main.ScreenShown == "play" && main.MatchCode is null && !main.Connecting;

        // A bad address is explained before anything is tried.
        server.Text = "hello there";
        await Press(ButtonNamed("Join match"), Key.Enter, null);
        await Frames(2);
        var expected = Client.Core.ConnectWords.AddressProblem("hello there", out _);
        Check("connect-bad-address", main.ConnectMessageText == expected && !main.RetryShown && Kept("hello there"), Shown());

        // A closed port: plain words and Retry; Retry tries again and says the same.
        // Godot's own TCPServer: the client's scripts may not use .NET sockets (ClientAuthorityTest).
        var closed = new TcpServer();
        closed.Listen(0, "127.0.0.1");
        var closedAddress = $"ws://127.0.0.1:{closed.GetLocalPort()}/match";
        closed.Stop();
        server.Text = closedAddress;
        const string refused = "Nothing answered at that address. Is the server running, and is the port right?";
        await Press(ButtonNamed("Join match"), Key.Enter, null);
        var first = await Until(() => main.ConnectMessageText == refused && main.RetryShown ? "ok" : null, 20, "connect-refused") is not null;
        var firstShown = Shown();
        var retry = ButtonNamed(Main.RetryText);
        await Press(retry, Key.Enter, null);
        var again = await Until(() => !main.Connecting && main.ConnectMessageText == refused && main.RetryShown && Focused() is not null ? "ok" : null, 20, "connect-retry") is not null;
        Check("connect-refused-retry", first && again && Kept(closedAddress), $"first: {firstShown}; after Retry: {Shown()}");

        // A server that accepts the connection and never answers: Cancel gives up at once.
        // It takes the connection (the system queues it) and never answers.
        var silent = new TcpServer();
        silent.Listen(0, "127.0.0.1");
        try
        {
            var silentAddress = $"ws://127.0.0.1:{silent.GetLocalPort()}/match";
            server.Text = silentAddress;
            await Press(ButtonNamed("Join match"), Key.Enter, null);
            var connecting = await Until(() => main.Connecting && main.CancelShown && main.ConnectMessageText == Client.Core.ConnectWords.Connecting ? "ok" : null, 5, "connect-connecting") is not null;
            var connectingShown = Shown();
            await Frames(10);
            await Press(ButtonNamed(Main.CancelText), Key.Enter, null);
            var cancelled = await Until(() => main.ConnectMessageText == Client.Core.ConnectWords.Cancelled ? "ok" : null, 5, "connect-cancelled") is not null;
            await Frames(3);
            Check("connect-cancel", connecting && cancelled && !main.CancelShown && main.RetryShown && Focused() == ButtonNamed(Main.RetryText) && Kept(silentAddress),
                $"while connecting: {connectingShown}; after Cancel: {Shown()}");

            // The timeout, made short for the check.
            var timeout = main.ConnectTimeout;
            main.ConnectTimeout = TimeSpan.FromSeconds(2);
            var started = Time.GetTicksMsec();
            await Press(ButtonNamed("Join match"), Key.Enter, null);
            var timedOut = await Until(() => main.ConnectMessageText.StartsWith("The server did not answer within 2 seconds.", StringComparison.Ordinal) ? "ok" : null, 15, "connect-timeout") is not null;
            var took = (Time.GetTicksMsec() - started) / 1000.0;
            main.ConnectTimeout = timeout;
            Check("connect-timeout", timedOut && main.RetryShown && took < 10 && Kept(silentAddress), $"after {took:0.0} s: {Shown()}");

            // Back (Esc) while connecting gives up the attempt: no match opens later.
            await Press(ButtonNamed("Join match"), Key.Enter, null);
            var waiting = await Until(() => main.Connecting ? "ok" : null, 5, "connect-before-back") is not null;
            await KeyPress(Key.Escape);
            var home = await Until(() => main.ScreenShown == "menu" && !main.Connecting ? "ok" : null, 5, "connect-back") is not null;
            await Frames(30);
            var stayed = main.ScreenShown == "menu" && main.MatchCode is null;
            await Press(ButtonNamed(Main.PlayText), Key.Enter, null);
            await Until(() => main.ScreenShown == "play" ? "ok" : null, 5, "connect-play-again");
            Check("connect-back-cancels", waiting && home && stayed && main.ConnectMessageText == Client.Core.ConnectWords.Cancelled && Kept(silentAddress),
                $"connecting {waiting}, menu {home}, stayed {stayed}; back on Play: {Shown()}");
        }
        finally
        {
            silent.Stop();
        }
        server.Text = address;
        code.Text = "";
    }

    // Stage M3: the menu's look. With the look on, the menu screens use MenuLook's theme (MenuPaletteTests holds its colours
    // to readable contrast): Play and the Play screen's main actions rust, Exit in rust words, the roster item flat and dim,
    // focus a frame with a thick left bar, the title in bone. In high contrast the plain look returns and the roster item
    // fades. At each window size, text size, interface scale and contrast tried, on the main menu and the Play screen,
    // nothing is past the window's right edge, no button's words are cut, and no two buttons or texts overlap.
    private async Task MenuLookCheck()
    {
        var main = (Main)_main;
        var window = _main.GetWindow();
        var size = window.Size;
        var problems = new List<string>();
        var tried = 0;
        static Color C((float R, float G, float B) c) => new(c.R, c.G, c.B);
        static bool Near(Color a, Color b) => Math.Abs(a.R - b.R) < 0.01f && Math.Abs(a.G - b.G) < 0.01f && Math.Abs(a.B - b.B) < 0.01f;
        string? Look()
        {
            var play = ButtonNamed(Main.PlayText);
            var exit = ButtonNamed(Main.ExitText);
            if (main.MenuTheme is null || play is null || exit is null)
            {
                return "no menu theme";
            }
            var bad = new List<string>();
            if (play.GetThemeStylebox("normal") is not StyleBoxFlat rust || !Near(rust.BgColor, C(Client.Core.MenuPalette.Rust)))
            {
                bad.Add("Play is not rust");
            }
            if (!Near(exit.GetThemeColor("font_color"), C(Client.Core.MenuPalette.DangerText)))
            {
                bad.Add("Exit's words are not rust");
            }
            if (play.GetThemeStylebox("focus") is not StyleBoxFlat { BorderWidthTop: >= 2, BorderWidthLeft: >= 4 })
            {
                bad.Add("focus is not a frame with a left bar");
            }
            var title = Controls<Godot.Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text == Main.GameName.ToUpperInvariant());
            if (title is null || !Near(title.GetThemeColor("font_color"), C(Client.Core.MenuPalette.Bone)))
            {
                bad.Add("the title is not in bone");
            }
            return bad.Count == 0 ? null : string.Join(", ", bad);
        }
        void Layout(string where)
        {
            var width = _main.GetViewportRect().Size.X;
            var shown = Controls<Control>().Where(c => c.IsVisibleInTree() && c is Button or Godot.Label or LineEdit or OptionButton && c != main.DeveloperButton).ToList();
            foreach (var c in shown)
            {
                var r = c.GetGlobalRect();
                if (r.End.X > width + 1 || r.Position.X < -1)
                {
                    problems.Add($"{where}: {Describe(c)} past the edge ({r.Position.X:0}-{r.End.X:0} of {width:0})");
                }
                if (c is Button b && b.Size.X + 1 < b.GetMinimumSize().X)
                {
                    problems.Add($"{where}: {Describe(c)} words cut");
                }
            }
            for (var i = 0; i < shown.Count; i++)
            {
                for (var j = i + 1; j < shown.Count; j++)
                {
                    if (shown[i].IsAncestorOf(shown[j]) || shown[j].IsAncestorOf(shown[i]))
                    {
                        continue;
                    }
                    var overlap = shown[i].GetGlobalRect().Intersection(shown[j].GetGlobalRect());
                    if (overlap.Size.X > 2 && overlap.Size.Y > 2)
                    {
                        problems.Add($"{where}: {Describe(shown[i])} overlaps {Describe(shown[j])}");
                    }
                }
            }
        }
        if (Look() is { } look)
        {
            problems.Add(look);
        }
        await Shot("menu-look");
        foreach (var contrast in new[] { false, true })
        {
            main.ChooseHighContrast(contrast);
            await Frames(3);
            if (contrast && main.MenuTheme is not null)
            {
                problems.Add("high contrast: menu theme still on");
            }
            foreach (var (w, h, text, scale) in new[] { (1280, 800, 0, 0), (1000, 700, 0, 0), (1000, 700, 2, 0), (1280, 800, 0, 2), (1000, 700, 2, 2) })
            {
                window.Size = new Vector2I(w, h);
                main.ChooseTextSize(text);
                main.ChooseScale(scale);
                for (var i = 0; i < 60 && window.Size != new Vector2I(w, h); i++)
                {
                    await Frames(1);
                }
                await Frames(6);
                var where = $"{w}x{h} text {ClientSettings.TextScales[text] * 100:0}% scale {ClientSettings.InterfaceScales[scale] * 100:0}%{(contrast ? " high contrast" : "")}";
                Layout($"menu {where}");
                if (!contrast && Look() is { } stillLook)
                {
                    problems.Add($"{where}: {stillLook}");
                }
                main.ShowPlayForCheck();
                await Frames(6);
                Layout($"Play {where}");
                main.ShowPlayConnectForCheck();
                await Frames(6);
                Layout($"Play connect {where}");
                main.ShowPlayForCheck();
                await Frames(2);
                if ((w, text, scale, contrast) == (1000, 2, 2, false))
                {
                    await Shot("menu-look-play-large");
                }
                main.ShowHome();
                await Frames(3);
                tried++;
            }
        }
        main.ChooseHighContrast(false);
        main.ChooseTextSize(0);
        main.ChooseScale(0);
        window.Size = size;
        for (var i = 0; i < 60 && window.Size != size; i++)
        {
            await Frames(1);
        }
        main.ShowHome();
        await Until(() => main.ScreenShown == "menu" && Focused() == ButtonNamed(Main.PlayText) ? "ok" : null, 5, "menu-look-back");
        Check("menu-look", problems.Count == 0, problems.Count == 0
            ? $"menu theme on: Play rust, Exit rust words, focus frame with a left bar, title in bone; high contrast plain; {tried} sizes on the menu and Play screens: nothing past the edge, no words cut, no overlaps"
            : string.Join("; ", problems.Distinct().Take(12)));
    }

    // Roster builder stage 3: the Build Your Own Roster screen, by keyboard. Recruiting, battlekit, a refusal in words,
    // naming, saving, a list change that empties the warband, and loading it back; the screen's total and check lines
    // are the builder's own every time, and nothing on it is past the window's right edge.
    private async Task RosterBuilderCheck()
    {
        var main = (Main)_main;
        var problems = new List<string>();
        var steps = new List<string>();
        foreach (var old in System.IO.Directory.Exists(main.RosterFolder) ? System.IO.Directory.GetFiles(main.RosterFolder) : [])
        {
            System.IO.File.Delete(old);
        }
        await Press(main.RosterButton, Key.Enter, null);
        if (await Until(() => main.ScreenShown == "roster" ? "ok" : null, 5, "roster-shown") is null)
        {
            Check("roster-builder", false, $"the roster screen did not open ({main.ScreenShown})");
            return;
        }
        var builder = main.RosterBuilderShown;
        Control? Named(string name) => Controls<Control>().FirstOrDefault(c => c.Name == name && c.IsVisibleInTree() && !c.IsQueuedForDeletion());
        string Total() => Controls<Godot.Label>().FirstOrDefault(l => l.Name == "RosterTotal")?.Text ?? "";
        bool LineShown(string start) => Controls<Godot.Label>().Any(l => l.IsVisibleInTree() && !l.IsQueuedForDeletion() && l.Text.StartsWith(start, StringComparison.Ordinal));
        void Agrees(string when)
        {
            var wanted = $"{builder.ListName}: {builder.TotalText}";
            var missing = builder.CheckLines.Where(l => !LineShown(l)).ToList();
            steps.Add($"{when}: {Total()}");
            if (Total() != wanted || missing.Count > 0)
            {
                problems.Add($"{when}: total \"{Total()}\" (builder \"{wanted}\"){(missing.Count == 0 ? "" : ", check lines not shown: " + string.Join(" | ", missing))}");
            }
        }
        async Task Push(string name)
        {
            await Frames(2);
            if (Named(name) is not BaseButton button)
            {
                problems.Add($"no {name} button");
                return;
            }
            button.GrabFocus();
            await Frames(1);
            await KeyPress(button is CheckButton ? Key.Space : Key.Enter);
            await Frames(3);
        }

        Agrees("empty");
        if (!LineShown("✕ The Principality must include 1 Lieutenant"))
        {
            problems.Add("an empty warband does not say it needs its Lieutenant");
        }
        if (!LineShown("Fireteams: "))
        {
            problems.Add("the list rules do not show Fireteams");
        }
        await Push("RecruitButton-lieutenant");
        await Push("AddKit-pistol");
        await Push("AddKit-sword-axe");
        Agrees("lieutenant with pistol and sword");
        if (builder.Check().Ducats != 80 || !builder.Check().Legal || Named("RemoveKit-1") is null)
        {
            problems.Add($"lieutenant with pistol and sword: {builder.Check().Ducats} ducats, legal {builder.Check().Legal}");
        }
        await Push("RecruitButton-lieutenant");
        Agrees("a second lieutenant");
        if (!LineShown("✕ The Principality can include at most 1 Lieutenant (it has 2)"))
        {
            problems.Add("a second Lieutenant is not refused in words");
        }
        await Push("RemoveModel-1");
        await Push("RecruitButton-yeoman");
        await Push("AddKit-bolt-action-rifle");
        await Push("Upgrade-trench-mole");
        Agrees("yeoman with rifle and Trench Mole");
        if (builder.Check().Ducats != 80 + 30 + 5 + 10)
        {
            problems.Add($"yeoman with rifle and Trench Mole: {builder.Check().Ducats} ducats");
        }

        if (Named("RosterName") is LineEdit name)
        {
            name.GrabFocus();
            await KeyPress(Key.A, ctrl: true);
            await TypeText("UI Check Band");
            await Frames(2);
        }
        await Push("SaveRoster");
        var saved = LineShown("Saved as UI Check Band.roster.json") && Named("LoadRoster-UI Check Band") is not null;
        steps.Add($"saved {saved}");
        if (!saved)
        {
            problems.Add("Save roster did not save and list UI Check Band");
        }
        var before = builder.Roster.ToJson();
        var lists = Named("RosterVariant") as OptionButton;
        await ChooseOption(lists, "pontifical-task-force", null);
        await Frames(3);
        Agrees("Pontifical Task Force");
        if (builder.Variant != "pontifical-task-force" || builder.Models.Count != 0 || !Total().Contains("of 500 ducats, 0 of 11 Glory", StringComparison.Ordinal)
            || !LineShown("Specialist Force: "))
        {
            problems.Add($"choosing Pontifical Task Force: list {builder.Variant}, {builder.Models.Count} models, total \"{Total()}\"");
        }
        await Push("LoadRoster-UI Check Band");
        Agrees("loaded");
        if (builder.Roster.ToJson() != before || lists?.Selected != 0 || !LineShown("Loaded UI Check Band"))
        {
            problems.Add($"loading did not bring back the saved warband (list shown {lists?.Selected})");
        }

        var width = _main.GetViewportRect().Size.X;
        foreach (var c in Controls<Control>().Where(c => c.IsVisibleInTree() && c is Button or Godot.Label or LineEdit or OptionButton && c != main.DeveloperButton))
        {
            if (c.GetGlobalRect().End.X > width + 1)
            {
                problems.Add($"{Describe(c)} past the right edge");
            }
        }
        await KeyPress(Key.Escape);
        var back = await Until(() => main.ScreenShown == "menu" && Focused() == ButtonNamed(Main.PlayText) ? "ok" : null, 5, "roster-back") is not null;
        if (!back)
        {
            problems.Add("Esc did not return to the main menu with Play focused");
        }
        if (main.MatchCode is not null)
        {
            problems.Add("a match was joined");
        }
        Check("roster-builder", problems.Count == 0, problems.Count == 0 ? string.Join("; ", steps) : string.Join("; ", problems));
    }

    private async Task MenuNavigationCheck()
    {
        var main = (Main)_main;
        await Frames(3);
        var problems = new List<string>();
        var steps = new List<string>();
        var startedOn = main.ScreenShown;
        var play = ButtonNamed(Main.PlayText);
        if (startedOn != "menu" || play is null || Focused() != play)
        {
            problems.Add($"opened on {startedOn ?? "no screen"} with focus {Describe(Focused())}, not the main menu with Play focused");
        }
        var items = new[] { Main.PlayText, Main.RosterText, Main.SettingsText, Main.CreditsText, Main.ExitText };
        var order = Controls<Button>().Where(b => b.IsVisibleInTree() && items.Contains(b.Text)).Select(b => b.Text).ToList();
        if (!order.SequenceEqual(items))
        {
            problems.Add($"menu items {string.Join(" / ", order)}");
        }
        var corner = main.DeveloperButton;
        var window = _main.GetViewportRect();
        if (!corner.IsVisibleInTree() || corner.GetGlobalRect().End.X < window.Size.X - 40 || corner.GetGlobalRect().End.Y < window.Size.Y - 40
            || corner.Size.X > 40 || corner.Size.Y > 48 || !window.Encloses(corner.GetGlobalRect()))
        {
            problems.Add($"developer button at {corner.GetGlobalRect()} (window {window.Size}), shown {corner.IsVisibleInTree()}");
        }
        // Jason 2026-10-29, "center the menu": the main menu's panel is in the middle of the window, across and up and down
        // (within 30 px; the empty status line under the screens takes a little room).
        if (play?.FindParent("MenuPanel") is Control homePanel)
        {
            var off = homePanel.GetGlobalRect().GetCenter() - window.GetCenter();
            steps.Add($"menu panel centred: off by ({off.X:0}, {off.Y:0}) px");
            if (Math.Abs(off.X) > 30 || (homePanel.Size.Y < window.Size.Y - 80 && Math.Abs(off.Y) > 30))
            {
                problems.Add($"the menu panel {homePanel.GetGlobalRect()} is not centred in the window {window.Size} (off by {off})");
            }
        }
        else
        {
            problems.Add("the main menu's panel was not found");
        }
        await TabTraversal("menu");

        async Task Visit(string item, string screen, bool esc, Func<string?>? extra = null)
        {
            await Press(ButtonNamed(item), Key.Enter, null);
            var shown = await Until(() => main.ScreenShown == screen ? "ok" : null, 5, $"menu-{screen}") is not null;
            var back = ButtonNamed(Main.BackText);
            var focusOnBack = Focused() == back || (screen == "play" && Focused() is not null);
            var problem = extra?.Invoke();
            if (esc)
            {
                await KeyPress(Key.Escape);
            }
            else
            {
                await Press(back, Key.Enter, null);
            }
            var returned = await Until(() => main.ScreenShown == "menu" && Focused() == ButtonNamed(Main.PlayText) ? "ok" : null, 5, $"menu-back-from-{screen}") is not null;
            steps.Add($"{item}: {screen} shown {shown}, Back there {back is not null}, {(esc ? "Esc" : "Back")} returned {returned}");
            if (!shown || back is null || !focusOnBack || !returned || problem is not null)
            {
                problems.Add($"{item}: shown {shown}, Back {back is not null}, focus {Describe(Focused())}, returned {returned}{(problem is null ? "" : $", {problem}")}");
            }
        }
        await Visit(Main.SettingsText, "settings", esc: true, () => main.SettingsShownOnSettingsScreen ? null : "the settings are not on the Settings screen");
        await Visit(Main.RosterText, "roster", esc: true, () => ButtonNamed(Main.SaveRosterText) is null ? "the roster screen has no Save roster" : null);
        await Visit(Main.CreditsText, "credits", esc: false, () =>
            Client.Core.Credits.Entries.All(e => Controls<Godot.Label>().Any(l => l.IsVisibleInTree() && l.Text.StartsWith(e.Heading + ": ", StringComparison.Ordinal)))
                ? null : "a credit is missing");
        await Visit(Main.PlayText, "play", esc: true, () => ButtonNamed(Main.StartHotSeatText) is null || ButtonNamed(Main.OnlineText) is null
            || ButtonNamed(Main.HostText) is not null || ButtonNamed("Join match") is not null
            ? "the Play page should show Start hot-seat and Online only" : null);
        // The developer corner button opens the connect screen as it was; its Back returns.
        await Press(main.DeveloperButton, Key.Enter, null);
        var developer = await Until(() => main.ScreenShown == "developer" ? "ok" : null, 5, "menu-developer") is not null
            && ButtonNamed("Hot-seat: play both sides in this window") is not null && ButtonNamed("Create match") is not null;
        await Press(ButtonNamed(Main.BackText), Key.Enter, null);
        var back = await Until(() => main.ScreenShown == "menu" ? "ok" : null, 5, "menu-back-from-developer") is not null;
        steps.Add($"developer: shown {developer}, Back returned {back}");
        if (!developer || !back)
        {
            problems.Add($"developer screen: shown {developer}, Back returned {back}");
        }
        if (main.MatchCode is not null)
        {
            problems.Add("a match was joined");
        }
        Check("menu-navigation", problems.Count == 0, problems.Count == 0 ? string.Join("; ", steps) : string.Join("; ", problems));
        // The Play screen's own Tab order.
        await Press(ButtonNamed(Main.PlayText), Key.Enter, null);
        await Until(() => main.ScreenShown == "play" ? "ok" : null, 5, "menu-play-again");
        await TabTraversal("play");
        await PlayPagesCheck();
        await KeyPress(Key.Escape);
        await Until(() => main.ScreenShown == "menu" && Focused() == ButtonNamed(Main.PlayText) ? "ok" : null, 5, "menu-back-again");
    }

    private (string Playable, string Refused, string Second) _pickerRosters;

    // Roster stage 5c: saved rosters for the picker checks: two playable and one the game cannot play yet (an Alchemist without an element).
    private (string Playable, string Refused, string Second) SaveCheckRosters()
    {
        var folder = ((Main)_main).RosterFolder;
        string Save(string name, params string[] kit)
        {
            var builder = RosterBuilder.Shipped();
            builder.Name = name;
            builder.Select(builder.Add("lieutenant"));
            foreach (var piece in kit)
            {
                builder.AddKit(piece);
            }
            return System.IO.Path.GetFileName(builder.Save(folder));
        }
        string Lookouts()
        {
            var builder = RosterBuilder.Shipped();
            builder.Name = "Picker Lookouts";
            builder.ChooseFaction("sultanate");
            builder.Add("yuzbasi");
            builder.Select(builder.Add("alchemist"));
            builder.AddKit("pistol");
            return System.IO.Path.GetFileName(builder.Save(folder));
        }
        return (Save("Picker Line", "bolt-action-rifle"), Lookouts(), Save("Picker Saints", "bolt-action-rifle", "standard-armour"));
    }

    // Roster stages 5b and 5c (play-roster-pickers): by keyboard on the Play screen, a saved roster for Seat One only
    // starts no hot-seat and says both seats need one; the Online page's "You play" lists the saved rosters, and hosting
    // with one the game cannot play says why by name and connects to nothing. Every picker is put back to the practice
    // warbands, so the hot-seat match after it is the normal one.
    private async Task RosterPickersCheck((string Playable, string Refused, string Second) rosters)
    {
        var main = (Main)_main;
        var problems = new List<string>();
        var steps = new List<string>();
        string? Message(string start) => Controls<Godot.Label>().FirstOrDefault(l => l.IsVisibleInTree() && l.Text.StartsWith(start, StringComparison.Ordinal))?.Text;
        OptionButton? Picker(string name) => Controls<OptionButton>().FirstOrDefault(o => o.Name == name && o.IsVisibleInTree());

        if (main.PlayPageShown != "choose")
        {
            problems.Add($"the Play page was not shown ({main.PlayPageShown})");
        }
        await ChooseOption(Picker("RosterSeatOne"), rosters.Playable, null);
        if (Picker("RosterSeatOne") is not { } one || ItemName(one, one.Selected) != rosters.Playable)
        {
            problems.Add("Seat One plays: the saved roster could not be chosen by keyboard");
        }
        await Press(ButtonNamed(Main.StartHotSeatText), Key.Enter, null);
        var both = await Until(() => Message("Choose a saved roster for both seats"), 5, "roster-pickers-both");
        if (both is null || main.MatchCode is not null)
        {
            problems.Add($"one roster: {both ?? "no message"}; match {main.MatchCode ?? "none"}");
        }
        else
        {
            steps.Add("one seat's roster: \"" + both + "\"");
        }
        await ChooseOption(Picker("RosterSeatOne"), MainMenuPractice, null);

        await Press(ButtonNamed(Main.OnlineText), Key.Enter, null);
        await Until(() => main.PlayPageShown == "online" ? "ok" : null, 5, "roster-pickers-online");
        var online = Picker("RosterOnline");
        var listed = online is null ? [] : Enumerable.Range(0, online.ItemCount).Select(i => online.GetItemText(i)).ToList();
        if (online is null || !listed.Contains(rosters.Playable) || !listed.Contains(rosters.Refused) || listed.FirstOrDefault() != MainMenuPractice)
        {
            problems.Add($"You play lists [{string.Join(", ", listed)}]");
        }
        await ChooseOption(online, rosters.Refused, null);
        await Press(ButtonNamed(Main.HostText), Key.Enter, null);
        var refused = await Until(() => Message("Your roster Picker Lookouts has what the game cannot play yet"), 5, "roster-pickers-refused");
        if (refused is null || !refused.Contains("choose its element", StringComparison.Ordinal) || main.MatchCode is not null)
        {
            problems.Add($"hosting with Picker Lookouts: {refused ?? "no message"}; match {main.MatchCode ?? "none"}");
        }
        else
        {
            steps.Add("hosting without an element: \"" + refused + "\"");
        }
        await ChooseOption(online, MainMenuPractice, null);
        await Press(ButtonNamed(Main.BackText), Key.Enter, null);
        await Until(() => main.PlayPageShown == "choose" && Focused() is not null ? "ok" : null, 5, "roster-pickers-back");
        foreach (var name in new[] { "RosterSeatOne", "RosterSeatTwo", "RosterOnline" })
        {
            if (Controls<OptionButton>().FirstOrDefault(o => o.Name == name) is { } picker && picker.Selected != 0)
            {
                problems.Add($"{name} was not put back to the practice warbands");
            }
        }
        Check("play-roster-pickers", problems.Count == 0, problems.Count == 0 ? string.Join("; ", steps) : string.Join("; ", problems));
    }

    private const string MainMenuPractice = Main.PracticeWarbandText;

    // The Play screen's pages: Online shows Host and Connect, Connect adds Join and Rejoin, and Back goes up a page.
    // Ends on the Play page.
    private async Task PlayPagesCheck()
    {
        var main = (Main)_main;
        var problems = new List<string>();
        await Press(ButtonNamed(Main.OnlineText), Key.Enter, null);
        var online = await Until(() => main.PlayPageShown == "online" ? "ok" : null, 5, "play-pages-online") is not null;
        if (!online || ButtonNamed(Main.HostText) is null || ButtonNamed(Main.ConnectText) is null || Field("ws://") is null || ButtonNamed("Join match") is not null)
        {
            problems.Add($"Online page: shown {online}, Host {ButtonNamed(Main.HostText) is not null}, Connect {ButtonNamed(Main.ConnectText) is not null}, address {Field("ws://") is not null}, Join {ButtonNamed("Join match") is not null}");
        }
        await Press(ButtonNamed(Main.BackText), Key.Enter, null);
        var back = await Until(() => main.PlayPageShown == "choose" && Focused() is not null ? "ok" : null, 5, "play-pages-back") is not null;
        if (!back)
        {
            problems.Add($"Back from Online: page {main.PlayPageShown}, focus {Describe(Focused())}");
        }
        await Press(ButtonNamed(Main.OnlineText), Key.Enter, null);
        await Until(() => main.PlayPageShown == "online" ? "ok" : null, 5, "play-pages-online-again");
        await Press(ButtonNamed(Main.ConnectText), Key.Enter, null);
        var connect = await Until(() => main.PlayPageShown == "connect" ? "ok" : null, 5, "play-pages-connect") is not null;
        if (!connect || ButtonNamed("Join match") is null || ButtonNamed("Refresh saved seats") is null || Field("", "match code") is null
            || Focused() != Field("", "match code"))
        {
            problems.Add($"Connect page: shown {connect}, Join {ButtonNamed("Join match") is not null}, Refresh {ButtonNamed("Refresh saved seats") is not null}, focus {Describe(Focused())}");
        }
        Check("play-pages", problems.Count == 0, problems.Count == 0
            ? "Play: Start hot-seat and Online; Online: address, Host and Connect; Back returns to Play; Connect: match code (focused), Join and Rejoin"
            : string.Join("; ", problems));
        await TabTraversal("play-connect");
        // Back to the Play page (Esc in the code field first ends typing there, as in any text field).
        await Press(ButtonNamed(Main.BackText), Key.Enter, null);
        await Until(() => main.PlayPageShown == "choose" && Focused() is not null ? "ok" : null, 5, "play-pages-back-again");
    }

    // ---- reading the screen ----

    private ScrollContainer? EventList() => Controls<ScrollContainer>().FirstOrDefault(c => c.FocusMode == Control.FocusModeEnum.All && c.IsVisibleInTree());

    private bool EventListAtBottom() => EventList() is { } list && list.ScrollVertical >= list.GetVScrollBar().MaxValue - list.GetVScrollBar().Page - 2;

    private Control? Focused() => _main.GetViewport().GuiGetFocusOwner();

    private IEnumerable<T> Controls<T>() where T : Node => All(_main).OfType<T>();

    private static IEnumerable<Node> All(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            yield return child;
            foreach (var below in All(child))
            {
                yield return below;
            }
        }
    }

    private Button? ButtonNamed(string text) => Controls<Button>().FirstOrDefault(b => b.Text == text && b.IsVisibleInTree() && !b.IsQueuedForDeletion());

    private Button? ButtonStarting(string text) => Controls<Button>().FirstOrDefault(b => b.Text.StartsWith(text, StringComparison.Ordinal) && b.IsVisibleInTree() && !b.IsQueuedForDeletion());

    // A hint button: a choice the rules offer now (stage K2: short words, marked as a hint).
    // Stage N3: the choices are listed in the Menu (All choices), in the rules' order; the first is returned, as the
    // decision card's button with the same words when that card shows it (no Menu to open), else the Menu's button
    // (FocusByTab opens the Menu first).
    private Button? Hint()
    {
        var main = (Main)_main;
        var first = main.InMatch ? main.MenuChoices.FirstOrDefault(b => b.HasMeta("hint") && b.Visible) : null;
        if (first is null)
        {
            return Controls<Button>().FirstOrDefault(b => b.HasMeta("hint") && b.IsVisibleInTree() && !b.IsQueuedForDeletion());
        }
        return Controls<Button>().FirstOrDefault(b => b.HasMeta("decision") && b.Text == first.Text && b.IsVisibleInTree() && !b.IsQueuedForDeletion()) ?? first;
    }

    private LineEdit? Field(string startsWith, string? placeholder = null) => Controls<LineEdit>().FirstOrDefault(l => l.IsVisibleInTree() && l.GetParent() is not SpinBox
        && (placeholder is null ? l.Text.StartsWith(startsWith, StringComparison.Ordinal) : l.PlaceholderText == placeholder));

    private SpinBox? Spin() => Controls<SpinBox>().FirstOrDefault(s => s.IsVisibleInTree());

    private LineEdit? SpinLine() => Spin()?.GetLineEdit();

    private OptionButton? Option(string selected) => Controls<OptionButton>().FirstOrDefault(o => o.IsVisibleInTree() && o.Selected >= 0 && ItemName(o, o.Selected) == selected);

    // An item's name: the scenario name kept with it (the scenario list shows a longer label), else its text.
    private static string ItemName(OptionButton option, int index) =>
        index >= 0 && option.GetItemMetadata(index).VariantType == Variant.Type.String ? option.GetItemMetadata(index).AsString() : option.GetItemText(index);

    // A label shown on screen, or one in the Menu while it is folded (proposal G3: the match code is in the Menu).
    private Godot.Label? Label(string startsWith) => Controls<Godot.Label>().FirstOrDefault(l => (l.IsVisibleInTree() || ((Main)_main).InMatchMenu(l))
        && l.Text.StartsWith(startsWith, StringComparison.Ordinal));

    // Battlefield UI 3, stage U3 (connection-in-words): the indicator is in the battlefield's top-left corner, its bars
    // and details are the controller's (state, measured round trip, server), the old connection sentence is gone while
    // connected, and a click opens and closes its details card, sending nothing.
    private async Task ConnectionIndicatorCheck()
    {
        var main = (Main)_main;
        var icon = main.ConnectionIcon;
        var board = Controls<BoardView>().FirstOrDefault(b => b.IsVisibleInTree());
        var screen = main.LastScreen;
        var problems = new List<string>();
        if (board is null || screen is null || !icon.IsVisibleInTree())
        {
            Check("connection-in-words", false, $"board {board is not null}, screen {screen is not null}, icon shown {icon.IsVisibleInTree()}");
            return;
        }
        var area = board.GetGlobalRect();
        var at = icon.GetGlobalRect();
        if (at.Position.X > area.Position.X + 40 || at.Position.Y > area.Position.Y + 40 || !area.Encloses(at))
        {
            problems.Add($"icon {at} not in the top-left corner of {area}");
        }
        var trips = screen.RoundTrips ?? RoundTrips.None;
        if (icon.Bars != ConnectionQuality.Bars(screen.Connection, trips))
        {
            problems.Add($"bars {icon.Bars} for {screen.Connection}, last {trips.Last}");
        }
        var details = main.ConnectionDetailsText.Split('\n');
        if (details[0] != $"{ConnectionQuality.StateWord(screen.Connection)}: {screen.ConnectionText}"
            || !details.Any(l => l.StartsWith("Command round trip: ", StringComparison.Ordinal))
            || (trips.Last is { } last && !details.Any(l => l.Contains($"last {Math.Max(0, (int)Math.Round(last.TotalMilliseconds))} ms", StringComparison.Ordinal)))
            || !details.Any(l => l.StartsWith("Server: ws", StringComparison.Ordinal)))
        {
            problems.Add($"details: {main.ConnectionDetailsText.Replace('\n', '|')}");
        }
        if (screen.Connection == ConnectionState.Connected && Controls<Godot.Label>().Any(l => l.IsVisibleInTree() && l.Text.StartsWith("Connection: ", StringComparison.Ordinal)))
        {
            problems.Add("the old connection sentence is still shown");
        }
        var lastCommand = Section("LAST COMMAND");
        var centre = at.GetCenter();
        await ClickAt(centre);
        await Frames(3);
        var opened = main.ConnectionCard.IsVisibleInTree() && Controls<Godot.Label>().Any(l => l.Name == "ConnectionDetails" && l.IsVisibleInTree() && l.Text == main.ConnectionDetailsText);
        await ClickAt(centre);
        await Frames(3);
        var closed = !main.ConnectionCard.IsVisibleInTree();
        if (!opened || !closed || Section("LAST COMMAND") != lastCommand)
        {
            problems.Add($"card opened {opened}, closed again {closed}, last command unchanged {Section("LAST COMMAND") == lastCommand}");
        }
        Check("connection-in-words", problems.Count == 0 && Banner().StartsWith("Connection: ", StringComparison.Ordinal),
            problems.Count == 0 ? $"{icon.Bars?.ToString() ?? "x"} bars; {main.ConnectionDetailsText.Replace('\n', '|')}" : string.Join("; ", problems));
    }

    // Stage U3: the connection is on the indicator in the corner (its details), in the words the old line used.
    private string Banner() => ((Main)_main).ConnectionIcon.IsVisibleInTree() ? ((Main)_main).ConnectionWords : "";

    // The body of a section: the control after its title label.
    // The compact status line over the battlefield (QoL stage C).
    // Stage N3: the HUD is split (left and top-centre); Main.HudText is the whole line.
    private string Strip() => Controls<Godot.Label>().Any(l => l.Name == "TopHud" && l.IsVisibleInTree()) ? ((Main)_main).HudText : "";

    private string Section(string title)
    {
        // Stage U6: the result's technical lines are under Details; the checks that read them open it first.
        if (title == "RESULT OF THE MATCH" && ((Main)_main).ResultBox.IsVisibleInTree() && !((Main)_main).ResultDetailsOpen)
        {
            ((Main)_main).SetResultDetails(true);
        }
        // Stage N3: the last command is one line over the battlefield (no heading).
        if (title == "LAST COMMAND")
        {
            return ((Main)_main).LastCommandText;
        }
        // Stage K2: the Match and Models sections are in the Menu, read whether it is open or folded (as Label does).
        bool Shown(CanvasItem l) => l.IsVisibleInTree() || ((Main)_main).InMatchMenu(l);
        var heading = Controls<Godot.Label>().FirstOrDefault(l => Shown(l) && l.Text.StartsWith(title, StringComparison.Ordinal) && l.GetParent() is VBoxContainer);
        if (heading?.GetParent() is not { } box || heading.GetIndex() + 1 >= box.GetChildCount())
        {
            return "";
        }
        var body = box.GetChild(heading.GetIndex() + 1);
        return string.Join("\n", (body is Godot.Label own ? [own] : All(body).OfType<Godot.Label>()).Where(l => (l.IsVisibleInTree() || l.Visible && ((Main)_main).InMatchMenu(l)) && !l.IsQueuedForDeletion()).Select(l => l.Text).Where(t => t.Length > 0));
    }

    // The combat log's rows in the narrator's full words (each row's tooltip), as the event list showed them before G4.
    // Stage N3: the combat log's words, whether its drawer is open or closed (in a match).
    private string LogText() => ((Main)_main).InMatch ? ((Main)_main).LogFullText : "";

    // The battlefield's camera and keys, in the Menu (read whether the Menu is open or folded).
    private string BoardInfo() => ((Main)_main).BoardInfoText;

    private static List<string> Lines(string text) => [.. text.Split('\n').Where(l => l.StartsWith('['))];

    private AcceptDialog? GapsDialog() => Controls<AcceptDialog>().FirstOrDefault(d => d is not ConfirmationDialog && d.Title == "Rules in this build");

    private T? Dialog<T>() where T : AcceptDialog => Controls<T>().FirstOrDefault(d => d.Visible);

    private static string Describe(Control? control) => control switch
    {
        null => "nothing",
        Button b => $"{b.GetType().Name} \"{b.Text}\"",
        LineEdit { PlaceholderText.Length: > 0 } l => $"LineEdit \"{l.PlaceholderText}\"",
        LineEdit l when l.GetParent() is SpinBox => "SpinBox",
        LineEdit l => $"LineEdit \"{l.Text}\"",
        BoardView => "Battlefield",
        Godot.Label l => $"Label \"{(l.Text.Length > 40 ? l.Text[..40] + "…" : l.Text)}\"",
        _ => control.GetType().Name,
    };

    // ---- waiting, reporting ----

    // The real mouse pointer may rest over (or cross) the window, and hovering over the battlefield moves its cursor.
    // The keyboard checks make the battlefield ignore the mouse first, so only their keys move the cursor; the mouse
    // checks turn it back on. The real pointer is never moved.
    // ---- QoL H5: consistent controls ----

    // The bar's buttons carry the key that does the same ("Move · M"); while an action is being chosen the panel lists
    // Space, Backspace and Esc under its buttons. Then, for every action the unit can start now: Esc cancels it, and so
    // does a right-click, and neither sends anything or leaves a mark on the battlefield.
    private async Task ControlsChecks(BoardView board, string lastCommand)
    {
        var interaction = board.Interaction;
        if (interaction.Mode != InteractionMode.None)
        {
            await KeyPress(Key.Escape);
        }
        // The acting unit selected again, so its bar is up (an earlier right-click may have closed it).
        if (board.Scene?.Models.FirstOrDefault(m => m.Active) is { } acting)
        {
            board.Select(acting.Id);
        }
        await Frames(3);
        var texts = board.BarTexts;
        var starts = interaction.BarOffered.Where(m => m != InteractionMode.Place).ToList();
        var keysShown = starts.Count > 0 && starts.All(m => texts.Contains($"{Interaction.Words(m)} · {Interaction.Key(m)}"));
        var keysHidden = ((Main)_main).PanelKeysText.Length == 0;
        Check("board-keys-on-buttons", keysShown && keysHidden,
            $"bar: {string.Join(" / ", texts)}; actions {string.Join(", ", starts)}; panel keys line hidden with no action: {keysHidden}");
        var results = new List<string>();
        var ok = starts.Count > 0;
        board.GrabFocus();
        foreach (var mode in starts)
        {
            foreach (var how in new[] { "Esc", "right-click" })
            {
                await KeyPress(Enum.Parse<Key>(Interaction.Key(mode)));
                await Frames(2);
                var started = interaction.Mode == mode;
                var keysLine = ((Main)_main).PanelKeysText == UnitPanelView.KeysLine;
                if (how == "Esc")
                {
                    await KeyPress(Key.Escape);
                }
                else
                {
                    await MouseOn(board);
                    var spot = board.Scene is { } scene ? FreeSpot(board, scene) : null;
                    if (spot is { } at)
                    {
                        var global = board.GetGlobalTransformWithCanvas() * at;
                        foreach (var pressed in new[] { true, false })
                        {
                            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = pressed, Position = global, GlobalPosition = global });
                            await Frames(2);
                        }
                    }
                    await MouseOff(board);
                    board.GrabFocus();
                }
                await Frames(2);
                var cancelled = interaction.Mode == InteractionMode.None && interaction.Pending is null && board.OverlayTexts.Count == 0 && Section("LAST COMMAND") == lastCommand;
                ok &= started && keysLine && cancelled;
                results.Add($"{mode} {how}: started {started}, keys line {keysLine}, cancelled {cancelled}");
                if (interaction.Mode != InteractionMode.None)
                {
                    await KeyPress(Key.Escape);
                }
            }
        }
        Check("board-esc-cancels-everywhere", ok, string.Join("; ", results));
    }

    // ---- QoL H2: double-click, J, camera keys, reset ----

    private async Task DoubleClick(BoardView board, Vector2 local)
    {
        var global = board.GetGlobalTransformWithCanvas() * local;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = global, GlobalPosition = global });
        await Frames(1);
        foreach (var (pressed, twice) in new[] { (true, false), (false, false), (true, true), (false, false) })
        {
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, DoubleClick = twice, Position = global, GlobalPosition = global });
            await Frames(2);
        }
        await Frames(2);
    }

    private static bool Close(Vector3 a, double x, double y) => Math.Abs(a.X - x) < 0.05 && Math.Abs(a.Z - y) < 0.05;

    // ---- QoL I3: the your-turn alert and sounds (first match window) ----

    private bool _soundOn;
    private int _soundFrom;
    private string _silentWhileOff = "";
    private bool _alertArmed;
    private bool _alertChecked;
    private int _attentionBefore;

    // Sound is off at first: nothing plays while events come in. At this window's first activation it is turned on.
    // Once, while it is the opponent's move, the window stands in for one not in front; when the move turns to it,
    // the title says so and it asks for attention once; in front again, the title is back.
    private void TurnAlertStep(BoardView? board)
    {
        var main = (Main)_main;
        if (!_soundOn && board?.Interaction.Available.Count > 0 && main.LogSounds.Any(r => r.Sound is not null))
        {
            _soundOn = true;
            var cues = main.LogSounds.Count(r => r.Sound is not null);
            _silentWhileOff = $"{cues} events with a sound while off, {main.SoundPlayer.Played.Count} played, Sound on: {main.CurrentSettings.Sound}";
            _silentWhileOff = main.SoundPlayer.Played.Count == 0 && !main.CurrentSettings.Sound ? "OK " + _silentWhileOff : _silentWhileOff;
            main.ChooseSound(true);
            _soundFrom = main.LogSounds.Count == 0 ? 0 : main.LogSounds[^1].Seq;
        }
        if (_soundOn && !_alertChecked && !_alertArmed && !main.YourMove && board?.Scene is not null && Hint() is null)
        {
            _alertArmed = true;
            _attentionBefore = main.AttentionRequests;
            main.FocusOverride = false;
        }
        else if (_alertArmed && main.YourMove)
        {
            _alertArmed = false;
            _alertChecked = true;
            var title = main.WindowTitle;
            var asked = main.AttentionRequests - _attentionBefore;
            main.FocusOverride = true;
            var after = main.WindowTitle;
            main.FocusOverride = null;
            Check("turn-alert", title.StartsWith(TurnAlert.Prefix, StringComparison.Ordinal) && asked == 1 && !after.StartsWith(TurnAlert.Prefix, StringComparison.Ordinal),
                $"not in front when the move turned: title '{title}', asked for attention {asked} time(s); in front again: title '{after}'");
        }
    }

    // Every new event after Sound was turned on played its sound (activations, passed and failed rolls, scoring), in
    // order, and none while it was off; old events of a catch-up play nothing.
    private void SoundEndChecks(BoardView? board)
    {
        var main = (Main)_main;
        var skipped = board?.Skipped ?? [];
        var expected = main.LogSounds.Where(r => r.Seq > _soundFrom && !r.Replayed && r.Sound is not null && !skipped.Any(k => r.Seq > k.From && r.Seq <= k.To))
            .Select(r => r.Sound!.Value).ToList();
        var played = main.SoundPlayer.Played.Where(c => c != SoundCue.YourMove).ToList();
        var yourMove = main.SoundPlayer.Played.Count(c => c == SoundCue.YourMove);
        var same = played.Count >= expected.Count && played.Skip(played.Count - expected.Count).SequenceEqual(expected);
        Check("sound-cues", _soundOn && _silentWhileOff.StartsWith("OK ", StringComparison.Ordinal) && expected.Count > 0 && same && yourMove <= main.AttentionRequests,
            $"{_silentWhileOff}; after Sound on: {expected.Count} events with a sound, {played.Count} played, same order: {same}; your-move sounds {yourMove} (attention asked {main.AttentionRequests})");
    }

    // ---- QoL I1: combat-log clicks and the key sheet ----

    // A click on a combat-log row rings exactly the models its event names. With them on screen the camera stays; with
    // them off screen it centres on them, keeping the zoom. Nothing is selected, no action starts and nothing is sent.
    private async Task LogClickChecks(BoardView board)
    {
        // Stage N3: in the combat log's drawer, opened for the check and closed after it.
        ((Main)_main).OpenLog(true);
        await Frames(4);
        try
        {
            await LogClickSteps(board);
        }
        finally
        {
            ((Main)_main).OpenLog(false);
        }
    }

    private async Task LogClickSteps(BoardView board)
    {
        var main = (Main)_main;
        var log = main.CombatLog.GetGlobalRect();
        var row = main.LogRowModels.Where(r => r.Models.Count > 0).Reverse()
            .Select(r => (r.Seq, r.Models, Rect: main.LogRowRect(r.Seq))).FirstOrDefault(r => r.Rect is { } box && log.HasPoint(box.GetCenter()));
        if (row.Rect is not { } rect)
        {
            Check("log-click-points-out", false, "no combat-log row naming a model in view");
            return;
        }
        var interaction = board.Interaction;
        if (interaction.Mode != InteractionMode.None)
        {
            await KeyPress(Key.Escape);
        }
        var (selected, lastCommand, events) = (board.Selected?.Id, Section("LAST COMMAND"), Lines(LogText()).Count);
        board.Fit();
        await Frames(3);
        var target = board.CameraTarget;
        var zoom = board.Zoomed;
        await ClickAt(rect.GetCenter());
        // Lag fix (2026-10-30): picking a row repaints only the rows whose marker changed (this one, and one picked before),
        // not the whole log, and the picked row shows its marker.
        // (The newest row keeps its ▶, so picking it changes no marker.)
        var (painted, rows) = (main.LogRowsPainted, main.LogRowCount);
        var newestPicked = main.LogRowModels[^1].Seq == row.Seq;
        var dots = main.LogRows.Count(r => r.Marker == "•");
        Check("log-repaints-changed-rows", rows > 10 && painted <= 2 && (newestPicked || painted >= 1) && dots == (newestPicked ? 0 : 1),
            $"{painted} of {rows} rows painted again after picking row {row.Seq} (newest: {newestPicked}); rows marked •: {dots}");
        var wanted = string.Join(",", row.Models.Select(m => m.Value).Order(StringComparer.Ordinal));
        var ringed = string.Join(",", board.PointedOut.Select(m => m.Value).Order(StringComparer.Ordinal));
        var stayed = board.CameraTarget == target;
        // Then with the camera on a far corner (the models off screen): the camera centres on them, same zoom.
        var scene = board.Scene!;
        var models = row.Models.Select(id => scene.Find(id)).OfType<ModelShape>().ToList();
        var far = new Vector2(models.Average(m => m.X) < scene.Width / 2 ? (float)scene.Width : 0, models.Average(m => m.Y) < scene.Depth / 2 ? (float)scene.Depth : 0);
        board.LookAtTable(far, 6);
        await Frames(4);
        var offBefore = models.All(m => !board.InView(board.ScreenOf(m.X, m.Y, m.Standing), 0.05f));
        var zoomFar = board.Zoomed;
        await ClickAt(rect.GetCenter());
        var centred = Math.Abs(board.CameraTarget.X - models.Average(m => m.X)) < 0.05 && Math.Abs(board.CameraTarget.Z - models.Average(m => m.Y)) < 0.05
            && Math.Abs(board.Zoomed - zoomFar) < 0.01f;
        var nothing = board.Selected?.Id == selected && interaction.Mode == InteractionMode.None && interaction.Pending is null
            && Section("LAST COMMAND") == lastCommand && Lines(LogText()).Count == events;
        Check("log-click-points-out", main.PickedLogRow == row.Seq && ringed == wanted && stayed && offBefore && centred && nothing,
            $"row {row.Seq} names {wanted}; ringed {ringed}; camera kept while on screen: {stayed} (zoom {zoom:0.0}); off screen first: {offBefore}, then centred at the same zoom: {centred}; nothing selected or sent: {nothing}");
        board.Fit();
        await Frames(3);
    }

    // ? opens one sheet with every key (the same list as the Menu), and Esc closes it.
    private async Task KeySheetCheck(BoardView board)
    {
        var main = (Main)_main;
        board.GrabFocus();
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.Slash, PhysicalKeycode = Key.Slash, ShiftPressed = true, Unicode = '?', Pressed = pressed });
            await Frames(2);
        }
        await Until(() => main.KeySheetFitted ? "fitted" : null, 5, "key-sheet-fitted");
        await Frames(2);
        var shown = main.KeySheetText;
        var caps = KeyCapProblems();
        await KeyPress(Key.Escape);
        await Frames(3);
        var closed = main.KeySheetText.Length == 0;
        Check("key-sheet", shown == KeySheet.Text && BoardInfo().Contains(KeySheet.Text, StringComparison.Ordinal) && closed,
            $"? opened {(shown.Length > 0 ? $"{shown.Split('\n').Length} lines" : "nothing")}; same as the Menu's: {BoardInfo().Contains(KeySheet.Text, StringComparison.Ordinal)}; Esc closed it: {closed}");
        if (!closed)
        {
            main.CloseKeySheet();
        }
        // Stage K1: every key is a bold key cap, and the whole sheet is in the window with nothing to scroll, at the
        // text sizes and interface scales a player can choose (100%, text 150%, scale 150%).
        var problems = new List<string>();
        if (caps.Count > 0)
        {
            problems.Add($"text 100%, scale 100%: {string.Join("; ", caps)}");
        }
        foreach (var (text, scale) in new[] { (2, 0), (0, 2) })
        {
            main.ChooseTextSize(text);
            main.ChooseScale(scale);
            await Frames(8);
            main.OpenKeySheet();
            await Until(() => main.KeySheetFitted ? "fitted" : null, 5, "key-sheet-fitted");
            await Frames(2);
            var found = KeyCapProblems();
            if (found.Count > 0)
            {
                problems.Add($"text {ClientSettings.TextScales[text] * 100:0}%, scale {ClientSettings.InterfaceScales[scale] * 100:0}%: {string.Join("; ", found)}");
            }
            await Shot($"key-sheet-text{text}-scale{scale}");
            main.CloseKeySheet();
            await Frames(3);
        }
        main.ChooseTextSize(0);
        main.ChooseScale(0);
        await Frames(8);
        Check("key-sheet-keys", problems.Count == 0,
            problems.Count == 0 ? $"{KeySheet.Keys.Count()} keys, each a bold key cap inside the sheet, the sheet inside the window, at text 100/150% and scale 100/150%" : string.Join(" | ", problems));
    }

    // What is wrong with the open key sheet: a key with no key cap, a cap that is not bold or not visible, a cap outside
    // the sheet, or the sheet outside the window.
    private List<string> KeyCapProblems()
    {
        var main = (Main)_main;
        var problems = new List<string>();
        var caps = main.KeyCaps;
        if (caps.Count == 0)
        {
            problems.Add("the sheet is not open");
            return problems;
        }
        var sheet = main.KeySheetRect;
        var window = _main.GetViewportRect();
        // The sheet's title bar sits above its rectangle.
        var title = main.KeySheetTitleHeight;
        if (sheet.Position.X < window.Position.X - 1 || sheet.Position.Y - title < window.Position.Y - 1 || sheet.End.X > window.End.X + 1 || sheet.End.Y > window.End.Y + 1)
        {
            problems.Add($"sheet {sheet} outside the window {window}");
        }
        var inside = new Rect2(Vector2.Zero, sheet.Size);
        foreach (var key in KeySheet.Keys)
        {
            if (!caps.Any(c => c.Text == key))
            {
                problems.Add($"no key cap for {key}");
            }
        }
        foreach (var cap in caps)
        {
            var bold = cap.GetThemeFont("font") is FontVariation { VariationEmbolden: > 0 };
            var rect = cap.GetGlobalRect();
            if (!bold || !cap.IsVisibleInTree() || rect.Size.X < 4 || !inside.Encloses(rect.Grow(-0.5f)))
            {
                problems.Add($"{cap.Text}: bold {bold}, visible {cap.IsVisibleInTree()}, at {rect} in a sheet of {sheet.Size}");
            }
        }
        return problems;
    }

    private async Task ClickAt(Vector2 at)
    {
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await Frames(2);
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at });
            await Frames(2);
        }
        await Frames(2);
    }

    // With no action chosen: a double-click on a unit selects it and centres on it at the same zoom; again, it zooms in;
    // a double-click on an Objective centres on the objective. Nothing is sent; the action stays None.
    private async Task DoubleClickChecks(BoardView board, BoardScene scene, string lastCommand)
    {
        var field = new Rect2(Vector2.Zero, board.Size);
        var before = board.Selected?.Id;
        // The selected unit, else an enemy: a first click on another of your own units could try to switch the activation.
        var unit = scene.Models.Where(m => m.Id == before || !m.Yours).OrderBy(m => m.Id == before ? 0 : 1)
            .FirstOrDefault(m => board.ScreenOf(m.X, m.Y, m.Standing) is { } p && field.HasPoint(p) && Clickable(board, p) && board.ModelAt(p)?.Id == m.Id);
        var detail = "no selected or enemy unit on screen";
        var ok = false;
        if (unit is not null)
        {
            var zoom = board.Zoomed;
            await DoubleClick(board, board.ScreenOf(unit.X, unit.Y, unit.Standing)!.Value);
            var centred = Close(board.CameraTarget, unit.X, unit.Y) && Math.Abs(board.Zoomed - zoom) < 0.01f && board.Selected?.Id == unit.Id && board.FocusKey == $"model:{unit.Id.Value}";
            var again = board.ScreenOf(unit.X, unit.Y, unit.Standing) is { } p2 && field.HasPoint(p2) && Clickable(board, p2);
            if (again)
            {
                await DoubleClick(board, board.ScreenOf(unit.X, unit.Y, unit.Standing)!.Value);
            }
            var closer = again && board.Zoomed < zoom - 0.01f && Close(board.CameraTarget, unit.X, unit.Y);
            ok = centred && closer;
            detail = $"{unit.Name}: centred at the same zoom ({zoom:0.0}) and selected: {centred}; again: zoom {board.Zoomed:0.0}, closer: {closer}";
        }
        var objectiveOk = false;
        board.Fit();
        await Frames(3);
        var objective = scene.Terrain.Where(t => t.Objective).FirstOrDefault(t => board.ScreenOf(t.Area.CentreX, t.Area.CentreY, t.Height) is { } p && field.HasPoint(p) && Clickable(board, p) && board.ModelAt(p) is null);
        if (objective is not null)
        {
            await DoubleClick(board, board.ScreenOf(objective.Area.CentreX, objective.Area.CentreY, objective.Height)!.Value);
            objectiveOk = Close(board.CameraTarget, objective.Area.CentreX, objective.Area.CentreY) && board.FocusKey == $"objective:{objective.Id}";
            detail += $"; objective {objective.Id} centred: {objectiveOk}";
        }
        else
        {
            detail += "; no objective clear of models on screen";
        }
        var nothing = board.Interaction.Mode == InteractionMode.None && board.Interaction.Pending is null && Section("LAST COMMAND") == lastCommand;
        Check("board-double-click-centres", ok && objectiveOk && nothing, $"{detail}; nothing sent: {nothing}");
        // Put the view and the selection back for the checks that follow.
        board.Select(before);
        board.Fit();
        await Frames(3);
    }

    // Decision D2: in Shoot, a double-click on the chosen target is one click: it never sends (a second, separate click
    // or Space does).
    private async Task DoubleClickTargetCheck(BoardView board, string lastCommand)
    {
        var interaction = board.Interaction;
        if (interaction.Target is not { } target || board.Scene?.Find(target) is not { } shape || await ClickableSpotOf(board, target) is not { } spot)
        {
            Check("board-double-click-target-no-send", false, "no chosen target on screen");
            return;
        }
        var legal = interaction.Preview?.Legal == true;
        await MouseOn(board);
        var global = board.GetGlobalTransformWithCanvas() * spot;
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, DoubleClick = pressed, Position = global, GlobalPosition = global });
            await Frames(2);
        }
        await Frames(3);
        await MouseOff(board);
        Check("board-double-click-target-no-send", interaction.Target == target && interaction.Pending is null && Section("LAST COMMAND") == lastCommand && interaction.IsTarget,
            $"double-click on the chosen target {shape.Name} (preview legal: {legal}): target kept: {interaction.Target == target}; nothing sent: {interaction.Pending is null && Section("LAST COMMAND") == lastCommand}; still choosing: {interaction.IsTarget}");
    }

    // Camera keys and the wheel change only the camera: not the action, the target, the selection, and they send nothing.
    // Then Shift+F resets the view: angled, facing north, the whole table.
    private async Task CameraKeysCheck(BoardView board, string lastCommand)
    {
        var interaction = board.Interaction;
        var (mode, target, selected, version) = (interaction.Mode, interaction.Target, board.Selected?.Id, interaction.Version);
        board.GrabFocus();
        foreach (var key in new[] { Key.Left, Key.Right, Key.Up, Key.Down, Key.Equal, Key.Minus, Key.Q, Key.E, Key.Home, Key.F })
        {
            await KeyPress(key);
        }
        await MouseOn(board);
        var middle = board.GetGlobalTransformWithCanvas() * (board.Size / 2);
        foreach (var wheel in new[] { MouseButton.WheelUp, MouseButton.WheelDown })
        {
            // Press and release, as a real wheel does: a press alone leaves the board holding the mouse.
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = wheel, Pressed = pressed, Position = middle, GlobalPosition = middle });
                await Frames(2);
            }
        }
        await MouseOff(board);
        var unchanged = interaction.Mode == mode && interaction.Target == target && board.Selected?.Id == selected && interaction.Pending is null
            && Section("LAST COMMAND") == lastCommand && interaction.Version == version;
        Check("board-camera-keys-change-nothing", unchanged,
            $"after arrows, + -, Q E, Home, F and the wheel: mode {interaction.Mode} (was {mode}), target {interaction.Target?.Value} (was {target?.Value}), selected {board.Selected?.Id.Value} (was {selected?.Value}), preview version {interaction.Version} (was {version}); nothing sent: {Section("LAST COMMAND") == lastCommand}");
        await KeyPress(Key.Q);
        await KeyPress(Key.T);
        var turned = board.Yaw != 0 && board.TopDown;
        await KeyPress(Key.F, shift: true);
        await Frames(3);
        Check("board-reset-view", turned && board.Yaw == 0 && !board.TopDown && board.TableInView(0) && interaction.Mode == mode && interaction.Target == target,
            $"turned and top-down first: {turned}; after Shift+F: yaw {board.Yaw}, top-down {board.TopDown}, whole table in view {board.TableInView(0)}; action kept: {interaction.Mode == mode && interaction.Target == target}");
    }

    // J chooses the next unit the rules offer to activate, as a click would (nothing sent); Shift+J the previous. The
    // camera stays put while that unit is on screen.
    private async Task NextEligibleCheck(BoardView board, IReadOnlyList<Rules.Core.State.ModelId> units, Func<bool> nothingSent)
    {
        var scene = board.Scene!;
        var interaction = board.Interaction;
        var field = new Rect2(Vector2.Zero, board.Size);
        var expected = scene.NextEligible(board.Selected?.Id, interaction.CanChoose)!.Id;
        bool OnScreen(Rules.Core.State.ModelId id) => scene.Find(id) is { } m && board.ScreenOf(m.X, m.Y, m.Standing) is { } p && field.HasPoint(p);
        var camera = board.CameraTarget;
        var shown = OnScreen(expected);
        board.GrabFocus();
        await KeyPress(Key.J);
        await Frames(3);
        var first = interaction.Chosen;
        var cameraOk = !shown || board.CameraTarget == camera;
        var next = scene.NextEligible(first, interaction.CanChoose)!.Id;
        await KeyPress(Key.J);
        await Frames(3);
        var second = interaction.Chosen;
        await KeyPress(Key.J, shift: true);
        await Frames(3);
        var back = interaction.Chosen;
        Check("board-next-eligible", first == expected && board.Selected?.Id == first && second == next && back == first && units.Contains(first!.Value) && units.Contains(second!.Value)
            && cameraOk && nothingSent(),
            $"J chose {first?.Value} (expected {expected.Value}), then {second?.Value} (expected {next.Value}), Shift+J {back?.Value}; the rules offer {string.Join(", ", units.Select(u => u.Value))}; camera kept while on screen: {cameraOk}; nothing sent: {nothingSent()}");
    }

    // Stage N3: where a model is on screen once no box on the battlefield covers it, centring the camera on it first when
    // one does (as a player would); null when it still cannot be clicked.
    private async Task<Vector2?> ClickableSpotOf(BoardView board, Rules.Core.State.ModelId id)
    {
        if (board.Scene?.Find(id) is not { } model)
        {
            return null;
        }
        if (board.ScreenOf(model.X, model.Y, model.Standing) is not { } seen || !Clickable(board, seen))
        {
            board.CentreOn(id);
            await Frames(8);
        }
        return board.ScreenOf(model.X, model.Y, model.Standing) is { } spot && Clickable(board, spot) ? spot : null;
    }

    // ---- QoL H1: pointing at a model ----

    // Moves the pointer (a synthetic event, never the real mouse) over a model and waits until the battlefield and the
    // panel show it as pointed at.
    private async Task<bool> PointAt(BoardView board, Rules.Core.State.ModelId id)
    {
        // Run 267: the pointer landed on a box on the battlefield, not on the model.
        if (await ClickableSpotOf(board, id) is not { } spot)
        {
            return false;
        }
        var global = board.GetGlobalTransformWithCanvas() * spot;
        // The motion is sent again every frame until the model shows as pointed at: on Windows the real mouse, outside
        // the window, can make the battlefield forget a synthetic pointer before the hover is read (run at ba86efb).
        return await Until(() =>
        {
            if (board.Hovered?.Id == id && ((Main)_main).PointingText.Length > 0)
            {
                return "ok";
            }
            Input.ParseInputEvent(new InputEventMouseMotion { Position = global, GlobalPosition = global });
            return null;
        }, 3, "pointing") is not null;
    }

    // With no action chosen: pointing at an enemy rings it, draws its id as large as the selected one's and adds its state
    // and the rules' distance to the panel. Nothing is selected, chosen, sent or written over the battlefield.
    private async Task HoverInspectCheck(BoardView board, BoardScene scene, string lastCommand)
    {
        var field = new Rect2(Vector2.Zero, board.Size);
        bool OnScreen(ModelShape m, bool clear) => !m.Yours && m.Id != board.Selected?.Id && board.ScreenOf(m.X, m.Y, m.Standing) is { } p && field.HasPoint(p) && (!clear || Clickable(board, p));
        var foe = scene.Models.FirstOrDefault(m => OnScreen(m, true)) ?? scene.Models.FirstOrDefault(m => OnScreen(m, false));
        if (foe is null)
        {
            Check("board-hover-inspect", false, "no enemy model on screen to point at");
            return;
        }
        var selected = board.Selected?.Id;
        var overlay = board.OverlayTexts.Count;
        var pointed = await PointAt(board, foe.Id);
        var text = ((Main)_main).PointingText;
        var lines = text.Split('\n');
        var bigger = selected is not { } s || board.IdFontSize(foe.Id) == board.IdFontSize(s);
        var distance = selected is null || lines.Any(l => l.EndsWith($" from {UnitPanel.ShortId(selected.Value)} (base to base)", StringComparison.Ordinal));
        Check("board-hover-inspect", pointed && lines[0] == UnitPanelView.PointingPrefix + UnitPanel.Heading(foe) && lines.Length >= 2
            && lines[1].Contains(Words.Status(foe.Status), StringComparison.Ordinal) && distance && board.HoverRingShown && bigger
            && board.Selected?.Id == selected && board.Interaction.Mode == InteractionMode.None && Section("LAST COMMAND") == lastCommand && board.OverlayTexts.Count == overlay,
            $"pointing at {foe.Name}: {pointed}; panel: {text.Replace('\n', '|')}; ring: {board.HoverRingShown}; id size {board.IdFontSize(foe.Id)} (selected {(selected is { } t ? board.IdFontSize(t) : null)}); selection kept: {board.Selected?.Id == selected}; nothing sent: {Section("LAST COMMAND") == lastCommand}; battlefield texts {overlay} -> {board.OverlayTexts.Count}");
    }

    // In Shoot: pointing at an enemy that is not the chosen target shows, in the panel, the rules' facts about it as a
    // target and whether it can be chosen (the same check as a click), and chooses nothing.
    private async Task HoverTargetCheck(BoardView board, ModelShape other, string lastCommand)
    {
        var interaction = board.Interaction;
        var chosen = interaction.Target;
        var pointed = await PointAt(board, other.Id);
        var text = ((Main)_main).PointingText;
        var lines = text.Split('\n');
        var preview = interaction.PreviewOf(other.Id);
        var facts = preview?.Facts.Where(PreviewCard.IsTargetFact).Select(f => f.TrimEnd('.')).ToList() ?? [];
        var verdict = preview?.Refusal is { } r ? $"✕ {r.Text}" : "✓ can be the target: click to choose it";
        Check("board-hover-target-preview", pointed && preview is not null && lines[0] == UnitPanelView.PointingPrefix + UnitPanel.Heading(other)
            && facts.All(lines.Contains) && lines[^1] == verdict && interaction.Target == chosen && interaction.Pending is null && Section("LAST COMMAND") == lastCommand,
            $"pointing at {other.Name}: {pointed}; panel: {text.Replace('\n', '|')}; expected facts: {string.Join(" | ", facts)}; {verdict}; target kept: {interaction.Target == chosen}; nothing sent: {Section("LAST COMMAND") == lastCommand}");
    }

    private async Task MouseOff(BoardView board)
    {
        board.MouseFilter = Control.MouseFilterEnum.Ignore;
        await Frames(2);
    }

    private async Task MouseOn(BoardView board)
    {
        board.MouseFilter = Control.MouseFilterEnum.Stop;
        await Frames(2);
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        // A model still travelling (improvement 3) is drawn between two places: checks measure the drawing once it stops.
        for (var i = 0; i < 120 && Controls<BoardView>().Any(b => b.Gliding); i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    // Checks the condition every frame until it holds or the time runs out (bounded; no fixed sleeps).
    private async Task<T?> Until<T>(Func<T?> condition, double seconds, string what) where T : class
    {
        var deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (true)
        {
            if (condition() is { } value)
            {
                return value;
            }
            if (Time.GetTicksMsec() > deadline)
            {
                Write($"WAIT {what} timed out after {seconds}s");
                return null;
            }
            await Frames(1);
        }
    }

    private async Task Signal(string name, double seconds)
    {
        var path = System.IO.Path.Combine(_out, $"signal-{name}");
        Write($"WAIT signal {name}");
        if (await Until(() => System.IO.File.Exists(path) ? "ok" : null, seconds, $"signal-{name}") is null)
        {
            throw new TimeoutException($"the runner never sent '{name}'");
        }
    }

    private void Check(string id, bool pass, string detail)
    {
        if (!pass)
        {
            _failures++;
        }
        Write($"CHECK {id} {(pass ? "PASS" : "FAIL")} {detail.Replace('\n', '|')}");
    }

    private void Mark(string name, string value = "") => Write($"MARK {name} {value}".TrimEnd());

    private void Dump(string tag)
    {
        Write($"DUMP {tag} code={Label("Match code ")?.Text}");
        Write($"DUMP {tag} banner={Banner().Replace('\n', '|')}");
        Write($"DUMP {tag} match={Section("MATCH").Replace('\n', '|')}");
        Write($"DUMP {tag} models={Section("MODELS").Replace('\n', '|')}");
        Write($"DUMP {tag} log={string.Join("|", Lines(LogText()))}");
    }

    // A screenshot close to a model, for the reports; the camera fits the table again afterwards.
    private async Task CloseShot(BoardView board, Rules.Core.State.ModelId? id, string name)
    {
        if (!_screens)
        {
            return;
        }
        board.CentreOn(id, 16);
        await Frames(4);
        await Shot(name);
        board.Fit();
        await Frames(2);
    }

    private async Task Shot(string name)
    {
        if (!_screens)
        {
            return;
        }
        await Frames(3);
        var path = System.IO.Path.Combine(_out, $"{++_shots:00}-{name}.png");
        GetViewport().GetTexture().GetImage().SavePng(path);
        Write($"SHOT {path}");
    }

    private void Write(string line)
    {
        GD.Print($"UICHECK {_role} {line}");
        System.IO.File.AppendAllText(System.IO.Path.Combine(_out, $"{_role}.log"), $"{DateTime.UtcNow:HH:mm:ss.fff} {line}\n");
    }
}
