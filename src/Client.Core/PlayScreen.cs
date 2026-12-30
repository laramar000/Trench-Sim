using Rules.Core;
using Rules.Core.State;

namespace Client.Core;

// The match screen's logic with no drawing (web pivot, P3): a hot-seat, the Interaction (what is being chosen), the model
// selected, and one JSON-friendly PlayView of everything a screen shows. The browser draws the view and sends back actions;
// it decides nothing. The rules of what a click or key does are those of the Godot client's BoardView, kept here so they
// run once, on x64 as well (tests) and in WebAssembly.
public sealed class PlayScreen
{
    private readonly HotSeat _hot;
    private ModelId? _lastActive;
    private int _bannerSeq;
    private string? _banner;
    private Seat? _shown;
    private int _rev;

    public PlayScreen(HotSeat hot)
    {
        _hot = hot ?? throw new ArgumentNullException(nameof(hot));
        Interaction.Send = (command, label) => _hot.Controller.SendAsync(command, label);
        Interaction.NameOf = _hot.Controller.NameOf;
        Sync();
    }

    public Interaction Interaction { get; } = new();

    public ModelId? Selected { get; private set; }

    public BoardScene? Scene => _hot.Controller.Snapshot().Board;

    // What the shown seat's screen holds now. Call after anything that may have changed it (a server event, an action).
    public void Sync()
    {
        _hot.FollowIfNeeded();
        var snap = _hot.Controller.Snapshot();
        if (snap.Seat != _shown)
        {
            if (_shown is not null && snap.Seat is { } to)
            {
                _banner = HotSeat.TurnBanner(snap.State, to);
                _bannerSeq++;
            }
            _shown = snap.Seat;
        }
        Interaction.Update(snap.State, snap.Seat);
        if (Scene?.Find(Selected) is null)
        {
            Selected = null;
        }
        // When one of your models starts its activation, it becomes the selected model, so its action bar shows at once.
        var active = snap.State.ActiveModel is { } a && snap.State.FindModel(a)?.Seat == snap.Seat ? a : (ModelId?)null;
        if (active != _lastActive)
        {
            _lastActive = active;
            if (active is not null && Scene?.Find(active) is not null)
            {
                Selected = active;
            }
        }
        _rev++;
    }

    // ---- actions (each ends with Sync) ----

    public void Select(ModelId? id)
    {
        Selected = Scene?.Find(id)?.Id;
        Sync();
    }

    // A click on a model of yours that may activate chooses it to activate (nothing is sent until its first action).
    public void ChooseUnit(ModelId? id)
    {
        Selected = Scene?.Find(id)?.Id;
        if (id is { } wanted && Scene?.Find(wanted) is { Yours: true })
        {
            Interaction.Choose(wanted);
        }
        Sync();
    }

    public void Start(InteractionMode mode)
    {
        Interaction.Start(mode);
        Sync();
    }

    public async Task PressBarAsync(int index)
    {
        var bar = Interaction.Bar(Selected);
        if (index < 0 || index >= bar.Items.Count || !bar.Items[index].Enabled)
        {
            return;
        }
        var item = bar.Items[index];
        switch (item.Kind)
        {
            case BarKind.Start:
                Interaction.Start(item.Mode);
                break;
            case BarKind.Confirm:
                await Interaction.ConfirmAsync();
                break;
            case BarKind.Pick when item.Model is { } model:
                Interaction.PickToPlace(model);
                break;
            case BarKind.Undo:
                Interaction.RemovePoint();
                break;
            case BarKind.Legs:
                Interaction.ToggleLegs();
                break;
            case BarKind.Cancel:
                Interaction.Cancel();
                break;
            case BarKind.Decide when item.Command is { } answer:
                await Interaction.SendCommandAsync(answer, item.Label);
                break;
            case BarKind.Activate or BarKind.EndActivation when item.Command is { } command:
                var name = Scene?.Find(Selected)?.Name ?? "the model";
                await Interaction.SendCommandAsync(command, item.Kind == BarKind.Activate ? $"Activate {name}" : $"End {name}'s activation");
                break;
        }
        Sync();
    }

    // A choice from the hint list (the decision card and the menu's list): sent as it is; the server decides.
    public async Task PressHintAsync(int index)
    {
        var snap = _hot.Controller.Snapshot();
        if (index >= 0 && index < snap.Hints.Count)
        {
            await _hot.Controller.SendAsync(snap.Hints[index].Command, snap.Hints[index].Label);
        }
        Sync();
    }

    public void PickCombat(int index)
    {
        var entries = Interaction.CombatEntries();
        if (index >= 0 && index < entries.Count && entries[index].Enabled)
        {
            Interaction.ChooseCombat(entries[index].Mode, false, entries[index].Weapon);
        }
        Sync();
    }

    // A left click at a table point (inches), as BoardView.Click: the rules of what it does are the Interaction's.
    public async Task ClickAsync(double x, double y, bool shift = false)
    {
        var scene = Scene;
        var snapped = (X: Math.Round(x * 10) / 10, Y: Math.Round(y * 10) / 10);
        if (Interaction.Mines is { } laying)
        {
            laying.Click(snapped.X, snapped.Y);
            Sync();
            return;
        }
        if (Interaction.Terrain is { } placing)
        {
            if (placing.Click(x, y) is { } place)
            {
                await Interaction.SendCommandAsync(place, "Place terrain");
            }
            Sync();
            return;
        }
        if (Interaction.Mode == InteractionMode.None && Interaction.ScatterCircle() is not null)
        {
            if (Interaction.ScatterAt(x, y) is { } landing)
            {
                await Interaction.SendCommandAsync(landing, $"Land the attack at {TablePoint.Of(landing.At)}");
            }
            Sync();
            return;
        }
        if (Interaction.Mode == InteractionMode.None && Interaction.RaidClickAt(x, y) is { } raid)
        {
            await Interaction.SendCommandAsync(raid, raid is Rules.Core.Commands.PlaceCache ? "Place a Supply Cache" : "Set up a reinforcement");
            Sync();
            return;
        }
        var model = ModelAt(scene, x, y);
        if (Interaction.Chosen is { } chosen && model is { Yours: true } other && other.Id != chosen && Interaction.CanChoose(other.Id))
        {
            ChooseUnit(other.Id);
            return;
        }
        if (Interaction.Mode == InteractionMode.Combat)
        {
            // The attack is chosen first, from the Combat menu; a click on the battlefield chooses nothing until then.
        }
        else if (Interaction.IsTarget)
        {
            if (model is not null)
            {
                Interaction.SetTarget(model.Id);
            }
        }
        else if (Interaction.UsesCursor)
        {
            var result = Interaction.ClickAt(snapped.X, snapped.Y, shift);
            if (result == ClickResult.Send)
            {
                await Interaction.ConfirmAsync();
            }
        }
        else
        {
            ChooseUnit(model?.Id);
            return;
        }
        Sync();
    }

    private static ModelShape? ModelAt(BoardScene? scene, double x, double y)
    {
        if (scene is null)
        {
            return null;
        }
        foreach (var level in scene.StandingLevels)
        {
            if (scene.ModelAt(x, y, level) is { } found)
            {
                return found;
            }
        }
        return null;
    }

    public async Task ConfirmAsync()
    {
        if (Interaction.Mines is { Ready: true } laying)
        {
            await Interaction.SendCommandAsync(laying.Command, "Lay the Mine Markers");
        }
        else
        {
            await Interaction.ConfirmAsync();
        }
        Sync();
    }

    public void Cancel()
    {
        if (!Interaction.KeepActivation())
        {
            Interaction.Cancel();
        }
        Sync();
    }

    // Right click: cancels what is being chosen; with nothing, drops the selection.
    public void RightClick()
    {
        if (Interaction.Mode != InteractionMode.None || Interaction.Notice is not null)
        {
            Interaction.Cancel();
        }
        else if (Interaction.Pending is null)
        {
            Interaction.Choose(null);
            Selected = null;
        }
        Sync();
    }

    public void Undo()
    {
        if (Interaction.Mines is { } laying)
        {
            laying.Undo();
        }
        else
        {
            Interaction.RemovePoint();
        }
        Sync();
    }

    public void MineAction(string what)
    {
        if (Interaction.Mines is { } laying)
        {
            if (what == "clear")
            {
                laying.Clear();
            }
            else if (what == "fill")
            {
                laying.FillAtRandom(new Spread("web-mines"));
            }
        }
        Sync();
    }

    // The terrain being placed: hold another piece ("hold"), turn it, or place no more.
    public async Task TerrainAsync(string what, string? piece = null)
    {
        if (Interaction.Terrain is { } placing)
        {
            if (what == "hold" && piece is not null)
            {
                placing.Hold(piece);
            }
            else if (what == "turn")
            {
                placing.Turn();
            }
            else if (what == "stop")
            {
                await Interaction.SendCommandAsync(new Rules.Core.Commands.FinishTerrain(placing.Seat), "Place no more terrain");
            }
        }
        Sync();
    }

    public void Hover(double x, double y)
    {
        if (Interaction.Terrain is { } placing && Interaction.Pending is null)
        {
            placing.Hover(x, y);
            Sync();
            return;
        }
        if (Interaction.UsesCursor && Interaction.Mines is null && Interaction.Pending is null)
        {
            Interaction.SetCursor(Math.Round(x * 10) / 10, Math.Round(y * 10) / 10);
            Sync();
        }
    }

    public void SwitchSeat()
    {
        _hot.Switch();
        Sync();
    }

    // Online: "Rejoin now" after the connection dropped. The click also confirms taking the seat back from another window.
    public async Task RejoinAsync()
    {
        var snap = _hot.Controller.Snapshot();
        if (snap.CanRejoinNow)
        {
            await _hot.Controller.RejoinNowAsync(snap.RejoinNeedsConfirmation);
        }
        Sync();
    }

    public Task TickAsync(double nowSeconds) => TickInnerAsync(nowSeconds);

    private async Task TickInnerAsync(double nowSeconds)
    {
        if (await Interaction.TickAutoEndAsync(nowSeconds) is not null)
        {
            Sync();
        }
    }

    // A key, named as the browser names it (KeyboardEvent.key), as BoardView.HandleKey: the same keys do the same.
    public async Task KeyAsync(string key, bool shift = false)
    {
        var upper = key.Length == 1 ? key.ToUpperInvariant() : key;
        if (Interaction.Terrain is not null && upper == "R")
        {
            await TerrainAsync("turn");
            return;
        }
        var mode = upper switch
        {
            "L" => InteractionMode.Place,
            "M" => InteractionMode.Move,
            "D" => InteractionMode.Dash,
            "R" => InteractionMode.Retreat,
            "S" => InteractionMode.Shoot,
            "C" => InteractionMode.Combat,
            "X" => InteractionMode.Fight,
            "H" => InteractionMode.Treat,
            "B" => InteractionMode.Detonate,
            "I" => InteractionMode.Aim,
            "V" => InteractionMode.Fortify,
            "Y" => InteractionMode.Orthodoxy,
            "Z" => InteractionMode.LayHands,
            "W" => InteractionMode.Hide,
            _ => InteractionMode.None,
        };
        if (mode != InteractionMode.None)
        {
            Start(mode);
            return;
        }
        if (Interaction.Mode == InteractionMode.Combat && key.Length == 1 && char.IsDigit(key[0]))
        {
            var pick = key[0] switch
            {
                '1' => (InteractionMode.Shoot, 0),
                '2' => (InteractionMode.Charge, 0),
                '3' => (InteractionMode.Fight, 0),
                '4' => (InteractionMode.Shoot, 1),
                '5' => (InteractionMode.Fight, 1),
                '6' => (InteractionMode.Shoot, ModelProfile.GrenadeWeapon),
                '7' => (InteractionMode.Blast, 0),
                '8' => (InteractionMode.Blast, 1),
                '9' => (InteractionMode.Blast, ModelProfile.GrenadeWeapon),
                '0' => (InteractionMode.Fight, Interaction.ZeroKeyWeapon),
                _ => (InteractionMode.None, 0),
            };
            if (pick.Item1 != InteractionMode.None)
            {
                Interaction.ChooseCombat(pick.Item1, true, pick.Item2);
                Sync();
                return;
            }
        }
        if (Interaction.Mode == InteractionMode.None && upper == "A")
        {
            if (Scene?.Find(Selected) is { Yours: true } model)
            {
                await Interaction.ActivateAsync(model.Id);
            }
            Sync();
            return;
        }
        var step = shift ? Interaction.BigStep : Interaction.Step;
        switch (key)
        {
            case "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" when Interaction.UsesCursor:
                Interaction.MoveCursor(key == "ArrowLeft" ? -step : key == "ArrowRight" ? step : 0, key == "ArrowUp" ? -step : key == "ArrowDown" ? step : 0);
                break;
            case "Enter":
                if (Interaction.IsPath)
                {
                    if (Interaction.ClickAt(Interaction.Cursor.X, Interaction.Cursor.Y, waypoint: true) == ClickResult.Send)
                    {
                        await Interaction.ConfirmAsync();
                    }
                }
                else
                {
                    await ConfirmAsync();
                    return;
                }
                break;
            case " ":
                await ConfirmAsync();
                return;
            case "Backspace":
                Interaction.RemovePoint();
                break;
            case "k" or "K":
                Interaction.ToggleClimbSides();
                break;
            case "Escape":
                Cancel();
                return;
            case "n" or "N" when Interaction.Mode != InteractionMode.None:
                Interaction.NextChoice(!shift);
                break;
            case "p" or "P" when Interaction.Mode != InteractionMode.None:
                Interaction.NextChoice(false);
                break;
            case "n" or "N" or "p" or "P":
                Selected = Scene?.Next(Selected, upper == "N" && !shift)?.Id;
                break;
            case "j" or "J" when Interaction.Mode == InteractionMode.None:
                Selected = Scene?.NextEligible(Selected, Interaction.CanChoose, !shift)?.Id ?? Selected;
                break;
            case "Tab":
                SwitchSeat();
                return;
        }
        Sync();
    }

    // ---- the view ----

    // The connection indicator (battlefield UI 3, stage U3): bars by the last round trip, the state in a word, and the details card.
    private ConnectionView LinkView(ScreenState snap)
    {
        var controller = _hot.Controller;
        var bars = ConnectionQuality.Bars(snap.Connection, snap.RoundTrips ?? RoundTrips.None);
        return new ConnectionView
        {
            Bars = bars ?? -1,
            Word = ConnectionQuality.StateWord(snap.Connection),
            Details = [.. ConnectionQuality.Details(snap, controller.Endpoint.ToString(), controller.Now)],
        };
    }

    // The HUD (proposal G3, stage U2): the top-left block, the status line under it, and the top-centre.
    private HudView HudOf(ScreenState snap)
    {
        var waiting = snap.Feedback?.Kind == FeedbackKind.Sending;
        var places = TopHud.Split(snap.View, snap.Board, snap.Log, snap.Seat, waiting, Interaction.Prompt);
        return new HudView { Left = places.Left, Status = places.Status, Centre = places.Centre };
    }

    // The end of the match (stage U6): the result large and coloured, the scores and why; under Details the result line, the final hash, the summary.
    private ResultView? ResultOf(ScreenState snap)
    {
        var result = MatchResultView.Of(snap.State, snap.Seat, !_hot.IsOnline && _hot.Computer is null, snap.End);
        if (result is null)
        {
            return null;
        }
        return new ResultView
        {
            Headline = result.Headline,
            Tone = result.Tone.ToString(),
            Score = result.Score,
            Reason = result.Reason,
            Deeds = result.Deeds,
            Details = snap.End is { } end ? [.. end.Lines()] : [],
            Summary = snap.End?.Summary is { } summary ? [.. summary.Lines()] : [],
            Hash = snap.End?.Hash,
            Aborted = snap.End?.Aborted == true,
        };
    }

    // The unit card (stage U4): its closed form (the tab) and the lines it opens to.
    private PanelView PanelOf(ScreenState snap)
    {
        var view = UnitPanel.Of(snap.State, snap.Board, Interaction, snap.Seat, Scene?.Find(Selected), null, null, TopHud.LastScoring(snap.Log));
        return new PanelView { Tab = view.Tab, Lines = [.. view.Shown()], Refusal = view.Refusal, Abilities = RosterBuilder.AbilitiesOfUnit(view.UnitType) };
    }

    // The scenario card (key G): the scenario's scoring and endings, and who controls each objective now. On request.
    public string ScenarioCardJson(System.Text.Json.JsonSerializerOptions options)
    {
        var snap = _hot.Controller.Snapshot();
        var card = ScenarioCard.Of(snap.State, snap.Seat);
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            title = card.Title,
            lines = card.Lines,
            rows = card.Rows.Select(r => new { id = r.ObjectiveId, text = r.Text }),
            projection = card.Projection,
        }, options);
    }

    // The key sheet (key ?): every key and mouse use, in groups.
    public static string KeySheetJson(System.Text.Json.JsonSerializerOptions options) => System.Text.Json.JsonSerializer.Serialize(new
    {
        title = KeySheet.Title,
        groups = KeySheet.Groups.Select(g => new { group = g.Group, entries = g.Entries.Select(e => new { keys = e.Keys, what = e.What }) }),
    }, options);

    private static bool OnTable(Rules.Core.Commands.Command command, ActionBar bar) =>
        ActionHints.IsDecision(command) || command is Rules.Core.Commands.ActivateModel || bar.Items.Any(i => i.Command == command);

    public PlayView View()
    {
        var snap = _hot.Controller.Snapshot();
        var bar = Interaction.Bar(Selected);
        var preview = Interaction.Mode == InteractionMode.None ? null : Interaction.Preview;
        var combat = Interaction.Mode == InteractionMode.Combat ? Interaction.CombatEntries() : [];
        var verdicts = Interaction.IsTarget ? Interaction.TargetVerdicts() : [];
        var view = snap.View;
        return new PlayView
        {
            Rev = _rev,
            Seat = snap.Seat is { } s ? Words.SeatLetter(s) : "",
            Connected = snap.Connection == ConnectionState.Connected,
            LinkText = snap.Connection == ConnectionState.Connected ? null : snap.ConnectionText,
            OpponentAway = snap.OpponentAway,
            CanRejoin = snap.CanRejoinNow,
            Status = view.Status,
            Turn = view.Turn,
            Phase = view.Phase,
            YourMove = view.YourMove,
            Seats = [.. view.Seats.Select(x => x.Text)],
            Activation = view.Activation,
            Pending = view.Pending,
            Roll = view.Roll,
            Outcome = view.Outcome,
            Ended = snap.State.Phase == Phase.Ended,
            Banner = _banner,
            BannerSeq = _bannerSeq,
            Scene = snap.Board,
            Selected = Selected?.Value,
            SelectedText = Scene?.Find(Selected)?.Text,
            Bar = new BarView
            {
                Anchor = bar.Anchor?.Value,
                Stats = bar.Items.Count > 0 ? Interaction.Stats : null,
                Items = [.. bar.Items.Select((i, n) => new BarItemView { Index = n, Kind = i.Kind.ToString(), Label = i.Label, Tip = i.Tip, Enabled = i.Enabled, Key = i.Key, On = i.On })],
            },
            Combat = [.. combat.Select((c, n) => new CombatView { Index = n, Label = c.Label, Key = c.Key, Enabled = c.Enabled, Why = c.Why, Targets = c.Targets })],
            Mode = Interaction.Mode.ToString(),
            ModeWords = Interaction.Mode == InteractionMode.None ? "" : Interaction.Words(Interaction.Mode),
            Lines = [.. Interaction.Lines()],
            UsesCursor = Interaction.UsesCursor,
            IsTarget = Interaction.IsTarget,
            IsPath = Interaction.IsPath,
            Cursor = Interaction.UsesCursor ? new PointView(Interaction.Cursor.X, Interaction.Cursor.Y) : null,
            Reach = Interaction.Mode == InteractionMode.None ? null : Interaction.Reach(),
            Waypoints = [.. Interaction.PathPoints().Select(p => new PointView(p.X, p.Y))],
            InLegs = Interaction.InLegs,
            Legs = Interaction.Waypoints.Count,
            LegsEnd = Interaction.LegsEnd() is { } corner ? new LegsEndView(corner.At.At.X, corner.At.At.Y, corner.At.Height, corner.Left) : null,
            Notice = Interaction.Notice,
            Targets = [.. verdicts.Select(v => new TargetView { Model = v.Model.Value, Refusal = v.Refusal?.Text })],
            Preview = preview is null ? null : new PreviewView
            {
                Kind = preview.Kind.ToString(),
                Model = preview.Model.Value,
                Target = preview.Target?.Value,
                Legal = preview.Legal,
                Headline = preview.Headline,
                Tag = preview.Tag,
                Refusal = preview.Refusal?.Text,
                Facts = [.. preview.Facts],
                Radius = preview.Radius,
                Oval = preview.Facing is { } facing && snap.State.Setup?.ProfileOf(preview.Model) is { } based ? OvalShape.Of(facing, based.SideRadius) : null,
                Path = [.. preview.Path.Select(p => new PathPointView(p.At.X, p.At.Y, p.Inches, p.Height))],
                ChargePath = [.. preview.ChargePath.Select(p => new PathPointView(p.At.X, p.At.Y, p.Inches, p.Height))],
                Rays = [.. preview.Rays.Select(r => new RayView(r.From.X, r.From.Y, r.To.X, r.To.Y, r.BlockedBy))],
                Left = preview.Left,
            },
            Placing = Interaction.Terrain is { } placing ? new PlacingView
            {
                Note = placing.Note,
                Pieces = [.. placing.Kinds.Select(k => new PlacingPieceView(k.Id, k.Count > 1 ? $"{k.Name} ({k.Count})" : k.Name, k.Id == placing.Held))],
                Ghost = placing.Ghost is { } ghost ? new RectView(ghost.Area.X0, ghost.Area.Y0, ghost.Area.X1, ghost.Area.Y1) : null,
                GhostRefusal = placing.Ghost?.Refusal,
            } : null,
            Mines = Interaction.Mines is { } laying ? new MinesView
            {
                Status = laying.Status,
                Ready = laying.Ready,
                Note = laying.Note,
                Area = new RectView(laying.Area.X0, laying.Area.Y0, laying.Area.X1, laying.Area.Y1),
                Shapes = [.. laying.Shapes.Select(m => new MineMarkView(m.Id, m.At.X, m.At.Y, m.Dud))],
            } : null,
            Hints = [.. snap.Hints.Select((h, n) => new HintView { Index = n, Label = h.Label, Decision = ActionHints.IsDecision(h.Command), OnTable = OnTable(h.Command, bar) })],
            DecisionTitle = ActionHints.DecisionTitle(snap.Hints.Where(h => ActionHints.IsDecision(h.Command)).Select(h => h.Command)),
            NotYetOffered = snap.NotYetOffered,
            InputLocked = snap.InputLocked,
            Feedback = snap.Feedback?.Text,
            FeedbackKind = snap.Feedback?.Kind.ToString(),
            AutoEnd = Interaction.AutoEndNote,
            Link = LinkView(snap),
            Hud = HudOf(snap),
            Result = ResultOf(snap),
            Panel = PanelOf(snap),
            Log = [.. snap.Log.TakeLast(200).Select(l => new LogView
            {
                Seq = l.Seq,
                Text = l.Text,
                Dice = l.Dice,
                Faces = l.Faces is null ? null : [.. l.Faces.Select(f => f.Kept ? f.Value : -f.Value)],
                Why = l.Why,
                Sound = l.Sound?.ToString(),
                Kind = l.Kind.ToString(),
                Actor = l.Row?.Actor,
                Verb = l.Row?.Verb,
                Rest = l.Row?.Rest ?? l.Text.Trim(),
                Mark = EventText.Mark(l.Outcome),
                Outcome = l.Outcome.ToString(),
                Models = l.Models is { Count: > 0 } ms ? [.. ms.Select(m => m.Value)] : null,
                Steps = l.Action is { } a && a.FirstSeq == l.Seq ? [.. a.Steps] : null,
                StepsOutcome = l.Action is { } b && b.FirstSeq == l.Seq ? b.Outcome : null,
            })],
        };
    }
}

public sealed class PlayView
{
    public int Rev { get; init; }
    public string Seat { get; init; } = "";
    public bool Connected { get; init; }

    // Online: why the seat is not connected (null while connected), whether "Rejoin now" is on offer, and the words for
    // an opponent whose connection dropped (null otherwise).
    public string? LinkText { get; init; }
    public bool CanRejoin { get; init; }
    public string? OpponentAway { get; init; }
    public string Status { get; init; } = "";
    public string Turn { get; init; } = "";
    public string Phase { get; init; } = "";
    public bool YourMove { get; init; }
    public IReadOnlyList<string> Seats { get; init; } = [];
    public string? Activation { get; init; }
    public string? Pending { get; init; }
    public string? Roll { get; init; }
    public string? Outcome { get; init; }
    public bool Ended { get; init; }
    public string? Banner { get; init; }
    public int BannerSeq { get; init; }
    public BoardScene? Scene { get; init; }
    public string? Selected { get; init; }
    public string? SelectedText { get; init; }
    public BarView Bar { get; init; } = new();
    public IReadOnlyList<CombatView> Combat { get; init; } = [];
    public string Mode { get; init; } = "None";
    public string ModeWords { get; init; } = "";
    public IReadOnlyList<string> Lines { get; init; } = [];
    public bool UsesCursor { get; init; }
    public bool IsTarget { get; init; }
    public bool IsPath { get; init; }
    public PointView? Cursor { get; init; }
    public double? Reach { get; init; }
    // The legs fixed (the first Legs of these), then the cursor if it is somewhere new.
    public IReadOnlyList<PointView> Waypoints { get; init; } = [];
    public int Legs { get; init; }

    // Splitting the move (U236); and where the legs fixed so far end, with the inches left there.
    public bool InLegs { get; init; }
    public LegsEndView? LegsEnd { get; init; }
    public string? Notice { get; init; }
    public IReadOnlyList<TargetView> Targets { get; init; } = [];
    public PreviewView? Preview { get; init; }
    public MinesView? Mines { get; init; }
    public PlacingView? Placing { get; init; }
    public IReadOnlyList<HintView> Hints { get; init; } = [];
    public string DecisionTitle { get; init; } = "";
    public string? NotYetOffered { get; init; }
    public string? InputLocked { get; init; }
    public string? Feedback { get; init; }
    public string? FeedbackKind { get; init; }
    public string? AutoEnd { get; init; }
    public IReadOnlyList<LogView> Log { get; init; } = [];
    public ConnectionView Link { get; init; } = new();
    public HudView Hud { get; init; } = new();
    public ResultView? Result { get; init; }
    public PanelView Panel { get; init; } = new();
}

public sealed class ConnectionView
{
    // 0 to 3 bars; -1 is a cross (no connection to the match).
    public int Bars { get; init; }
    public string Word { get; init; } = "";
    public IReadOnlyList<string> Details { get; init; } = [];
}

public sealed class PanelView
{
    public IReadOnlyList<RosterBuilder.AbilityRow> Abilities { get; init; } = [];
    public string Tab { get; init; } = "";
    public IReadOnlyList<string> Lines { get; init; } = [];
    public string? Refusal { get; init; }
}

public sealed class BarView
{
    public string? Anchor { get; init; }
    public string? Stats { get; init; }
    public IReadOnlyList<BarItemView> Items { get; init; } = [];
}

public sealed class BarItemView
{
    public int Index { get; init; }
    public string Kind { get; init; } = "";
    public string Label { get; init; } = "";
    public string Tip { get; init; } = "";
    public bool Enabled { get; init; }
    public string? Key { get; init; }

    // A switch that is on (Split move).
    public bool On { get; init; }
}

public sealed record LegsEndView(double X, double Y, double Height, double Left);

public sealed class HintView
{
    public int Index { get; init; }
    public string Label { get; init; } = "";
    public bool Decision { get; init; }

    // Whether the choice is offered on the battlefield itself: on the decision card, on the action bar, or by choosing the unit.
    // The page's Menu lists only the others.
    public bool OnTable { get; init; }
}

public sealed class CombatView
{
    public int Index { get; init; }
    public string Label { get; init; } = "";
    public string Key { get; init; } = "";
    public bool Enabled { get; init; }
    public string? Why { get; init; }
    public int Targets { get; init; }
}

public sealed class TargetView
{
    public string Model { get; init; } = "";
    public string? Refusal { get; init; }
}

public sealed class PreviewView
{
    public string Kind { get; init; } = "";
    public string Model { get; init; } = "";
    public string? Target { get; init; }
    public bool Legal { get; init; }
    public string Headline { get; init; } = "";
    public string Tag { get; init; } = "";
    public string? Refusal { get; init; }
    public IReadOnlyList<string> Facts { get; init; } = [];
    public double Radius { get; init; }
    public OvalShape? Oval { get; init; }
    public IReadOnlyList<PathPointView> Path { get; init; } = [];
    public IReadOnlyList<PathPointView> ChargePath { get; init; } = [];
    public IReadOnlyList<RayView> Rays { get; init; } = [];
    public double? Left { get; init; }
}

// The players place the terrain (U199).
public sealed class PlacingView
{
    public string Note { get; init; } = "";
    public IReadOnlyList<PlacingPieceView> Pieces { get; init; } = [];
    public RectView? Ghost { get; init; }
    public string? GhostRefusal { get; init; }
}

public sealed record PlacingPieceView(string Id, string Name, bool Held);

public sealed class MinesView
{
    public string Status { get; init; } = "";
    public bool Ready { get; init; }
    public string Note { get; init; } = "";
    public RectView Area { get; init; } = new(0, 0, 0, 0);
    public IReadOnlyList<MineMarkView> Shapes { get; init; } = [];
}

public sealed class LogView
{
    public int Seq { get; init; }
    public string Text { get; init; } = "";
    public string? Dice { get; init; }
    public IReadOnlyList<int>? Faces { get; init; }
    public string? Why { get; init; }

    // The short sound this event asks for (YourMove, Activation, Pass, Fail, Scoring), when the player has sound on.
    public string? Sound { get; init; }

    // The row as the Godot client draws it: an actor, a bold verb coloured by the event's kind, and the rest; a ✓ or ✕ after the number;
    // the models its event names (a click points them out); and, on the first row of an action, the steps and outcome it opens to.
    public string Kind { get; init; } = "Other";
    public string? Actor { get; init; }
    public string? Verb { get; init; }
    public string Rest { get; init; } = "";
    public string Mark { get; init; } = "";
    public string Outcome { get; init; } = "None";
    public IReadOnlyList<string>? Models { get; init; }
    public IReadOnlyList<string>? Steps { get; init; }
    public string? StepsOutcome { get; init; }
}

public sealed class HudView
{
    public string Left { get; init; } = "";
    public string Status { get; init; } = "";
    public string Centre { get; init; } = "";
}

public sealed class ResultView
{
    public string Headline { get; init; } = "";
    public string Tone { get; init; } = "";
    public string? Score { get; init; }
    public string Reason { get; init; } = "";
    public string? Deeds { get; init; }
    public IReadOnlyList<string> Details { get; init; } = [];
    public IReadOnlyList<string> Summary { get; init; } = [];
    public string? Hash { get; init; }
    public bool Aborted { get; init; }
}

public sealed record PointView(double X, double Y);

public sealed record PathPointView(double X, double Y, double Inches, double Height);

public sealed record RayView(double X0, double Y0, double X1, double Y1, string? BlockedBy);

public sealed record RectView(double X0, double Y0, double X1, double Y1);

public sealed record MineMarkView(string Id, double X, double Y, bool Dud);
