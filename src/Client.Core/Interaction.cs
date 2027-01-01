using Match.Protocol;
using Rules.Core;
using Rules.Core.Commands;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Client.Core;

// M7.4: what the player is pointing at on the battlefield, as plain C# the Godot client forwards input to (stage 4b).
// Choose an action, then a placement point, a path of waypoints or a target; the preview (Previews) says what the
// server would probably answer. Confirming sends the command through Send (stage 4c: the screen's MatchController), once
// per confirmation, and the server's answer is what counts: DONE only when it accepted the command, never because a
// preview looked legal. A preview that says the server would refuse needs a second confirmation to be sent anyway.
public enum InteractionMode
{
    None,
    Place,
    Move,
    Dash,
    Retreat,
    Shoot,
    Charge,
    Fight,

    // Battlefield UI, stage K6: one Combat action for Shoot, Charge and Fight. Choosing an enemy opens a small menu of the
    // attacks that apply to it now; each stays its own command and its own preview.
    Combat,

    // Roster stage R5a (U105): from the Combat menu, a BLAST weapon aimed at a point: the cursor is the point, and a click
    // sends it when the preview accepts it.
    Blast,

    // Roster stage R5h (U113): a Medi-kit's Treat ACTION: choose the model itself or a friend within 1", then Confirm.
    Treat,

    // Roster stage R5j (U115): a Trigger Martyrdom Device ACTION: click the model itself, then Confirm.
    Detonate,

    // Roster stage R6b (U118): an Aim or Fortify ACTION: click the model itself, then Confirm.
    Aim,
    Fortify,

    // Roster stage R6e (U121): an Enforced Orthodoxy ACTION (click the model itself) and a Laying on of Hands ACTION (click
    // the model itself or a friend within 6"), then Confirm.
    Orthodoxy,
    LayHands,
    // Rules 1.1 (U163): the Al-inbiq Kit's Mend: click the model itself or a friendly ARTIFICIAL model, then Confirm (no key).
    Mend,

    // Hide ACTION (U126): click the model itself, then Confirm.
    Hide,

    // Rules 1.1 Living Battering Ram ACTION (U139): right after a charge, click the model itself, then Confirm (no key).
    Ram,

    // Rules 1.1 Set Mine ACTION and Defuse Mine (U146): click the model itself, then Confirm (no key).
    SetMine,
    Defuse,
    // Rules 1.1 (U157): an Elemental Change ACTION; choosing it again switches between the other two elements.
    Element,

    // Rules 1.1 (U147-U149): Puppet Master (click another model), Loudspeakers (the model itself), a Temporal Assassin's
    // split (click an enemy); then Confirm (no keys).
    PuppetMaster,
    Loudspeakers,
    // Rules 1.1 (U151): Raining Blood: click 1 to 3 enemies within 18" (a click again drops one), then Confirm.
    RainingBlood,
}

// Battlefield UI 3, stage U1 (approved by Jason on 2026-10-22): one entry of the Combat menu, which lists the attacks of
// the acting model before any target is chosen: the action, whether it is open (the rules open the action and accept at
// least one enemy as its target), how many enemies they accept, and if it is not open, the rules' reason (greyed out).
// Roster stage R3: Weapon 1 is the model's second weapon for that attack ("Shoot, 2nd weapon", "Fight, 2nd weapon").
public sealed record CombatEntry(InteractionMode Mode, string Label, string Key, bool Enabled, string? Why, int Targets, int Weapon = 0);

// Stage K6: what picking an entry of the Combat menu does next.
public enum CombatPick
{
    // Nothing (greyed out, or not choosing in Combat).
    None,

    // Stage U1: the action is chosen; the player now chooses its target (the enemies the rules accept are ringed). Nothing
    // is sent: Confirm beside the chosen target (or Space) sends.
    Target,
}

// What a button of the battlefield's action bar does.
// What a left click on the table did (Interaction.ClickAt).
public enum ClickResult
{
    None,
    Waypoint,
    Send,
    Refused,
}

public enum BarKind
{
    // Starts choosing an action (Mode): Move, Shoot, Place ...
    Start,

    // Sends ActivateModel for the selected model.
    Activate,

    // A line of text, not a button (shown disabled): "Not activated yet".
    Note,

    // Sends an answer to a decision of yours (Command): Blood Markers, free attacks, the own model a shot hits.
    Decide,

    // Sends EndActivation.
    EndActivation,

    // Sends the previewed command (the same as Space).
    Confirm,

    // Removes the last waypoint.
    Undo,

    // Splits the move: while it is on, each click fixes one leg and Confirm sends them all (U236).
    Legs,

    // Stops choosing (Esc, right-click).
    Cancel,

    // A command is on its way; nothing to press.
    Waiting,

    // Stage K4: chooses the model to place next (Model); nothing is sent.
    Pick,
}

// One button of the action bar: a short label, a tooltip that says what it does (and its optional key), and the command
// it sends for Activate and End activation (the rules' own legal command, which the server still decides).
public sealed record BarItem(BarKind Kind, string Label, string Tip, bool Enabled = true, InteractionMode Mode = InteractionMode.None, Command? Command = null, ModelId? Model = null, bool On = false)
{
    // QoL H5: the key that does the same, shown on the button ("Move · M"); null when there is none. No key is new.
    public string? Key => Kind switch
    {
        BarKind.Start => Interaction.Key(Mode) is { Length: > 0 } k ? k : null,
        BarKind.Activate => "A",
        BarKind.Confirm => "Space",
        BarKind.Undo => "Backspace",
        BarKind.Cancel => "Esc",
        _ => null,
    };

    public string ButtonText => Key is { } key ? $"{Label} · {key}" : Label;
}

// The bar next to a model (Anchor; none while placing): only the choices that make sense now.
public sealed record ActionBar(ModelId? Anchor, IReadOnlyList<BarItem> Items)
{
    public static readonly ActionBar Empty = new(null, []);
}

public sealed class Interaction
{
    // Keyboard cursor steps, in inches: half an inch, two inches with Shift.
    public const double Step = 0.5;
    public const double BigStep = 2.0;

    private static readonly InteractionMode[] ActionModes =
        [InteractionMode.Move, InteractionMode.Dash, InteractionMode.Retreat, InteractionMode.Shoot, InteractionMode.Charge, InteractionMode.Fight, InteractionMode.Treat, InteractionMode.Detonate, InteractionMode.Aim, InteractionMode.Fortify, InteractionMode.Orthodoxy, InteractionMode.LayHands, InteractionMode.Mend, InteractionMode.Hide, InteractionMode.Ram, InteractionMode.SetMine, InteractionMode.Defuse, InteractionMode.Element, InteractionMode.PuppetMaster, InteractionMode.Loudspeakers, InteractionMode.RainingBlood];

    private readonly List<TablePoint> _waypoints = [];

    // The server's state, as the mirror holds it.
    private MatchState _server = MatchState.None;

    // What the previews and the bar work from: the server's state, or while a unit is only chosen, the state as the
    // server would hold it after that unit's activation (Previews.AsIfActivated). Never sent, never shown as the match.
    private MatchState _state = MatchState.None;

    // The state the previews are made on (the server's, or the preview-only state after choosing a unit), for the UI check.
    public MatchState PreviewState => _state;
    private Seat? _seat;
    private Preview? _preview;
    private bool _stale = true;

    public InteractionMode Mode
    {
        get => _mode;
        private set
        {
            _mode = value;
            Weapon = 0;
        }
    }

    private InteractionMode _mode;

    // Roster stage R3: the weapon the Shoot or Fight being chosen uses: 0 the first, 1 the second (Combat menu keys 4, 5).
    public int Weapon { get; private set; }

    // A unit of yours chosen to activate but not activated on the server yet: nothing has been sent for it, so another
    // eligible unit can be chosen instead. Its first action (or "Take no action") sends ActivateModel first.
    public ModelId? Chosen { get; private set; }

    // Whether this unit of yours could be chosen now (the rules offer its activation: TurnSequence.LegalCommands).
    public bool CanChoose(ModelId id) => _seat is { } seat && Previews.AsIfActivated(_server, seat, id) is not null;

    // Chooses a unit to activate, or switches to another one, before anything is sent; null drops the choice. Refused
    // (false, with a notice) while a command is on its way, for a unit the rules do not offer, and once your activation
    // has started on the server: from then on that activation is fixed until it ends.
    public bool Choose(ModelId? id)
    {
        if (Pending is not null)
        {
            return false;
        }
        if (id is not { } wanted)
        {
            if (Chosen is not null)
            {
                Chosen = null;
                Clear();
                _state = _server;
                Changed();
            }
            return true;
        }
        if (Chosen == wanted || _seat is not { } seat)
        {
            return Chosen == wanted;
        }
        if (_server.ActiveModel is { } active && active != wanted && _server.FindModel(active)?.Seat == seat && _server.FindModel(wanted)?.Seat == seat)
        {
            Notice = $"{NameOf(active)} has already started its activation on the server, so you cannot switch to {NameOf(wanted)}: " +
                $"an activation is fixed once the server has it. End {NameOf(active)}'s activation first.";
            Changed();
            return false;
        }
        if (Previews.AsIfActivated(_server, seat, wanted) is not { } view)
        {
            return false;
        }
        Clear();
        Chosen = wanted;
        _state = view;
        Notice = null;
        Changed();
        return true;
    }

    // The preview state: while a unit is chosen and still eligible, as if it were activating; otherwise the server's.
    private MatchState Effective()
    {
        if (Chosen is { } chosen && _seat is { } seat && Previews.AsIfActivated(_server, seat, chosen) is { } view)
        {
            return view;
        }
        Chosen = null;
        return _server;
    }

    // The model placed or acting.
    public ModelId? Actor { get; private set; }

    // Roster stage R5i/R6d: the Combat menu's key 0, Grind to Dust, or Trample for a model without Piston Legs.
    public int ZeroKeyWeapon => _state.ActiveModel is { } active && _state.Setup?.ProfileOf(active) is { GrindsToDust: false, Tramples: true } ? ModelProfile.TrampleWeapon : ModelProfile.GrindWeapon;

    public TablePoint Cursor { get; private set; }

    public IReadOnlyList<TablePoint> Waypoints => _waypoints;

    // Splitting the move into legs (U236): a click fixes a leg instead of sending the move, and Confirm (or a click on the
    // last corner) sends the legs fixed, never where the pointer happens to be. Off for every new action, so one plain
    // click still moves. Shift+click fixes a leg without it.
    public bool InLegs { get; private set; }

    public bool ToggleLegs()
    {
        if (Pending is not null || !IsPath)
        {
            return false;
        }
        InLegs = !InLegs;
        _armed = false;
        Changed();
        return true;
    }

    // Where the legs fixed so far end, and what is left of the movement there; null before the first one.
    public (PathMark At, double Left)? LegsEnd() => FixedLegs() is { Path.Count: > 0 } fixedLegs ? (fixedLegs.Path[^1], fixedLegs.Left ?? 0) : null;

    private Preview? FixedLegs()
    {
        if (!IsPath || _waypoints.Count == 0 || _seat is not { } seat || Actor is not { } actor)
        {
            return null;
        }
        var key = (_state, Mode, actor, string.Join(";", _waypoints), Sides);
        if (_fixed is null || !_fixedKey.Equals(key))
        {
            _fixed = Previews.Path(_state, seat, Kind(Mode), actor, Previews.Route(_state, actor, [.. _waypoints.Select(p => Previews.PointAt(p.X, p.Y))], Sides));
            _fixedKey = key;
        }
        return _fixed;
    }

    private Preview? _fixed;
    private (MatchState, InteractionMode, ModelId, string, bool) _fixedKey;

    // The cursor on the end of the legs fixed (or on the model, before any), so nothing beyond them is previewed or sent.
    private void BackToLegs()
    {
        var at = _waypoints.Count > 0 ? _waypoints[^1] : Actor is { } a && _state.FindModel(a)?.Position is { } p ? TablePoint.Of(p) : Cursor;
        if (Cursor != at)
        {
            Cursor = at;
            _armed = false;
            Changed();
        }
    }

    public ModelId? Target { get; private set; }

    // How a confirmed command reaches the server: the screen's MatchController.SendAsync, which sends one command at a
    // time, refuses while the match is paused, over or not connected, and reports the server's answer. Null: no match.
    public Func<Command, string, Task<Feedback>>? Send { get; set; }

    // The command sent and not yet answered; null when nothing is waiting.
    public Command? Pending { get; private set; }

    // The server's answer to the last command sent from the battlefield.
    public Feedback? Answer { get; private set; }

    // The preview refuses and the player confirmed once: the next confirmation sends it anyway.
    private bool _armed;

    // The last thing worth telling the player (a refused confirm, a cleared preview); null when there is none.
    public string? Notice { get; private set; }

    // Goes up on every change, so a view redraws only when something changed.
    public long Version { get; private set; }

    public bool IsPath => Mode is InteractionMode.Move or InteractionMode.Dash or InteractionMode.Retreat;

    // Stage U1: Combat itself chooses no target (it lists the attacks); Shoot, Charge and Fight do.
    public bool IsTarget => Mode is InteractionMode.RainingBlood or InteractionMode.Shoot or InteractionMode.Charge or InteractionMode.Fight or InteractionMode.Treat or InteractionMode.Detonate or InteractionMode.Aim or InteractionMode.Fortify or InteractionMode.Orthodoxy or InteractionMode.LayHands or InteractionMode.Mend or InteractionMode.Hide or InteractionMode.Ram or InteractionMode.SetMine or InteractionMode.Defuse or InteractionMode.Element or InteractionMode.PuppetMaster or InteractionMode.Loudspeakers;

    // Stage U1: the attack being chosen was picked from the Combat menu, so Esc goes back to the menu first.
    public bool FromCombat { get; private set; }

    // Stage K6: Shoot, Charge and Fight, which the bar offers as one Combat action.
    public static bool IsAttack(InteractionMode mode) => mode is InteractionMode.Shoot or InteractionMode.Charge or InteractionMode.Fight;

    // Roster stage R5a: the attacks the Combat menu can pick (Shoot, Charge, Fight and a BLAST at a point).
    private static bool IsCombatPick(InteractionMode mode) => IsAttack(mode) || mode == InteractionMode.Blast;

    // A BLAST at a point is open whenever Shoot is one of the choices; the rules decide the rest.
    private bool IsAvailable(InteractionMode mode) => Available.Contains(mode == InteractionMode.Blast ? InteractionMode.Shoot : mode);

    public bool UsesCursor => IsPath || Mode is InteractionMode.Place or InteractionMode.Blast || Mines is not null;

    // Trench Warfare (p. 162): while this seat must set up its Mine Markers, the markers put down so far on this screen.
    // A click on the battlefield goes to it, and the decision card sends the whole layout.
    public MineLaying? Mines { get; private set; }

    // The terrain this player is placing (U199), while it is their turn to.
    public TerrainPlacing? Terrain { get; private set; }

    // A new state from the server. The choice in progress is kept while it still makes sense, and cleared (with a
    // notice) when the match has moved on: another activation, the end of your deployment turn, a decision to make.
    public void Update(MatchState state, Seat? seat)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (ReferenceEquals(state, _server) && seat == _seat)
        {
            return;
        }
        // Another seat (hot-seat switching): a choice made for the previous seat never carries over.
        if (seat != _seat && Pending is null && Mode != InteractionMode.None)
        {
            Clear();
            Notice = SeatShownNotice;
        }
        if (seat != _seat)
        {
            Chosen = null;
        }
        // Stage K4: a new state (or seat) brings placing back after Esc dropped it.
        _placeDismissed = false;
        _server = state;
        _seat = seat;
        _state = Effective();
        _armed = false;
        // While a command is on its way, the server's answer decides what happens to the choice.
        if (Pending is null && Mode != InteractionMode.None && !StillPossible())
        {
            if (Mode == InteractionMode.Place && PlacingNow)
            {
                // Stage K4: the model was placed and you place another: the next one, keeping the cursor and the answer.
                Actor = NextToPlace();
                _armed = false;
            }
            else
            {
                Clear();
            }
        }
        if (seat is { } placer && state.Pending is { Kind: DecisionKind.PlaceTerrain } place && place.Seat == placer)
        {
            if (Terrain is { } held && held.Seat == placer)
            {
                held.Update(state);
            }
            else
            {
                Terrain = new TerrainPlacing(state, placer);
            }
        }
        else
        {
            Terrain = null;
        }
        // A new laying for a new decision (or seat); the markers already put down are kept while it is the same one.
        if (seat is { } layer && state.Pending is { Kind: DecisionKind.LayMines } lay && lay.Seat == layer)
        {
            if (Mines is not { } laying || laying.Seat != layer || !ReferenceEquals(laying.State.Setup, state.Setup))
            {
                Mines = new MineLaying(state, layer);
            }
        }
        else
        {
            Mines = null;
        }
        FightAfterCharge();
        if (AutoPlace() && Notice == SeatShownNotice)
        {
            // The seat now shown places its models: nothing of the other seat's was lost worth a note.
            Notice = null;
        }
        Changed();
    }

    // Stage K7: the charger and the enemy of the last accepted charge, until the Combat menu opens on it with Fight ready
    // (when the rules allow that Fight) or the activation ends.
    private (ModelId Charger, ModelId Target)? _afterCharge;

    // For the UI check: how many times Combat opened by itself after a charge.
    public int CombatAfterCharge { get; private set; }

    private void FightAfterCharge()
    {
        if (_afterCharge is not { } after)
        {
            return;
        }
        if (_server.ActiveModel != after.Charger || _seat is not { } seat)
        {
            _afterCharge = null;
            return;
        }
        if (Pending is not null || Mode != InteractionMode.None || _state.Pending is not null || !Available.Contains(InteractionMode.Combat))
        {
            return;
        }
        // The charge's events may still be on their way: wait until the rules accept a Fight on that enemy.
        if (Previews.ActionOpen(_state, seat, after.Charger, PreviewKind.Fight) is not null || !Previews.Target(_state, seat, PreviewKind.Fight, after.Charger, after.Target).Legal)
        {
            return;
        }
        _afterCharge = null;
        // Stage U1: Fight is chosen on the charged enemy, waiting for Confirm fight (Esc goes back to the Combat menu).
        Mode = InteractionMode.Fight;
        FromCombat = true;
        Actor = after.Charger;
        Target = after.Target;
        _armed = false;
        CombatAfterCharge++;
    }

    // Stage K4: on your deployment turn the battlefield is in Place mode by itself (no button, no key): a click on the
    // table places the model shown by the ghost. Esc drops it until the next state from the server (or L brings it back).
    private bool _placeDismissed;

    // The model the player chose to place next (a chip on the bar, or N and P); the first undeployed one otherwise.
    private ModelId? _placeNext;

    private bool PlacingNow => Available is [InteractionMode.Place];

    private ModelId NextToPlace()
    {
        var undeployed = Undeployed();
        return _placeNext is { } wanted && undeployed.Any(m => m.Id == wanted) ? wanted : undeployed[0].Id;
    }

    private bool AutoPlace()
    {
        if (Pending is not null || Mode != InteractionMode.None || _placeDismissed || !PlacingNow)
        {
            return false;
        }
        Mode = InteractionMode.Place;
        Actor = NextToPlace();
        Cursor = ZoneCentre();
        _armed = false;
        return true;
    }

    private const string SeatShownNotice = "Another seat is shown now, so the preview was cleared.";

    // Stage K4: what to do now while placing, for the HUD: "Place Sharpshooter (A1) in ZONE A: click a spot".
    public string? Prompt => Mode == InteractionMode.Place && Pending is null && Actor is { } actor && _seat is { } seat
        ? $"Place {(NameOnly(actor) is { } name ? $"{name} ({actor.Value})" : actor.Value)} in ZONE {Client.Core.Words.SeatLetter(seat)}: click a spot"
        : null;

    // The actions the player can preview now: placing a model on your deployment turn, or the actions of your
    // activating model. The preview then says whether the server would probably accept each one.
    public IReadOnlyList<InteractionMode> Available
    {
        get
        {
            if (_seat is not { } seat || _state.Pending is not null || _state.Setup?.Scenario is null)
            {
                return [];
            }
            if (_state.Phase == Phase.Deployment && MatchView.NextDeployer(_state) == seat && Undeployed().Count > 0)
            {
                return [InteractionMode.Place];
            }
            if (_state.Phase == Phase.Activation && _state.ActiveModel is { } active && _state.FindModel(active) is { Seat: var owner, Position: not null } && owner == seat)
            {
                // Roster stage R5h/R5j: Treat only for a model with a Medi-kit and Detonate only for one with a Martyrdom
                // Device, so other models keep their six actions.
                var kit = _state.Setup.ProfileOf(active);
                // Rules 1.1 (U153): a commanded Chain Fiend takes only the ACTION it was ordered to.
                if (_state.Commanded is { Order: { } order })
                {
                    return order switch
                    {
                        FiendOrder.Move => [InteractionMode.Move],
                        FiendOrder.Shoot => [InteractionMode.Shoot, InteractionMode.Combat],
                        FiendOrder.Fight => [InteractionMode.Fight, InteractionMode.Combat],
                        _ => [],
                    };
                }
                return [.. ActionModes.Where(m => m switch
                {
                    InteractionMode.Treat => kit is { Treats: true },
                    InteractionMode.Detonate => kit is { Martyrdom: true },
                    InteractionMode.Aim => kit is { Aims: true },
                    InteractionMode.Fortify => kit is { Fortifies: true },
                    InteractionMode.Orthodoxy => kit is { EnforcesOrthodoxy: true },
                    InteractionMode.LayHands => kit is { LaysOnHands: true },
                    InteractionMode.Mend => kit is { Mends: true },
                    InteractionMode.Hide => kit is { Hides: true },
                    InteractionMode.Ram => kit is { BatteringRam: true },
                    InteractionMode.SetMine => kit is { SetsMines: true },
                    InteractionMode.Defuse => kit is { Defuses: true },
                    InteractionMode.Element => kit is { ElementalChange: true },
                    InteractionMode.PuppetMaster => kit is { PuppetMaster: true },
                    InteractionMode.Loudspeakers => kit is { Loudspeakers: true },
                    InteractionMode.RainingBlood => kit is { RainingBlood: true },
                    _ => true,
                }), InteractionMode.Combat];
            }
            return [];
        }
    }

    // Stage K6: what the bar offers: Offered with Shoot, Charge and Fight folded into one Combat action where the first
    // of them was (Combat appears exactly when at least one of them is open).
    public IReadOnlyList<InteractionMode> BarOffered
    {
        get
        {
            var offered = Offered;
            var list = new List<InteractionMode>();
            foreach (var mode in offered)
            {
                if (IsAttack(mode))
                {
                    if (!list.Contains(InteractionMode.Combat))
                    {
                        list.Add(InteractionMode.Combat);
                    }
                }
                else if (mode != InteractionMode.Combat)
                {
                    list.Add(mode);
                }
            }
            return list;
        }
    }

    // The actions worth offering as buttons now: those of Available that the preview checks say the acting model can
    // take at all (Previews.ActionOpen: not already taken, a target in reach, engaged for a Retreat). Advisory, like every
    // preview: the keys still start any Available action, and the server decides every command.
    public IReadOnlyList<InteractionMode> Offered
    {
        get
        {
            var available = Available;
            if (_seat is not { } seat || _state.ActiveModel is not { } actor || available.Count == 0 || available[0] == InteractionMode.Place)
            {
                return available;
            }
            return [.. available.Where(mode => mode != InteractionMode.Combat && ActionOpen(seat, actor, Kind(mode)) is null)];
        }
    }

    // Why an action is not offered now, in the rules' words; null when it is offered (or not an action of this moment).
    public string? WhyNot(InteractionMode mode) =>
        _seat is { } seat && _state.ActiveModel is { } actor && Available.Contains(mode) && mode != InteractionMode.Place && mode != InteractionMode.Combat
            ? ActionOpen(seat, actor, Kind(mode))?.Text
            : null;

    // How far the action being chosen can still take the acting model, in inches (drawn as a ring); null when none.
    // Stage U4: the compact numbers for the action being chosen (ActionStats), or null.
    public string? Stats => _seat is { } s && Actor is { } a ? ActionStats.For(_state, s, a, Mode, Weapon) : null;

    public double? Reach() => _seat is { } s && Actor is { } a ? Previews.Reach(_state, s, a) : null;

    // The action bar for the model the player selected (or the activating one): only what can be done now. While an
    // action is being chosen it holds that action's send, undo and cancel buttons; while a command is on its way, only
    // a note that it is waiting.
    public ActionBar Bar(ModelId? selected)
    {
        if (_seat is not { } seat || _state.Phase is Phase.None or Phase.Ended || _state.Setup?.Scenario is null)
        {
            return ActionBar.Empty;
        }
        if (Pending is not null)
        {
            return new(Actor ?? _state.ActiveModel, [new BarItem(BarKind.Waiting, "Waiting for the server…", "The command was sent; the server's answer comes next.", Enabled: false)]);
        }
        if (Mode != InteractionMode.None)
        {
            var items = new List<BarItem>
            {
                new(BarKind.Confirm, ConfirmLabel(Mode), (InLegs ? FixedLegs() : Preview) is { Legal: false }
                    ? "The preview says the server would refuse this (see the battlefield). Click twice to send it anyway; the server decides."
                    : $"Send it. The server decides. ({(IsTarget ? "Or the Confirm button beside the target" : "Or just click the destination")}; key Space.)",
                    Enabled: InLegs ? _waypoints.Count > 0 : Preview is not null, Mode: Mode),
            };
            if (IsPath)
            {
                items.Add(new(BarKind.Legs, "Split move", $"Go in several legs: each click fixes one, then {ConfirmLabel(Mode)} sends them all (Shift+click fixes one without this).", Mode: Mode, On: InLegs));
            }
            if (IsPath && _waypoints.Count > 0)
            {
                items.Add(new(BarKind.Undo, "Undo leg", "Take back the last leg (key Backspace).", Mode: Mode));
            }
            items.Add(new(BarKind.Cancel, "Cancel", "Stop choosing this action; nothing is sent (Esc or right-click).", Mode: Mode));
            if (Mode == InteractionMode.Place)
            {
                // Stage K4: a chip per model still to place; the one placed next is marked. N and P do the same.
                items.AddRange(Undeployed().Select(m => new BarItem(BarKind.Pick, $"{(m.Id == Actor ? "▶ " : "")}{m.Id.Value}{(NameOnly(m.Id) is { } n ? $" {n}" : "")}",
                    m.Id == Actor ? "The model a click places next." : "Place this model next (N and P go through them). Nothing is sent.", Model: m.Id)));
            }
            return new(Mode == InteractionMode.Place ? null : Actor, items);
        }
        if (DecisionBar(seat) is { } decision)
        {
            return decision;
        }
        var offered = Offered;
        if (offered.Count == 1 && offered[0] == InteractionMode.Place)
        {
            return new(null, [new(BarKind.Start, "Place a model", Tip(InteractionMode.Place), Mode: InteractionMode.Place)]);
        }
        var legal = _state.Pending is null ? LegalCommands().Where(c => CommandSeats.Of(c) == seat).ToList() : [];
        if (_state.Phase == Phase.Activation && _state.ActiveModel is { } active && _state.FindModel(active)?.Seat == seat)
        {
            var items = BarOffered.Select(m => new BarItem(BarKind.Start, Words(m), Tip(m), Mode: m)).ToList();
            // Rules 1.1 (U153): Slavemaster, one button per Chain Fiend the caster can command.
            foreach (var slave in legal.OfType<CommandFiend>())
            {
                items.Add(new(BarKind.Decide, $"Command {Tag(slave.Fiend)}",
                    $"Slavemaster, a spell (1 Sin Marker): {NameOf(slave.Fiend)} is ordered to Fight, Move, Shoot or be sacrificed.", Command: slave));
            }
            // Rules 1.1 Court variant spells (U166): one button per model each hex can be cast at.
            foreach (var hex in legal.OfType<CastHex>())
            {
                items.Add(new(BarKind.Decide, Client.Core.Words.Hex(hex, Tag(hex.Target), KitName(hex)), Client.Core.Words.HexTip(hex, NameOf(hex.Target), KitName(hex)), Command: hex));
            }
            // Rules 1.1 (U161): Left-Hand Path, as the Move or as the Dash.
            foreach (var vanish in legal.OfType<VanishModel>())
            {
                items.Add(new(BarKind.Decide, vanish.Dash ? "Vanish (Dash)" : "Vanish (Move)",
                    $"Left-Hand Path, a spell (2 Sin Markers): this is its {(vanish.Dash ? "Dash" : "Move")} ACTION; it reappears up to 24\" away, more than 1\" from enemies.", Command: vanish));
            }
            // U177: Relic Hunt, a Claim Reliquary ACTION when the model is within 1" of an unclaimed Reliquary.
            if (_state.Pending is null && legal.OfType<EndActivation>().Any() && _state.FindModel(active) is { } claimer
                && Rules.Core.Scenarios.RelicHunt.ClaimableBy(_state, claimer) is { } relic
                && new TakeSelfAction(seat, active, SelfActionKind.ClaimRelic) is var claim && TurnSequence.Check(_state, claim) is null)
            {
                items.Add(new(BarKind.Decide, $"Claim {relic}", $"Claim Reliquary ACTION: a Success Roll; on a Success {relic} is your side's for the rest of the Turn.", Command: claim));
            }
            // U194: Dragon Hunt, one button per attack on the Dragon the model can make now.
            if (_state.Pending is null && Rules.Core.Scenarios.DragonHunt.Present(_state) && legal.OfType<EndActivation>().Any())
            {
                foreach (var strike in legal.OfType<AttackDragon>())
                {
                    var label = (strike.Kind == AttackKind.Melee ? "Strike the Dragon" : "Shoot the Dragon") + (strike.Weapon == 1 ? " (second weapon)" : "");
                    items.Add(new(BarKind.Decide, label, "Its Armour is -3.", Command: strike));
                }
            }
            // U193: Armoured Train, the wagon and crate ACTIONs open to the model now.
            if (_state.Pending is null && legal.OfType<EndActivation>().Any() && Rules.Core.Scenarios.ArmouredTrain.Is(_state.Setup))
            {
                foreach (var action in new[] { SelfActionKind.UnlockWagon, SelfActionKind.DrawSupplies })
                {
                    if (new TakeSelfAction(seat, active, action) is var train && TurnSequence.Check(_state, train) is null)
                    {
                        items.Add(new(BarKind.Decide, Client.Core.Words.SelfAction(action), action == SelfActionKind.UnlockWagon
                            ? "A Success Roll; the wagon then shows its crates." : "A Success Roll; 1 VP and a Blessing Marker.", Command: train));
                    }
                }
                foreach (var kind in Enum.GetValues<CrateKind>())
                {
                    if (new HandleCrate(seat, active, kind) is var crate && TurnSequence.Check(_state, crate) is null)
                    {
                        items.Add(new(BarKind.Decide, kind == CrateKind.Carry ? "Carry Crate" : kind == CrateKind.Drop ? "Drop Crate" : "Escape With Crate",
                            kind == CrateKind.Carry ? "It may then only Move or Retreat." : kind == CrateKind.Drop ? "Ends the activation." : "The model leaves the table: 3 VP.", Command: crate));
                    }
                }
            }
            // U192: From Below, one button per sample ACTION the model can take now.
            if (_state.Pending is null && legal.OfType<EndActivation>().Any() && Rules.Core.Scenarios.FromBelow.Is(_state.Setup) && _state.FindModel(active) is { } handler)
            {
                foreach (var kind in Enum.GetValues<SampleKind>())
                {
                    foreach (var other in Rules.Core.Scenarios.FromBelow.NeedsTarget(kind) ? _state.Models.Where(m => m.Id != active).Cast<ModelState?>() : [null])
                    {
                        var count = Rules.Core.Scenarios.FromBelow.Available(_state, handler, kind, other);
                        if (count > 0 && new HandleSamples(seat, active, kind, count) { Target = other?.Id } is var sample && TurnSequence.Check(_state, sample) is null)
                        {
                            items.Add(new(BarKind.Decide, Client.Core.Words.Sample(kind, other is null ? null : Tag(other.Id), count), Client.Core.Words.SampleTip(kind), Command: sample));
                        }
                    }
                }
            }
            // U179: Don't Breathe, an attacking ELITE model places or detonates its Demo Charge.
            if (_state.Pending is null && legal.OfType<EndActivation>().Any())
            {
                if (new PlaceDemo(seat, active) is var place && TurnSequence.Check(_state, place) is null)
                {
                    items.Add(new(BarKind.Decide, "Place Demo Charge", "An ACTION, no roll: put this model's Demo Charge on the Bunker it touches; detonate it in a later ACTION.", Command: place));
                }
                if (new DetonateDemo(seat, active) is var blow && TurnSequence.Check(_state, blow) is null)
                {
                    items.Add(new(BarKind.Decide, "Detonate Demo Charge", "An ACTION, no roll: the Bunker is destroyed (2 VP) and each model within 3\" of it takes an Injury Roll with IGNORE ARMOUR.", Command: blow));
                }
                // A FIRE weapon (not BLAST) shot at a Gas Cloud: one button per cloud, its first weapon the rules take.
                foreach (var cloud in _state.GasClouds)
                {
                    for (var w = 0; w < 2; w++)
                    {
                        if (new ShootCloud(seat, active, cloud.Id, w) is var fire && TurnSequence.Check(_state, fire) is null)
                        {
                            items.Add(new(BarKind.Decide, $"Shoot {cloud.Id}", $"A FIRE Ranged Attack at Gas Cloud {cloud.Id} (its Shoot ACTION): a Success sets it off, an Injury Roll with +2 INJURY DICE and FIRE for every model within 3\".", Command: fire));
                            break;
                        }
                    }
                }
            }
            // Hunt for Heroes (U190): the defence works' guns at the nearest enemies they can reach.
            foreach (var works in WorksShots(seat, active))
            {
                var gun = works.Weapon == ModelProfile.BatteryWeapon ? "Gun Battery" : "Machine Gun";
                items.Add(new(BarKind.Decide, $"{gun} at {Tag(works.Target)}",
                    works.Weapon == ModelProfile.BatteryWeapon
                        ? $"Fire the Gun Battery (48\", +2 Injury Dice, IGNORE ARMOUR; measured from the battery) at {NameOf(works.Target)}. Its Shoot ACTION; it cannot move this activation."
                        : $"Fire the Machine Gun Emplacement (36\", HEAVY, RELOAD) at {NameOf(works.Target)}. Its Shoot ACTION.", Command: works));
            }
            // Rules 1.1 (U204, U205): the ACTIONs its abilities and battlekit give, at the three nearest targets each.
            if (_state.Pending is null)
            {
                foreach (var kind in RiteRules.Open(_state, seat, active).GroupBy(RiteLabel))
                {
                    foreach (var rite in kind.Take(3))
                    {
                        var on = rite switch { TakeSelfAction s => s.Target, UseRite u => u.Target, Shoot s => s.Target, _ => null };
                        items.Add(new(BarKind.Decide, on is { } target ? $"{kind.Key} → {Tag(target)}" : kind.Key, on is { } who ? $"{NameOf(who)}. {RiteTip(rite)}" : RiteTip(rite), Command: rite));
                    }
                }
            }
            // Rules 1.1 (U189): an enemy Field Shrine the model can attack.
            foreach (var shrine in ShrineAttacks(seat, active))
            {
                items.Add(new(BarKind.Decide, $"{(shrine.Kind == AttackKind.Melee ? "Smash" : "Shoot")} {shrine.Shrine}",
                    $"A {(shrine.Kind == AttackKind.Melee ? "Melee Attack (its Fight ACTION)" : "Ranged Attack (its Shoot ACTION)")} at the enemy Field Shrine {shrine.Shrine}: a success removes it.", Command: shrine));
            }
            // U176: Supply Raid, the attacker's model attacks a Supply Cache it can reach.
            foreach (var raid in RaidAttacks(seat, active))
            {
                items.Add(new(BarKind.Decide, $"{(raid.Kind == AttackKind.Melee ? "Smash" : "Shoot")} {raid.Cache}",
                    raid.Kind == AttackKind.Melee
                        ? $"A Melee Attack at Supply Cache {raid.Cache} (its Fight ACTION): one success destroys it."
                        : $"A HEAVY Ranged Attack at Supply Cache {raid.Cache} (its Shoot ACTION): one success destroys it.", Command: raid));
            }
            if (legal.OfType<EndActivation>().FirstOrDefault() is { } end)
            {
                items.Add(Chosen is null
                    ? _state.Commanded is { Claws: true }
                        ? new(BarKind.EndActivation, "End fight", "The Abyssal Claws' fight ends; the activation it interrupted goes on.", Command: end)
                    : _state.Commanded is not null
                        ? new(BarKind.EndActivation, "End command", "The Chain Fiend's command ends; its master's activation goes on.", Command: end)
                        : new(BarKind.EndActivation, "End activation", "Finish this model's activation; then the next activation begins.", Command: end)
                    : new(BarKind.EndActivation, "Take no action", "Activate this unit and end its activation at once, without acting.", Command: end));
            }
            if (Chosen is not null)
            {
                items.Add(new(BarKind.Note, "Not activated yet", "Nothing is sent yet: click another of your units to switch. Its first action activates this unit.", Enabled: false));
            }
            return items.Count == 0 ? ActionBar.Empty : new(active, items);
        }
        if (selected is { } chosen && legal.OfType<ActivateModel>().FirstOrDefault(a => a.Model == chosen) is { } activate)
        {
            return new(chosen, [new(BarKind.Activate, "Activate", "Start this model's activation, then choose its actions (key A).", Command: activate)]);
        }
        return ActionBar.Empty;
    }

    private static double Sq(long v) => (double)v * v;

    // Uncaring Gluttony (U220): the piece's name.
    private string? KitName(CastHex hex) => _state.Setup?.ProfileOf(hex.Target)?.KitPieces().FirstOrDefault(k => k.Id == hex.Piece)?.Name;

    private string RiteLabel(Command rite) => rite switch
    {
        TakeSelfAction s => Client.Core.Words.SelfAction(s.Action),
        UseRite { Rite: Rites.BlessedPsalm } => "Blessed Psalm",
        UseRite { Rite: Rites.BreakVessel } => "Break Sin Vessel",
        UseRite { Rite: Rites.WindAmulet } => "Wind Amulet",
        UseRite { Rite: Rites.HoldFire } => "Hold Your Fire!",
        UseRite { Rite: Rites.SelfSacrifice } => "Feed the wound",
        UseRite { Rite: Rites.Overdrive } u => RiteRules.Harder(_state, _state.FindModel(u.Model)!) switch { WeaponKeywords.FullAuto => "Full Auto", WeaponKeywords.Excruciates => "Excruciate", WeaponKeywords.Bombards => "Bombard", _ => "Overcharge" },
        UseRite u => GearWords.RiteButton(u.Rite)?.Label ?? "Holy Diesel Engine",
        ShootPoint => "Cloud of Gas",
        Shoot s => RiteRules.WordName(_state.Setup!.ProfileOf(s.Attacker)!.Rites),
        _ => "",
    };

    private string RiteTip(Command rite) => rite switch
    {
        TakeSelfAction { Action: SelfActionKind.SpeakBlessing } => "Success Roll: 1 Blessing Marker on it.",
        TakeSelfAction { Action: SelfActionKind.GodIsWithUs } => "Risky roll: 1 Blessing Marker on it.",
        TakeSelfAction { Action: SelfActionKind.Arise } => "Risky roll: it stands up and loses D3 Blood or Infection Markers.",
        TakeSelfAction { Action: SelfActionKind.AwaySerpents } => "Risky roll: it is taken Down. -1 DICE against a base of 40 mm or larger.",
        TakeSelfAction s when GearWords.Action(s.Action) is { } words => words.Tip,
        TakeSelfAction => "Success Roll: 1 Blood Marker on it, 2 on a Critical.",
        UseRite { Rite: Rites.BlessedPsalm } => "No roll: 1 of this model's Blessing Markers goes to it.",
        UseRite { Rite: Rites.BreakVessel } => "No roll, once per game: 2 Sin Markers.",
        UseRite { Rite: Rites.WindAmulet } => "Once per game: +3\" Movement this activation.",
        UseRite { Rite: Rites.HoldFire } => "Ends this activation: that enemy must activate next.",
        UseRite { Rite: Rites.SelfSacrifice } => "1 Blood Marker on this model, 1 Infection Marker on the model it hit; up to 3 times.",
        UseRite { Rite: Rites.Overdrive } u => RiteRules.Harder(_state, _state.FindModel(u.Model)!) switch
        {
            WeaponKeywords.FullAuto => "Its shot has 5 attacks, +1 INJURY DICE, RISKY and RELOAD.",
            WeaponKeywords.Excruciates => "Its shot has 2 attacks and RELOAD.",
            WeaponKeywords.Bombards => "Its shot has BLAST 3\" and SCATTER instead of AUTOMATIC 3.",
            _ => "Its shot has BLAST 3\" and RELOAD, and puts 1 Blood Marker on this model.",
        },
        ShootPoint => "Its Shoot ACTION, no Success Roll: an Injury Roll for every other model within its Range, friend or foe, seen or not.",
        UseRite u when GearWords.RiteButton(u.Rite) is { } words => words.Tip,
        UseRite => "+2 DICE on its Dash this activation, for 1 Blood Marker when it Dashes.",
        Shoot s => _state.Setup!.ProfileOf(s.Attacker)!.Rites switch
        {
            var r when r.HasFlag(Rites.DivineJudgement) => "A FIRE attack that needs no Line of Sight; Out of Action is Down instead.",
            var r when r.HasFlag(Rites.PriceOfGreed) => "Risky roll, then an Injury Roll with +1 DICE for each -1 of its Armour.",
            var r when r.HasFlag(Rites.DayOfHisWrath) => "Risky roll, then an Injury Roll with IGNORE ARMOUR.",
            _ => "Success Roll, then an Injury Roll with +1 for each Blood Marker on it.",
        },
        _ => "",
    };

    // Hunt for Heroes (U190): shots with a defence works' gun the rules accept now, at most three a gun, nearest first.
    private IEnumerable<Shoot> WorksShots(Seat seat, ModelId active)
    {
        if (_state.Pending is not null || !Rules.Core.Scenarios.HuntForHeroes.Is(_state.Setup) || _state.FindModel(active)?.Position is not { } from)
        {
            yield break;
        }
        foreach (var weapon in new[] { ModelProfile.BatteryWeapon, ModelProfile.EmplacementWeapon })
        {
            var shown = 0;
            foreach (var enemy in _state.Models.Where(m => m.Seat != seat && m.Position is not null).OrderBy(m => Sq(m.Position!.Value.X.Thousandths - from.X.Thousandths) + Sq(m.Position!.Value.Y.Thousandths - from.Y.Thousandths)))
            {
                var command = new Shoot(seat, active, enemy.Id) { Weapon = weapon };
                if (TurnSequence.Check(_state, command) is null)
                {
                    yield return command;
                    if (++shown == 3)
                    {
                        break;
                    }
                }
            }
        }
    }

    // Rules 1.1 (U189): the Field Shrine attacks the rules accept now (one per shrine and kind, its first weapon that works).
    private IEnumerable<AttackShrine> ShrineAttacks(Seat seat, ModelId active)
    {
        if (_state.Shrines.IsDefaultOrEmpty || _state.Pending is not null || _state.Setup?.ProfileOf(active) is not { } profile)
        {
            yield break;
        }
        foreach (var shrine in _state.Shrines.Where(s => s.Seat != seat))
        {
            foreach (var kind in new[] { AttackKind.Melee, AttackKind.Ranged })
            {
                for (var w = 0; w < profile.Weapons(kind); w++)
                {
                    var command = new AttackShrine(seat, active, shrine.Id, kind, w);
                    if (TurnSequence.Check(_state, command) is null)
                    {
                        yield return command;
                        break;
                    }
                }
            }
        }
    }

    // U176: the cache attacks the rules accept now for the active model (one per cache and kind, its first weapon that works).
    private IEnumerable<AttackCache> RaidAttacks(Seat seat, ModelId active)
    {
        if (_state.Raid is not { } raid || raid.Attacker != seat || _state.Pending is not null || _state.Setup?.ProfileOf(active) is not { } profile)
        {
            yield break;
        }
        foreach (var cache in raid.Caches.Where(c => !c.Destroyed))
        {
            foreach (var kind in new[] { AttackKind.Melee, AttackKind.Ranged })
            {
                for (var w = 0; w < profile.Weapons(kind); w++)
                {
                    var command = new AttackCache(seat, active, cache.Id, kind, w);
                    if (TurnSequence.Check(_state, command) is null)
                    {
                        yield return command;
                        break;
                    }
                }
            }
        }
    }

    private BarItem GearItem(GearChoice asked, UseGear answer)
    {
        if (!answer.Use)
        {
            return new BarItem(BarKind.Decide, GearWords.Decline(asked.What), "", Command: answer);
        }
        var from = _state.FindModel(asked.Subject ?? asked.Model)?.Position;
        var where = answer.Target is { } on ? $" {Tag(on)}" : "";
        if (answer.At is { } at)
        {
            where += from is { } start ? $" {ScatterWords.Slip(start, at)}" : $" {TablePoint.Of(at)}";
        }
        return new BarItem(BarKind.Decide, $"{GearWords.Button(asked.What)}{where}{(answer.Terrain is { } piece ? $" {piece}" : "")}", GearWords.Tip(asked.What, answer.Target is { } named ? NameOf(named) : ""), Command: answer);
    }

    // The bar sits at the model the question is about; before deployment at the seat's first model.
    private ModelId? GearAnchor() => TurnSequence.GearAsked(_state) is { } asked ? _state.FindModel(asked.Subject ?? asked.Model) is { Position: not null } about ? about.Id : asked.Model : null;

    // A decision of yours about a model on the battlefield (spending Blood Markers, free attacks on a retreating model,
    // which own model a shot into melee hits): its answers, as the rules list them (TurnSequence.LegalCommands), on a bar
    // next to the model concerned. The server decides each answer, exactly as with the side panel's buttons.
    private ActionBar? DecisionBar(Seat seat)
    {
        if (_state.Pending is not { } pending || pending.Seat != seat)
        {
            return null;
        }
        ModelId? anchor = pending.Kind switch
        {
            DecisionKind.SpendMarkersOnSuccessRoll => _state.InProgress?.Actor,
            DecisionKind.SpendMarkersOnInjuryRoll => _state.InProgress?.Target,
            DecisionKind.ChooseFriendlyTarget => _state.InProgress?.Actor,
            DecisionKind.ChooseScatterPoint => _state.InProgress?.Target ?? _state.InProgress?.Actor,
            DecisionKind.FreeFight => _state.Retreat?.Model,
            DecisionKind.UseTalisman => _state.ActiveModel,
            DecisionKind.CarryOnCharge => _state.InProgress?.Actor,
            DecisionKind.DivingCharge => _state.InProgress?.Actor,
            DecisionKind.SplitTarget => _state.InProgress?.Actor,
            DecisionKind.SplitPlace => _state.Split?.Model,
            DecisionKind.Bodyguard => _state.InProgress?.Target,
            DecisionKind.TimeSlip => _state.SlipOwed,
            DecisionKind.ClawMove => _state.ClawsOwed?.Model,
            DecisionKind.Burst => _state.GutsOwed.IsDefaultOrEmpty ? null : _state.GutsOwed[0],
            DecisionKind.OracleCloak => _state.Foreseen?.Target,
            DecisionKind.TooProud => _state.Foreseen?.Target,
            DecisionKind.ForbiddenPleasures => TurnSequence.PleasureGiver(_state),
            DecisionKind.Gear => GearAnchor(),
            DecisionKind.PlaceShrine => TurnSequence.ShrineOwner(_state),
            DecisionKind.PlaceCrater => _state.Models.FirstOrDefault(m => m.Seat == seat && m.Position is not null)?.Id,
            DecisionKind.VanishTo => _state.Vanishing,
            DecisionKind.PuppetMove => _state.Puppet?.Model,
            DecisionKind.SpendBlessings => TurnSequence.BlessedModel(_state),
            DecisionKind.Perversion => _state.PervertOwed?.Model,
            DecisionKind.CastSpell => _state.InProgress?.Actor ?? _state.Retreat?.Model,
            DecisionKind.SerpentMoon => _state.InProgress?.Target,
            DecisionKind.FiendOrder => _state.Commanded?.Fiend,
            // U174: the pick is the warband's; the bar sits at its first model.
            DecisionKind.TopPriority => _state.Models.FirstOrDefault(m => m.Seat == seat)?.Id,
            // U178: the picks are the warband's; the bar sits at its first model on the table.
            DecisionKind.HuntPicks => (_state.Models.FirstOrDefault(m => m.Seat == seat && m.Position is not null) ?? _state.Models.FirstOrDefault(m => m.Seat == seat))?.Id,
            // U176: Supply Raid set-up; the bar sits at the seat's first model on the table (any model before set-up ends).
            DecisionKind.PlaceCache or DecisionKind.Reinforce => (_state.Models.FirstOrDefault(m => m.Seat == seat && m.Position is not null)
                ?? _state.Models.FirstOrDefault(m => m.Seat == seat))?.Id,
            _ => null,
        };
        if (anchor is not { } holder)
        {
            return null;
        }
        var items = LegalCommands().Where(c => CommandSeats.Of(c) == seat).Select(c => c switch
        {
            SpendMarkers { Bloodbath: true } b => new BarItem(BarKind.Decide, "Bloodbath", $"Spend {b.Count} of {NameOf(holder)}'s Blood Markers for a Bloodbath Roll: the Injury Roll against it keeps one more die.", Command: b),
            SpendMarkers { Count: 0 } m => new BarItem(BarKind.Decide, "No Blood", "Spend no Blood Markers on this roll.", Command: m),
            SpendMarkers m => new BarItem(BarKind.Decide, $"Spend {m.Count} Blood", pending.Kind == DecisionKind.SpendMarkersOnSuccessRoll
                ? $"Spend {m.Count} of {NameOf(holder)}'s Blood Markers: -1 DICE each on its Success Roll."
                : $"Spend {m.Count} of {NameOf(holder)}'s Blood Markers: +1 INJURY DICE each on the Injury Roll against it.", Command: m),
            FreeFight f => new BarItem(BarKind.Decide, $"Free attack: {Tag(f.Attacker)}", $"{NameOf(f.Attacker)} attacks the retreating model first.", Command: f),
            DeclineFreeFights d => new BarItem(BarKind.Decide, "No more free attacks", "Let the model retreat without further free attacks.", Command: d),
            ChooseFriendlyTarget t => new BarItem(BarKind.Decide, $"Hit {Tag(t.Victim)}", $"The shot into melee hits your own {NameOf(t.Victim)}.", Command: t),
            UseTalisman u => new BarItem(BarKind.Decide, "Use Talisman", $"{NameOf(holder)} uses a Talisman (once per game): the failed Risky roll does not end its activation.", Command: u),
            DeclineTalisman d => new BarItem(BarKind.Decide, "Keep Talisman", $"Keep the Talisman for later: {NameOf(holder)}'s activation ends.", Command: d),
            CarryOnCharge carry => new BarItem(BarKind.Decide, "Carry on", $"{NameOf(holder)} carries on round the target it reached, staying in contact, to finish within 1\" of another enemy model (p. 37).", Command: carry),
            StopCharge stop => new BarItem(BarKind.Decide, "Stop here", $"{NameOf(holder)} stops where it made contact with its target.", Command: stop),
            GuardHit g => new BarItem(BarKind.Decide, $"{Tag(g.Guard)} takes it", $"{NameOf(g.Guard)} (Bodyguard) takes the hit meant for {NameOf(holder)}: the Injury Roll is made against it.", Command: g),
            DeclineGuard d => new BarItem(BarKind.Decide, "No Bodyguard", $"The hit stays on {NameOf(holder)}.", Command: d),
            SlipAway slip when _state.FindModel(holder)?.Position is { } from => new BarItem(BarKind.Decide, $"Slip {ScatterWords.Slip(from, slip.At)}",
                $"{NameOf(holder)} slips through time to {TablePoint.Of(slip.At)}, more than 1\" from every enemy.", Command: slip),
            SpendBlessings { Count: 0 } b => new BarItem(BarKind.Decide, "No Blessings", "Keep the Blessing Markers for later.", Command: b),
            SpendBlessings b => new BarItem(BarKind.Decide, $"Spend {b.Count} Blessing", _state.InProgress?.Stage == RollStage.InjuryRoll
                ? $"Spend {b.Count} of {NameOf(holder)}'s Blessing Markers: -1 INJURY DICE each on the Injury Roll against it."
                : $"Spend {b.Count} of {NameOf(holder)}'s Blessing Markers: +1 DICE each on its Success Roll.", Command: b),
            // Rules 1.1 (U150, U151).
            PervertLaw { Count: 0 } p => new BarItem(BarKind.Decide, "Place Blood", $"The Blood Markers stay on {NameOf(holder)}.", Command: p),
            PervertLaw p => new BarItem(BarKind.Decide, $"Take {p.Count} Sin", $"Take {p.Count} of {NameOf(holder)}'s Sin Markers off instead of as many Blood Markers (Perversion of God's Law).", Command: p),
            CastSpell cast when TurnSequence.OfferedSpell(_state) is { } spell => new BarItem(BarKind.Decide, $"Cast {Spells.Name(spell)}",
                spell == SpellKind.ShadowWalker ? $"Pay 2 Sin Markers: {NameOf(holder)} Retreats with no free strikes against it."
                : spell == SpellKind.BlackHeart ? $"Pay 1 Sin Marker: +1 DICE on {NameOf(holder)}'s roll." : $"Pay 1 Sin Marker: +1 INJURY DICE on each Injury Roll of {NameOf(holder)}'s attack.", Command: cast),
            DeclineSpell decline => new BarItem(BarKind.Decide, "No spell", "Keep the Sin Markers for later.", Command: decline),
            // Rules 1.1 (U152, U153).
            InvokeSerpentMoon { Cost: 0 } moon => new BarItem(BarKind.Decide, "No Moon", "Keep the Sin Markers for later.", Command: moon),
            InvokeSerpentMoon moon => new BarItem(BarKind.Decide, $"Moon {moon.Cost} Sin",
                $"Blessing of the Serpent Moon: pay {moon.Cost} Sin Markers for -{moon.Cost / 2} on the Injury Roll against {NameOf(holder)}.", Command: moon),
            OrderFiend { Order: FiendOrder.Sacrifice } order => new BarItem(BarKind.Decide, "Sacrifice", $"{NameOf(holder)} is taken Out of Action.", Command: order),
            OrderFiend order => new BarItem(BarKind.Decide, order.Order.ToString(),
                $"{NameOf(holder)} makes a {order.Order} ACTION now{(order.Order == FiendOrder.Move ? " (no Charge or Retreat)" : "")}; then its master's activation goes on.", Command: order),
            StayPut stay => new BarItem(BarKind.Decide, "Stay", $"{NameOf(holder)} stays where it is.", Command: stay),
            // Rules 1.1 (U158).
            ClawStep step when _state.FindModel(holder)?.Position is { } clawFrom => new BarItem(BarKind.Decide, $"Claws {ScatterWords.Slip(clawFrom, step.At)}",
                $"{NameOf(holder)} moves in a straight line to {TablePoint.Of(step.At)} with its Abyssal Claws (no free strikes){(TurnSequence.ClawFightsAgainAt(_state, _state.ClawsOwed!, step.At) ? "; it may fight again there" : "")}.", Command: step),
            HoldClaws hold => new BarItem(BarKind.Decide, "Stay", $"{NameOf(holder)} stays where it is.", Command: hold),
            // Rules 1.1 (U164).
            BurstGut burst => GearRules.Has(_state, holder, Gear.Sarcophagus) ? new BarItem(BarKind.Decide, "Detonate", $"{NameOf(holder)}'s Sarcophagus Mine: a SHRAPNEL hit on every model within 3\" it can see (+1 INJURY DICE within 1\"), then it is taken Out of Action.", Command: burst)
                : new BarItem(BarKind.Decide, "Burst", $"{NameOf(holder)} bursts: an Injury Roll with -1 INJURY DICE and GAS for every other model within 3\", then it is taken Out of Action.", Command: burst),
            HoldGut hold => new BarItem(BarKind.Decide, "Hold", $"{NameOf(holder)} keeps it for now.", Command: hold),
            // U174.
            ChoosePriority pick => new BarItem(BarKind.Decide, $"Priority {pick.Objective}",
                $"Secretly make {pick.Objective} your Top Priority Objective: control it at the end of the game for {Rules.Core.Scenarios.HighGround.PriorityBonus} VP (and your opponent scores {Rules.Core.Scenarios.HighGround.PriorityBonus} if they control it).", Command: pick),
            // U178.
            ChooseMark mark => new BarItem(BarKind.Decide, $"Mark {NameOf(mark.Model)}",
                $"Secretly name {NameOf(mark.Model)} as a Mark: {Rules.Core.Scenarios.HuntForHeroes.MarkPoints} VP at the end if it is Out of Action. Up to {Rules.Core.Scenarios.HuntForHeroes.MaxMarks} Marks; naming your Asset ends the picks.", Command: mark),
            ChooseAsset asset => asset.Model is { } chosen
                ? new BarItem(BarKind.Decide, $"Asset {NameOf(chosen)}", $"Secretly name {NameOf(chosen)} as your Asset: {Rules.Core.Scenarios.HuntForHeroes.AssetPoints} VP at the end if it is not Out of Action. This ends your picks.", Command: asset)
                : new BarItem(BarKind.Decide, "No Asset", "You have no ELITE model to name as your Asset. This ends your picks.", Command: asset),
            // U191.
            PlaceCrater crater => new BarItem(BarKind.Decide, $"Crater at {TablePoint.Of(crater.At)}", $"Place a Crater Marker at {TablePoint.Of(crater.At)}: the open ground within 2\" becomes a pit D3+3\" deep.", Command: crater),
            // Rules 1.1 (U189).
            UseGear gear when TurnSequence.GearAsked(_state) is { } asked => GearItem(asked, gear),
            PlaceShrine { At: { } shrineAt } shrine => new BarItem(BarKind.Decide, $"Shrine at {TablePoint.Of(shrineAt)}", $"Set up {NameOf(holder)}'s Field Shrine at {TablePoint.Of(shrineAt)}.", Command: shrine),
            PlaceShrine shrine => new BarItem(BarKind.Decide, "No shrine", $"{NameOf(holder)}'s Field Shrine is not set up.", Command: shrine),
            // U176.
            PlaceCache cache => new BarItem(BarKind.Decide, $"Cache at {TablePoint.Of(cache.At)}",
                $"Place a Supply Cache at {TablePoint.Of(cache.At)} (or click any legal spot on the battlefield).", Command: cache),
            Reinforce r => new BarItem(BarKind.Decide, $"{NameOf(r.Model)} at {TablePoint.Of(r.At)}",
                $"{NameOf(r.Model)} arrives as a reinforcement at {TablePoint.Of(r.At)}, touching the battlefield edge in your zone (or click a spot on that edge).", Command: r),
            // U173.
            DiveCharge dive => new BarItem(BarKind.Decide, "Diving Charge", $"{NameOf(holder)} dives: a Risky Success Roll. Pass: no Fall and +1 DICE on its next Melee Attack. Fail: Down, then the Fall.", Command: dive),
            // Rules 1.1 (U149).
            NameSplitTarget split => new BarItem(BarKind.Decide, $"Split to {Tag(split.Target)}",
                $"{NameOf(holder)} splits through time: it charges and fights its target, then is redeployed within 1\" of {NameOf(split.Target)} and fights it with the same weapon. {Previews.SplitFact}", Command: split),
            DeclineSplit decline => new BarItem(BarKind.Decide, "No split", $"{NameOf(holder)} charges as normal.", Command: decline),
            SplitThroughTime appear when _state.FindModel(holder)?.Position is { } splitFrom => new BarItem(BarKind.Decide, $"Appear {ScatterWords.Slip(splitFrom, appear.At)}",
                $"{NameOf(holder)} is redeployed at {TablePoint.Of(appear.At)}, within 1\" of {NameOf(appear.Target)}, to fight it with the same weapon.", Command: appear),
            JumpCharge jump => new BarItem(BarKind.Decide, "Just jump", $"{NameOf(holder)} jumps down and makes the Falling Injury Roll where it lands.", Command: jump),
            // Rules 1.1 (U159).
            VanishTo vanish when _state.FindModel(holder)?.Position is { } vanishFrom => new BarItem(BarKind.Decide, $"Reappear {ScatterWords.Slip(vanishFrom, vanish.At)}",
                $"{NameOf(holder)} reappears at {TablePoint.Of(vanish.At)} (Left-Hand Path).", Command: vanish),
            CloakInjury cloak => new BarItem(BarKind.Decide, "Cloak 3 Sin", $"{NameOf(holder)} casts Oracle Beast Cloak: the Injury Roll ({_state.Foreseen?.Injury.Outcome}) becomes No Effect.", Command: cloak),
            KeepInjury keep => new BarItem(BarKind.Decide, "No Cloak", $"The Injury Roll ({_state.Foreseen?.Injury.Outcome}) stands; keep the Sin Markers.", Command: keep),
            // Rules 1.1 (U181).
            // Rules 1.1 (U185).
            GivePleasures { Target: { } pick } give => new BarItem(BarKind.Decide, $"Pleasures {NameOf(pick)}", $"Forbidden Pleasures: {NameOf(pick)} starts with 3 Blood Markers.", Command: give),
            GivePleasures give => new BarItem(BarKind.Decide, "No one", "Forbidden Pleasures: no model is picked.", Command: give),
            StandProud proud => new BarItem(BarKind.Decide, "Stand 2 Sin", $"{NameOf(holder)} casts Too Proud to Fall: it stays standing; the roll's Blood Markers are still placed.", Command: proud),
            FallDown fall => new BarItem(BarKind.Decide, "Fall", $"{NameOf(holder)} is taken Down; keep the Sin Markers.", Command: fall),
            // Rules 1.1 (U147).
            PullStrings pull when _state.FindModel(holder)?.Position is { } puppetAt => pull.At == puppetAt
                ? new BarItem(BarKind.Decide, "Leave it", $"{NameOf(holder)} stays where it is.", Command: pull)
                : new BarItem(BarKind.Decide, $"Push {ScatterWords.Slip(puppetAt, pull.At)}", $"The Puppet Master moves {NameOf(holder)} in a straight line to {TablePoint.Of(pull.At)}.", Command: pull),
            ScatterAttack s => new BarItem(BarKind.Decide, $"Land {ScatterWords.Direction(_state, s.At)}",
                $"The missed attack lands {ScatterWords.Where(_state, s.At)}: {ScatterWords.Hits(_state, s.At, NameOf)}.", Command: s),
            _ => null,
        }).OfType<BarItem>().ToList();
        return items.Count == 0 ? null : new(holder, items);
    }

    // Target modes: every enemy that could be chosen, and whether the preview would accept it (null) or why not.
    public IReadOnlyList<(ModelId Model, Rejection? Refusal)> TargetVerdicts()
    {
        if (!IsTarget || _seat is not { } seat || Actor is not { } actor)
        {
            return [];
        }
        if (_verdicts is null || _verdictsVersion != Version)
        {
            _verdicts = [.. Targets().Select(t => (t, TargetPreview(seat, Kind(Mode), actor, t, Weapon).Refusal))];
            _verdictsVersion = Version;
        }
        return _verdicts;
    }

    private List<(ModelId, Rejection?)>? _verdicts;
    private long _verdictsVersion = -1;

    // Line-of-sight stage L4: in the target modes, how the acting model sees every enemy (the icon above it), from the
    // rules (TargetSights, Cover.Of). Empty outside the target modes.
    public IReadOnlyList<TargetSight> TargetSights()
    {
        // A Treat (roster stage R5h) and a detonation (R5j) need no sight of the enemies.
        if (!IsTarget || Mode is InteractionMode.Treat or InteractionMode.Detonate or InteractionMode.Aim or InteractionMode.Fortify or InteractionMode.Orthodoxy or InteractionMode.LayHands or InteractionMode.Mend or InteractionMode.Hide or InteractionMode.Ram or InteractionMode.SetMine or InteractionMode.Defuse or InteractionMode.Element or InteractionMode.Loudspeakers || Actor is not { } actor)
        {
            return [];
        }
        // Performance: worked out once per state and acting model (the state is immutable; a new one is a new object).
        if (_sights is null || !ReferenceEquals(_sightsState, _state) || _sightsActor != actor)
        {
            _sights = Client.Core.TargetSights.Of(_state, actor);
            _sightsState = _state;
            _sightsActor = actor;
        }
        return _sights;
    }

    private IReadOnlyList<TargetSight>? _sights;
    private MatchState? _sightsState;
    private ModelId? _sightsActor;

    // Performance: Previews.Target for one target, worked out once per state. Opening Combat, choosing Shoot, Charge or
    // Fight, pointing at an enemy and clicking it all ask for the same previews; before, each asked again (a Charge
    // preview can take tens of milliseconds). The answer is a function of the state, the seat, the action, the acting
    // model and the target only, and MatchState is immutable, so it is kept exactly as long as the state object is the
    // same one (Update, choosing a unit or dropping it replace the state and so empty the memo). Nothing is decided from
    // an older state, and the server still checks every command itself.
    // Rules 1.1 (U151): the enemies picked for Raining Blood, for this state and acting model only.
    private List<ModelId> RainPicked()
    {
        if (!ReferenceEquals(_rainState, _state) || _rainActor != Actor)
        {
            _rainPicked.Clear();
            _rainState = _state;
            _rainActor = Actor;
        }
        return _rainPicked;
    }

    public IReadOnlyList<ModelId> RainTargets => Mode == InteractionMode.RainingBlood ? RainPicked() : [];

    private readonly List<ModelId> _rainPicked = [];
    private MatchState? _rainState;
    private ModelId? _rainActor;

    private Preview TargetPreview(Seat seat, PreviewKind kind, ModelId actor, ModelId target, int weapon = 0)
    {
        if (kind == PreviewKind.RainingBlood)
        {
            // The picked enemies, with this one added: not memoised, as the picks change it.
            var picks = RainPicked().ToList();
            if (!picks.Contains(target))
            {
                picks.Add(target);
            }
            return Previews.Rain(_state, seat, actor, picks.TakeLast(3).ToList());
        }
        Remember(seat);
        if (!_targetMemo.TryGetValue((kind, actor, target, weapon), out var preview))
        {
            preview = Previews.Target(_state, seat, kind, actor, target, weapon);
            _targetMemo[(kind, actor, target, weapon)] = preview;
            TargetPreviewsWorkedOut++;
        }
        return preview;
    }

    // The memos below belong to one state object and seat; a new one empties them.
    private void Remember(Seat seat)
    {
        if (!ReferenceEquals(_memoState, _state) || _memoSeat != seat)
        {
            _targetMemo.Clear();
            _openMemo.Clear();
            _memoState = _state;
            _memoSeat = seat;
        }
    }

    // Performance: the action bar is worked out every frame, and asked Previews.ActionOpen for each action twice and the
    // rules' legal commands once each time (tens of milliseconds a frame in some states). Both depend only on the state
    // (and seat, model and action), so they are kept for the state object exactly like the target previews.
    private Rejection? ActionOpen(Seat seat, ModelId actor, PreviewKind kind, int? weapon = null)
    {
        Remember(seat);
        if (!_openMemo.TryGetValue((kind, actor, weapon), out var closed))
        {
            closed = Previews.ActionOpen(_state, seat, actor, kind, weapon);
            _openMemo[(kind, actor, weapon)] = closed;
        }
        return closed;
    }

    private IReadOnlyList<Command> LegalCommands()
    {
        if (!ReferenceEquals(_legalState, _state))
        {
            _legal = [.. TurnSequence.LegalCommands(_state)];
            _legalState = _state;
        }
        return _legal!;
    }

    private readonly Dictionary<(PreviewKind, ModelId, int?), Rejection?> _openMemo = [];
    private IReadOnlyList<Command>? _legal;
    private MatchState? _legalState;
    private readonly Dictionary<(PreviewKind, ModelId, ModelId, int), Preview> _targetMemo = [];
    private MatchState? _memoState;
    private Seat? _memoSeat;

    // How many target previews have been worked out (not taken from the memo), for the tests.
    public int TargetPreviewsWorkedOut { get; private set; }

    // Line-of-sight stage L6: while choosing where to move (Move, Dash, Retreat), how the model would see every enemy from
    // the end of a path the preview accepts, at the height the battlefield gives that point. The same rules function as
    // the target icons; it changes nothing about movement. Empty otherwise.
    public IReadOnlyList<TargetSight> DestinationSights()
    {
        if (!IsPath || Actor is not { } actor || Preview is not { Legal: true, Path.Count: > 1 } preview)
        {
            return [];
        }
        if (_destination is null || _destinationVersion != Version)
        {
            var end = preview.Path[^1].At;
            var at = new Rules.Core.Geometry.Point2(
                Rules.Core.Geometry.Length.FromThousandths((long)Math.Round(end.X * 1000)),
                Rules.Core.Geometry.Length.FromThousandths((long)Math.Round(end.Y * 1000)));
            _destination = Client.Core.TargetSights.Of(_state, actor, at);
            _destinationVersion = Version;
        }
        return _destination;
    }

    private IReadOnlyList<TargetSight>? _destination;
    private long _destinationVersion = -1;

    // Pointing at a model in Shoot, Charge or Fight (QoL H1): the preview of choosing it as the target, from the same rules
    // check as a click (Previews.Target on the same state), before anything is chosen. Null outside target modes or for the
    // model already chosen. Nothing is chosen or sent.
    public Preview? PreviewOf(ModelId target)
    {
        if (!IsTarget || _seat is not { } seat || Actor is not { } actor || target == Target || target == actor && Mode is not (InteractionMode.Treat or InteractionMode.Detonate or InteractionMode.Aim or InteractionMode.Fortify or InteractionMode.Orthodoxy or InteractionMode.LayHands or InteractionMode.Mend or InteractionMode.Hide or InteractionMode.Ram or InteractionMode.SetMine or InteractionMode.Defuse or InteractionMode.Element or InteractionMode.Loudspeakers))
        {
            return null;
        }
        if (_pointedVersion != Version || _pointedAt != target)
        {
            _pointed = TargetPreview(seat, Kind(Mode), actor, target, Weapon);
            _pointedVersion = Version;
            _pointedAt = target;
        }
        return _pointed;
    }

    private Preview? _pointed;
    private ModelId? _pointedAt;
    private long _pointedVersion = -1;

    // A left click on the table while placing or choosing a path. A plain click is the destination: when the preview
    // says the server would accept it, the caller sends it at once (Send); when the preview refuses, nothing is sent
    // (Refused, with RefusedNote saying why). Shift+click, or any click while splitting the move (InLegs), fixes a leg
    // instead, for a path around something.
    public ClickResult ClickAt(double x, double y, bool waypoint = false)
    {
        if (Pending is not null || !UsesCursor)
        {
            return ClickResult.None;
        }
        SetCursor(x, y);
        if (IsPath && (waypoint || InLegs))
        {
            return FixLeg();
        }
        if (Preview is not { } preview)
        {
            return ClickResult.None;
        }
        if (preview.Legal)
        {
            return ClickResult.Send;
        }
        Notice = $"Not sent: {preview.Refusal!.Text} ({preview.Refusal.RuleRef}) Choose another point; the keys can still send it (Space twice) for the server to decide.";
        Changed();
        return ClickResult.Refused;
    }

    // Fixes a leg to the cursor, if the model can go that way; it need not be able to stop there. While splitting the
    // move, a click on the last corner again sends it.
    private ClickResult FixLeg()
    {
        if (_waypoints.Count > 0 && Math.Sqrt(Math.Pow(Cursor.X - _waypoints[^1].X, 2) + Math.Pow(Cursor.Y - _waypoints[^1].Y, 2)) <= SameCorner)
        {
            BackToLegs();
            return !InLegs ? ClickResult.None : Preview is { Legal: true } ? ClickResult.Send : NotFixed();
        }
        return Preview is not { } preview ? ClickResult.None : !preview.Passes ? NotFixed() : AddPoint() ? ClickResult.Waypoint : ClickResult.None;
    }

    // A click this close to the last corner (inches) means that corner.
    private const double SameCorner = 0.2;

    private ClickResult NotFixed()
    {
        if (Preview is not { Refusal: { } refusal })
        {
            return ClickResult.None;
        }
        Notice = $"Not sent: {refusal.Text} ({refusal.RuleRef}) Choose another point; the legs already fixed stay.";
        Changed();
        return ClickResult.Refused;
    }

    // What to show above the model when a click was not sent: too far for its movement, or not a legal end point.
    public UnitNote? RefusedNote()
    {
        if (Preview is not { Refusal: { } refusal } preview)
        {
            return null;
        }
        var text = preview.Kind == PreviewKind.Place ? "INVALID PLACEMENT"
            : preview.Path.Count > 0 && Reach() is { } reach && preview.Path[^1].Inches > reach + 1e-9 ? "TOO FAR"
            : refusal.Code == Rules.Core.ReasonCode.RetreatEndsEngaged ? "TOO CLOSE"
            : "INVALID MOVE";
        return new UnitNote(preview.Model, text, NoteTone.Failure);
    }

    // Where the acting model could end its Move, Dash or Retreat with one more straight leg (Previews.Reachable), worked
    // out again only when the state, the action or the waypoints change (not when the cursor moves).
    public IReadOnlyList<TablePoint> ReachArea()
    {
        if (!IsPath || _seat is not { } seat || Actor is not { } actor)
        {
            return [];
        }
        var key = (_state, Mode, actor, string.Join(";", _waypoints), Sides);
        if (_area is null || !_areaKey.Equals(key))
        {
            _area = Previews.Reachable(_state, seat, Kind(Mode), actor, [.. _waypoints.Select(p => Previews.PointAt(p.X, p.Y))], sides: Sides);
            _areaKey = key;
        }
        return _area;
    }

    private IReadOnlyList<TablePoint>? _area;
    private (MatchState, InteractionMode, ModelId, string, bool) _areaKey;

    // Towers proposal, stage T6: whether a Move or Dash to another level climbs a tower's side (a Risky Success Roll,
    // p. 39) instead of using a ladder. K switches it; a new action starts with ladders.
    public bool ClimbSides { get; private set; }

    private bool Sides => ClimbSides && Mode is InteractionMode.Move or InteractionMode.Dash;

    // Can K switch it now: a Move or Dash on a battlefield with towers.
    public bool CanClimbSides => Mode is InteractionMode.Move or InteractionMode.Dash && _state.Setup?.Scenario?.Battlefield.Terrain.Any(t => t.IsTower) == true;

    public bool ToggleClimbSides()
    {
        if (!CanClimbSides)
        {
            return false;
        }
        ClimbSides = !ClimbSides;
        _armed = false;
        Changed();
        return true;
    }

    // How the bar names a model ("Runner (b2)"); the battlefield sets it from its scene.
    public Func<ModelId, string> NameOf { get; set; } = id => id.Value;

    // Its name without the id ("Yeoman"), or null when only the id is known.
    private string? NameOnly(ModelId id) => NameOf(id) is var name && name == id.Value ? null : name.Replace($" ({id.Value})", "", StringComparison.Ordinal);

    // A model on a button as the table labels it ("B3"): short; the tip gives its name.
    private static string Tag(ModelId id) => id.Value.ToUpperInvariant();

    private static string ConfirmLabel(InteractionMode mode) => mode switch
    {
        InteractionMode.Place => "Place here",
        InteractionMode.Move => "Move here",
        InteractionMode.Dash => "Dash here",
        InteractionMode.Retreat => "Retreat here",
        InteractionMode.Shoot => "Shoot target",
        InteractionMode.Blast => "Blast here",
        InteractionMode.Charge => "Charge target",
        InteractionMode.Treat => "Treat",
        InteractionMode.Detonate => "Detonate",
        InteractionMode.Aim => "Aim",
        InteractionMode.Fortify => "Fortify",
        InteractionMode.Orthodoxy => "Enforce Orthodoxy",
        InteractionMode.LayHands => "Lay on Hands",
        InteractionMode.Mend => "Mend",
        InteractionMode.Hide => "Hide",
        InteractionMode.Ram => "Battering Ram",
        InteractionMode.SetMine => "Set Mine",
        InteractionMode.Defuse => "Defuse Mine",
        InteractionMode.Element => "Elemental Change",
        InteractionMode.PuppetMaster => "Puppet Master",
        InteractionMode.Loudspeakers => "Loudspeakers",
        InteractionMode.RainingBlood => "Raining Blood",
        _ => "Fight target",
    };

    // What each action does, in a line, with its optional key.
    public static string Tip(InteractionMode mode) => mode switch
    {
        InteractionMode.Place => "Place your next model in your deployment zone: click a spot (key L).",
        InteractionMode.Move => "Move up to the model's Movement: click a spot in the shaded area to move there; Split move goes in several legs, round a wall (key M).",
        InteractionMode.Dash => "Move again up to the model's Movement, with a Risky roll that decides whether it works: click a spot in the shaded area (key D).",
        InteractionMode.Retreat => "Leave melee: click a spot in the shaded area, more than 1\" from every enemy; enemies within 1\" may attack first (key R).",
        InteractionMode.Shoot => "Shoot an enemy in range and in sight: click a target, then Confirm shoot beside it (key S).",
        InteractionMode.Charge => "Charge an enemy within 12\" into melee; a D6 adds reach: in Combat (C), choose Charge, click a target, then Confirm charge beside it (key 2).",
        InteractionMode.Fight => "Attack an enemy within 1\": click a target, then Confirm fight beside it (key X).",
        InteractionMode.Blast => "Aim a BLAST weapon at a point in sight and range: click the point (in Combat, keys 7, 8 and 9).",
        InteractionMode.Treat => "Treat the model itself or a friend within 1\" with its Medi-kit: a Risky roll removes 1 Blood Marker, or stands up a Down friend; click the model, then Confirm treat beside it (key H).",
        InteractionMode.Detonate => "Detonate the model's Martyrdom Device, once per game: an Injury Roll for every model within 3\", friend or foe, itself included (4D6 added together); +1 INJURY DICE within 1\". Click the model, then Confirm (key B).",
        InteractionMode.Aim => "Aim: a Risky roll at +2 DICE; on a Success the model's Ranged Attacks get +2 DICE for the rest of this activation. Click the model, then Confirm (key I).",
        InteractionMode.Fortify => "Fortify: a Risky roll; on a Success the model has COVER until it moves. Click the model, then Confirm (key V).",
        InteractionMode.Orthodoxy => "Enforced Orthodoxy: a Risky roll at +1 DICE; on a Success every Down friend within 8\" stands up. Click the model, then Confirm (key Y).",
        InteractionMode.Mend => "Mend (Al-inbiq Kit): a Risky roll removes D3 Blood or Infection Markers from the model itself or a friendly ARTIFICIAL model within 1\"; click the model, then Confirm.",
        InteractionMode.LayHands => "Laying on of Hands: a Success Roll removes 1 Blood Marker (3 on a Critical) from the model itself or a friend within 6\"; click the model, then Confirm (key Z).",
        InteractionMode.Hide => "Hide: touching terrain at least 1/2\" high, a Risky roll at +1 DICE; on a Success enemies cannot shoot at it or charge it until it acts or an enemy comes within 1.5\". Click the model, then Confirm (key W).",
        InteractionMode.Ram => "Living Battering Ram: right after a Charge, a Success Roll against every standing model within 1\" (-1 DICE against a 40 mm base or larger); each one rolled against with a Success is taken Down. Click the model, then Confirm.",
        InteractionMode.SetMine => "Set Mine: touching a terrain piece up to 8\" by 8\", a roll at +2 DICE; on a Success the piece is MINED and goes off under the next model without NEGATE MINED that touches it. Click the model, then Confirm.",
        InteractionMode.Defuse => "Defuse Mine: touching a MINED piece, a Risky roll; on a Success it is no longer MINED. Click the model, then Confirm.",
        InteractionMode.Element => "Elemental Change: a Risky roll at +1 DICE; on a Success its weapons' element becomes the one named. Choose it again for the other element. Click the model, then Confirm.",
        InteractionMode.PuppetMaster => "Puppet Master: a Risky roll; on a Success another model within 12\" in sight is moved up to a D6\" in a straight line, where you choose. Click the model, then Confirm.",
        InteractionMode.Loudspeakers => "Loudspeakers: a Risky roll at +2 DICE; on a Success every friend within 8\" moves up to 3\" at the nearest enemy it can see. Click the model, then Confirm.",
        InteractionMode.RainingBlood => "Raining Blood, a spell: click 1 to 3 enemies within 18\" (a click again drops one), then Confirm; it costs a Sin Marker for each, and each gets a Blood Marker.",
        InteractionMode.Combat => "Shoot, Charge or Fight: choose the attack (1, 2, 3), click an enemy the rules accept (ringed), then Confirm beside it (or Space); an attack the rules refuse is greyed out with the reason (key C).",
        _ => "",
    };

    // Battlefield UI 2, stage N2 (decision D3, approved by Jason on 2026-10-21): when the rules leave the activating model
    // of the seat shown nothing to do (Rules.Core.Activation.Finished, on the server's state), the battlefield says so
    // and, AutoEndDelay seconds later, sends EndActivation once, as the End activation button would. Esc keeps the
    // activation going (the button still ends it). Never while a command is on its way, while a unit is only chosen, or
    // for the seat not shown (hot-seat). The server decides; once sent for an activation it is never sent again for it,
    // so a refusal is shown, not repeated.
    public const double AutoEndDelay = 1.5;

    // Off only for the UI check's driver, which plays its own fixed sequence of commands (on in the game).
    public bool AutoEnd { get; set; } = true;

    // The note shown while the activation is about to end by itself; null otherwise.
    public string? AutoEndNote { get; private set; }

    // How many EndActivation commands were sent by this (for the tests and the UI check).
    public int AutoEndsSent { get; private set; }

    private MatchState? _finishedFor;
    private bool _finished;
    private string? _autoEndKey;
    private double _autoEndSince;
    private string? _autoEndKept;
    private string? _autoEndSent;

    // The activation the rules say is finished and that this seat may end now, as "turn|model"; null when there is none.
    private string? FinishedActivation()
    {
        if (!AutoEnd || Pending is not null || Chosen is not null || _seat is not { } seat || _server.ActiveModel is not { } active
            || _server.FindModel(active)?.Seat != seat)
        {
            return null;
        }
        if (!ReferenceEquals(_finishedFor, _server))
        {
            _finishedFor = _server;
            _finished = Activation.Finished(_server);
        }
        return _finished ? $"{_server.Turn}|{active.Value}" : null;
    }

    // Called every frame with the time in seconds (passed in, so it is tested without a clock). Returns the server's
    // answer when it sent EndActivation, else null.
    public async Task<Feedback?> TickAutoEndAsync(double now)
    {
        var key = FinishedActivation();
        if (key is null || key == _autoEndKept || key == _autoEndSent)
        {
            if (AutoEndNote is not null)
            {
                AutoEndNote = null;
                _autoEndKey = null;
                Changed();
            }
            return null;
        }
        var active = _server.ActiveModel!.Value;
        if (_autoEndKey != key)
        {
            _autoEndKey = key;
            _autoEndSince = now;
            AutoEndNote = $"Nothing left for {NameOf(active)} to do: its activation ends by itself. Esc keeps it going.";
            Changed();
            return null;
        }
        if (now - _autoEndSince < AutoEndDelay)
        {
            return null;
        }
        _autoEndSent = key;
        _autoEndKey = null;
        AutoEndNote = null;
        AutoEndsSent++;
        return await SendCommandAsync(new EndActivation(_server.FindModel(active)!.Seat), $"End {NameOf(active)}'s activation");
    }

    // Esc while the note is shown: the activation goes on (the End activation button ends it). False when no note was shown.
    public bool KeepActivation()
    {
        if (AutoEndNote is null)
        {
            return false;
        }
        _autoEndKept = _autoEndKey;
        _autoEndKey = null;
        AutoEndNote = null;
        Notice = "The activation goes on: nothing is left the rules allow but End activation.";
        Changed();
        return true;
    }

    // Sends a command the rules offer outright (Activate, End activation), as its hint button does: once, answered by the
    // server.
    public async Task<Feedback?> SendCommandAsync(Command command, string label)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (Pending is not null)
        {
            Notice = WaitingNotice;
            Changed();
            return null;
        }
        Clear();
        return await SendNow(command, label);
    }

    public bool Start(InteractionMode mode)
    {
        if (Pending is not null)
        {
            Notice = WaitingNotice;
            Changed();
            return false;
        }
        if (mode == InteractionMode.None)
        {
            Cancel();
            return true;
        }
        if (!Available.Contains(mode))
        {
            Notice = Available.Count == 0
                ? "Nothing to preview now: previews are for placing your models on your deployment turn and for the actions of your activating model."
                : $"{Words(mode)} is not one of the choices now.";
            Changed();
            return false;
        }
        // Rules 1.1 (U157): choosing Elemental Change again switches to the other element (kept as the "weapon", 0 or 1).
        var element = Mode == InteractionMode.Element && mode == InteractionMode.Element ? 1 - Weapon : 0;
        Clear();
        Mode = mode;
        Weapon = element;
        if (mode == InteractionMode.Place)
        {
            _placeDismissed = false;
            Actor = NextToPlace();
            Cursor = ZoneCentre();
        }
        else
        {
            Actor = _state.ActiveModel;
            Cursor = TablePoint.Of(_state.FindModel(Actor!.Value)!.Position!.Value);
            // Stage N1: no target is chosen for the player; a click on an enemy (or N and P) chooses one.
            Target = null;
        }
        Changed();
        return true;
    }

    // Stage U1: Esc and a right-click take an attack picked from the Combat menu back to the menu; all (the card's Cancel
    // button) leaves the choice altogether.
    public void Cancel(bool all = false)
    {
        if (Pending is not null || (Mode == InteractionMode.None && Notice is null))
        {
            return;
        }
        if (Mode == InteractionMode.Place)
        {
            _placeDismissed = true;
        }
        // Stage U1: an attack picked from the Combat menu goes back to the menu; Esc again leaves Combat.
        if (!all && FromCombat && IsCombatPick(Mode) && Available.Contains(InteractionMode.Combat))
        {
            var actor = Actor;
            Clear();
            Mode = InteractionMode.Combat;
            Actor = actor;
            Changed();
            return;
        }
        Clear();
        Changed();
    }

    // Roster stage R5a (U105): while a missed SCATTER attack waits for this seat to say where it lands, a click on the
    // battlefield at (x, y): the point the scatter distance from where the attack scatters from, in the click's
    // direction, as the ScatterAttack the rules accept there; null when that is not this moment or the rules refuse it
    // (off the battlefield, out of sight). The decision bar's compass points stay as they were.
    // U176: a click on the battlefield while placing a Supply Cache or a reinforcement: the command the rules accept
    // there (a reinforcement snaps to the nearest legal edge point for the first reserve), or null.
    public Command? RaidClickAt(double x, double y)
    {
        if (_state.Pending is not { } pending || _seat is not { } seat || pending.Seat != seat)
        {
            return null;
        }
        var at = Previews.PointAt(x, y);
        if (pending.Kind == DecisionKind.PlaceCache)
        {
            var cache = new PlaceCache(seat, at);
            return TurnSequence.Check(_state, cache) is null ? cache : null;
        }
        if (pending.Kind == DecisionKind.Gear && TurnSequence.GearAsked(_state) is { What: Gear.SecretPaths } secret && _state.Setup is { Scenario.Battlefield: { } field } setup)
        {
            // It snaps to the nearest edge, within 3".
            var radius = setup.ProfileOf(secret.Model)!.FarRadius;
            Point2[] edges = [new(radius, at.Y), new(field.Width - radius, at.Y), new(at.X, radius), new(at.X, field.Height - radius)];
            return edges.Where(p => Math.Abs((p.X - at.X).Thousandths) + Math.Abs((p.Y - at.Y).Thousandths) <= 3000).OrderBy(p => Math.Abs((p.X - at.X).Thousandths) + Math.Abs((p.Y - at.Y).Thousandths))
                .Select(p => new UseGear(seat, true) { At = p }).FirstOrDefault(c => TurnSequence.Check(_state, c) is null);
        }
        if (pending.Kind != DecisionKind.Reinforce)
        {
            return null;
        }
        var reserve = Rules.Core.Scenarios.Reinforcements.Reserves(_state, seat).FirstOrDefault();
        if (reserve is null)
        {
            return null;
        }
        double Far(Point2 p) => Math.Sqrt(Math.Pow(p.X.Thousandths / 1000.0 - x, 2) + Math.Pow(p.Y.Thousandths / 1000.0 - y, 2));
        var best = Rules.Core.Scenarios.Reinforcements.Points(_state, seat, reserve)
            .OrderBy(Far).Cast<Point2?>().FirstOrDefault();
        if (best is not { } point || Far(point) > 3)
        {
            return null;
        }
        var command = new Reinforce(seat, reserve.Id, point);
        return TurnSequence.Check(_state, command) is null ? command : null;
    }

    public ScatterAttack? ScatterAt(double x, double y)
    {
        if (Pending is not null || ScatterCircle() is not { } circle || _seat is not { } seat)
        {
            return null;
        }
        var (dx, dy) = (x - circle.Centre.X, y - circle.Centre.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-6)
        {
            return null;
        }
        var command = new ScatterAttack(seat, Previews.PointAt(circle.Centre.X + dx / length * circle.Radius, circle.Centre.Y + dy / length * circle.Radius));
        return TurnSequence.Check(_state, command) is null ? command : null;
    }

    // Roster stage R5a: where this seat's scatter decision may land: the circle around the point it scatters from, its
    // radius the scatter distance in inches; null when no such decision is this seat's now.
    public (TablePoint Centre, double Radius)? ScatterCircle() =>
        _seat is { } seat && _state.Pending is { Kind: DecisionKind.ChooseScatterPoint } pending && pending.Seat == seat
        && TurnSequence.ScatterOrigin(_state) is { } origin && _state.InProgress is { } progress
            ? (TablePoint.Of(origin), progress.ScatterInches)
            : null;

    // Moves the cursor by inches (east and south are positive), kept on the table.
    public void MoveCursor(double dx, double dy) => SetCursor(Cursor.X + dx, Cursor.Y + dy);

    public void SetCursor(double x, double y)
    {
        // While a command is on its way the choice stays exactly what was sent (Pending), until the server answers.
        if (Pending is not null || !UsesCursor || _state.Setup?.Scenario is not { } scenario)
        {
            return;
        }
        var width = TableRect.Inches(scenario.Battlefield.Width);
        var depth = TableRect.Inches(scenario.Battlefield.Height);
        var next = new TablePoint(Math.Round(Math.Clamp(x, 0, width), 3), Math.Round(Math.Clamp(y, 0, depth), 3));
        if (next == Cursor)
        {
            return;
        }
        Cursor = next;
        _armed = false;
        Changed();
    }

    // Path modes: the cursor becomes a fixed waypoint, and the next leg starts there.
    public bool AddPoint()
    {
        if (Pending is not null || !IsPath || (_waypoints.Count > 0 && _waypoints[^1] == Cursor) || _waypoints.Count >= Rules.Core.Events.ModelMoved.MaxWaypoints)
        {
            return false;
        }
        _waypoints.Add(Cursor);
        _armed = false;
        Changed();
        return true;
    }

    public bool RemovePoint()
    {
        if (Pending is not null || !IsPath || _waypoints.Count == 0)
        {
            return false;
        }
        _waypoints.RemoveAt(_waypoints.Count - 1);
        _armed = false;
        if (InLegs)
        {
            BackToLegs();
        }
        Changed();
        return true;
    }

    // Stage U1: the Combat menu, before any target: Shoot, Charge and Fight for the acting model. An entry is open when the
    // rules open that action (Previews.ActionOpen) and accept at least one enemy as its target (Previews.Target, the same
    // check as choosing it); else it is greyed out with the rules' reason (for the nearest enemy when none is accepted).
    public IReadOnlyList<CombatEntry> CombatEntries()
    {
        if (Mode != InteractionMode.Combat || Pending is not null || _seat is not { } seat || Actor is not { } actor)
        {
            return [];
        }
        if (_combatEntries is not null && _combatVersion == Version)
        {
            return _combatEntries;
        }
        var entries = new List<CombatEntry>();
        var enemies = Targets();
        // Keys 1-3 are Shoot, Charge and Fight with the first weapon; 4 and 5 Shoot and Fight with a second one (R3); 6
        // throws grenades (R4a).
        var choices = new List<(InteractionMode Mode, int Weapon, string Key)> { (InteractionMode.Shoot, 0, "1"), (InteractionMode.Charge, 0, "2"), (InteractionMode.Fight, 0, "3") };
        foreach (var (mode, weapon, key) in new[] { (InteractionMode.Shoot, 1, "4"), (InteractionMode.Fight, 1, "5"), (InteractionMode.Shoot, ModelProfile.GrenadeWeapon, "6") })
        {
            if (Previews.WeaponsOf(_state, actor, Kind(mode)).Contains(weapon))
            {
                choices.Add((mode, weapon, key));
            }
        }
        // Rules 1.1 (U151): Burning Inferno at 1, 2 or 3 Sin Markers (no key).
        for (var cost = 1; cost <= 3; cost++)
        {
            if (Previews.WeaponsOf(_state, actor, PreviewKind.Shoot).Contains(ModelProfile.InfernoWeapon + cost - 1))
            {
                choices.Add((InteractionMode.Shoot, ModelProfile.InfernoWeapon + cost - 1, ""));
            }
        }
        // Roster stage R5i: 0 is Piston Legs' Grind to Dust ACTION.
        if (_state.Setup?.ProfileOf(actor) is { GrindsToDust: true })
        {
            choices.Add((InteractionMode.Fight, ModelProfile.GrindWeapon, "0"));
        }
        // Roster stage R6d (U120): a Trample ACTION; 0 too, unless the model also has Grind to Dust.
        if (_state.Setup?.ProfileOf(actor) is { Tramples: true } trampler)
        {
            choices.Add((InteractionMode.Fight, ModelProfile.TrampleWeapon, trampler.GrindsToDust ? "" : "0"));
        }
        // Roster stage R5a: 7, 8 and 9 aim a BLAST weapon (first, second, grenade) at a point.
        foreach (var weapon in Previews.BlastWeaponsOf(_state, actor))
        {
            choices.Add((InteractionMode.Blast, weapon, weapon == 0 ? "7" : weapon == 1 ? "8" : "9"));
        }
        // Rules 1.1 (U151): Burning Inferno aimed at a point, at 1, 2 or 3 Sin Markers (no key).
        if (_state.Setup?.ProfileOf(actor) is { BurningInferno: true })
        {
            for (var cost = 1; cost <= 3; cost++)
            {
                choices.Add((InteractionMode.Blast, ModelProfile.InfernoWeapon + cost - 1, ""));
            }
        }
        foreach (var (mode, weapon, key) in choices)
        {
            if (!IsAvailable(mode))
            {
                continue;
            }
            if (mode == InteractionMode.Blast)
            {
                var blastLabel = ModelProfile.InfernoCost(weapon) is > 0 and var pointSins ? $"Burning Inferno at a point, {pointSins} Sin" : _state.Setup?.ProfileOf(actor)?.Flames(weapon) == true ? "Flame line" : weapon == 0 ? "Blast a point" : weapon == ModelProfile.GrenadeWeapon ? "Grenade at a point" : "2nd weapon at a point";
                entries.Add(ActionOpen(seat, actor, PreviewKind.Point, weapon) is { } shut
                    ? new CombatEntry(mode, blastLabel, key, false, $"{shut.Text} ({shut.RuleRef})", 0, weapon)
                    : new CombatEntry(mode, blastLabel, key, true, null, 0, weapon));
                continue;
            }
            var label = weapon == 0 ? Words(mode) : ModelProfile.InfernoCost(weapon) is > 0 and var sins ? $"Burning Inferno, {sins} Sin" : weapon == ModelProfile.GrenadeWeapon ? "Throw grenade" : weapon == ModelProfile.GrindWeapon ? "Grind to Dust" : weapon == ModelProfile.TrampleWeapon ? "Trample" : $"{Words(mode)}, 2nd weapon";
            if (ActionOpen(seat, actor, Kind(mode), weapon) is { } closed)
            {
                entries.Add(new CombatEntry(mode, label, key, false, $"{closed.Text} ({closed.RuleRef})", 0, weapon));
                continue;
            }
            var verdicts = enemies.Select(t => TargetPreview(seat, Kind(mode), actor, t, weapon)).ToList();
            var legal = verdicts.Count(v => v.Legal);
            var why = legal > 0 ? null
                : verdicts.Select(v => v.Refusal).FirstOrDefault(r => r is not null) is { } first ? $"No enemy can be the target: {first.Text} ({first.RuleRef})"
                : "No enemy can be the target.";
            entries.Add(new CombatEntry(mode, label, key, legal > 0, why, legal, weapon));
        }
        _combatEntries = entries;
        _combatVersion = Version;
        return entries;
    }

    private IReadOnlyList<CombatEntry>? _combatEntries;
    private long _combatVersion = -1;

    // Stage U1: picks an attack from the Combat menu (a click, or keys 1, 2 and 3). The attack becomes the one being chosen,
    // with no target yet: the player clicks an enemy the rules accept (ringed), then Confirm beside it. A greyed-out entry
    // picked by a click does nothing; by a key it is chosen anyway (so the keyboard keeps "confirm twice to send anyway").
    // Nothing is ever sent from here.
    public CombatPick ChooseCombat(InteractionMode mode, bool byKey = false, int weapon = 0)
    {
        if (Pending is not null || Mode != InteractionMode.Combat || !IsCombatPick(mode) || CombatEntries().FirstOrDefault(e => e.Mode == mode && e.Weapon == weapon) is not { } entry)
        {
            return CombatPick.None;
        }
        if (!entry.Enabled && !byKey)
        {
            return CombatPick.None;
        }
        Mode = mode;
        Weapon = weapon;
        FromCombat = true;
        Target = null;
        if (mode == InteractionMode.Blast && Actor is { } aiming && _state.FindModel(aiming)?.Position is { } from)
        {
            // The point starts on the attacker; the cursor (or a click) moves it.
            Cursor = TablePoint.Of(from);
        }
        _armed = false;
        Notice = null;
        Changed();
        return CombatPick.Target;
    }

    // Stage K4: the models of the seat shown still to place, in order (for the bar's chips and the UI check).
    public IReadOnlyList<ModelId> ToPlace => [.. Undeployed().Select(m => m.Id)];

    // Stage K4: a chip on the bar: the model to place next. Nothing is sent.
    public void PickToPlace(ModelId id)
    {
        if (Pending is not null || Mode != InteractionMode.Place || Actor == id || !Undeployed().Any(m => m.Id == id))
        {
            return;
        }
        Actor = id;
        _placeNext = id;
        _armed = false;
        Changed();
    }

    // The next (or previous) choice: the target for Shoot, Charge and Fight; the model to place during Deployment.
    public void NextChoice(bool forward = true)
    {
        var choices = Mode == InteractionMode.Place ? Undeployed().Select(m => m.Id).ToList() : IsTarget ? Targets() : [];
        var current = Mode == InteractionMode.Place ? Actor : Target;
        if (Pending is not null || choices.Count == 0)
        {
            return;
        }
        var at = current is { } c ? choices.IndexOf(c) : -1;
        var next = at < 0 ? (forward ? choices[0] : choices[^1]) : choices[((at + (forward ? 1 : -1)) % choices.Count + choices.Count) % choices.Count];
        if (Mode == InteractionMode.Place)
        {
            Actor = next;
            _placeNext = next;
        }
        else
        {
            Target = next;
        }
        _armed = false;
        Changed();
    }

    // Target modes: pick a model directly (a click). Any model may be picked; the preview says if the server would refuse.
    public void SetTarget(ModelId id)
    {
        // Rules 1.1 (U151): Raining Blood picks up to 3 enemies: a click adds one, a click on a picked one drops it.
        if (Pending is null && Mode == InteractionMode.RainingBlood)
        {
            var picked = RainPicked();
            if (picked.Remove(id))
            {
                Target = picked.Count > 0 ? picked[^1] : null;
            }
            else
            {
                if (picked.Count == 3)
                {
                    picked.RemoveAt(0);
                }
                picked.Add(id);
                Target = id;
            }
            _armed = false;
            Changed();
            return;
        }
        if (Pending is not null || !IsTarget || Target == id)
        {
            return;
        }
        Target = id;
        _armed = false;
        Changed();
    }

    // The models a target can be cycled through: enemies on the table, nearest first.
    public List<ModelId> Targets()
    {
        if (Actor is not { } actor || _state.FindModel(actor) is not { Position: { } from } me)
        {
            return [];
        }
        // Roster stage R5j/R6b: a detonation's, an Aim's and a Fortify's only choice is the model itself.
        if (Mode is InteractionMode.Detonate or InteractionMode.Aim or InteractionMode.Fortify or InteractionMode.Orthodoxy or InteractionMode.Hide or InteractionMode.Ram or InteractionMode.SetMine or InteractionMode.Defuse or InteractionMode.Element or InteractionMode.Loudspeakers)
        {
            return [actor];
        }
        // Roster stage R5h: a Treat chooses among the model itself and its friends instead of the enemies.
        // Roster stage R6e: a Laying on of Hands the same.
        var treat = Mode is InteractionMode.Treat or InteractionMode.LayHands or InteractionMode.Mend;
        // Rules 1.1 (U147): Puppet Master chooses any other model.
        var any = Mode is InteractionMode.PuppetMaster;
        return _state.Models
            .Where(m => (any ? m.Id != actor : treat ? m.Seat == me.Seat : m.Seat != me.Seat) && m.Position is not null && m.Status != ModelStatus.OutOfAction)
            .OrderBy(m => Distance(from, m.Position!.Value))
            .ThenBy(m => m.Id.Value, StringComparer.Ordinal)
            .Select(m => m.Id)
            .ToList();
    }

    // The preview for the current choice, worked out once per change; null while there is nothing to preview yet.
    public Preview? Preview
    {
        get
        {
            if (_stale)
            {
                _preview = Compute();
                _stale = false;
            }
            return _preview;
        }
    }

    // The path the command would carry: the fixed waypoints, then the cursor if it is somewhere new.
    public IReadOnlyList<TablePoint> PathPoints()
    {
        if (!IsPath || Actor is not { } actor || _state.FindModel(actor)?.Position is not { } start)
        {
            return [];
        }
        var points = new List<TablePoint>(_waypoints);
        var last = points.Count > 0 ? points[^1] : TablePoint.Of(start);
        if (Cursor != last)
        {
            points.Add(Cursor);
        }
        return points;
    }

    private const string WaitingNotice = "Waiting for the server's answer to the command already sent; nothing else was sent.";

    // Sends the previewed command to the server, once, and reports the server's answer. Returns that answer, or null when
    // nothing was sent (no preview, already waiting, a refusing preview confirmed only once, no match).
    public async Task<Feedback?> ConfirmAsync()
    {
        if (Pending is not null)
        {
            Notice = WaitingNotice;
            Changed();
            return null;
        }
        if (InLegs)
        {
            BackToLegs();
        }
        if (Preview is not { } preview)
        {
            Notice = Mode == InteractionMode.None ? "Choose an action first." : "Nothing to send yet: choose a point or a target.";
            Changed();
            return null;
        }
        if (preview.Refusal is { } refusal && !_armed)
        {
            _armed = true;
            Notice = $"Not sent: the preview says the server would refuse. {refusal.Text} ({refusal.RuleRef}) Confirm again to send it anyway; the server decides.";
            Changed();
            return null;
        }
        return await SendNow(preview.Command, Describe(preview));
    }

    // Activates one of your models: the same command as its "Activate" hint button, sent the same way.
    public async Task<Feedback?> ActivateAsync(ModelId model)
    {
        if (Pending is not null)
        {
            Notice = WaitingNotice;
            Changed();
            return null;
        }
        if (_seat is not { } seat)
        {
            Notice = "Not in a match: nothing was sent.";
            Changed();
            return null;
        }
        Clear();
        Chosen = null;
        _state = _server;
        return await SendNow(new ActivateModel(seat, model), $"Activate {model.Value}");
    }

    // A command for a unit that is only chosen: ActivateModel first, and the command only once the server has accepted
    // that activation. A refused (or lost) activation sends nothing more.
    private async Task<Feedback?> SendNow(Command command, string label)
    {
        if (Chosen is { } chosen && _seat is { } seat && command is not ActivateModel)
        {
            var activated = await SendOne(new ActivateModel(seat, chosen), $"Activate {NameOf(chosen)}", keepChoice: true);
            if (activated is not { Kind: FeedbackKind.Accepted })
            {
                return activated;
            }
        }
        return await SendOne(command, label, keepChoice: false);
    }

    // How many commands this battlefield has handed to the server (for the UI check: a second confirmation while one is
    // waiting adds none).
    public int SentCount { get; private set; }

    private async Task<Feedback?> SendOne(Command command, string label, bool keepChoice)
    {
        if (Send is not { } send)
        {
            Notice = "Not connected to a match: nothing was sent.";
            Changed();
            return null;
        }
        SentCount++;
        Pending = command;
        _armed = false;
        Answer = null;
        Notice = $"SENT: {label}. Waiting for the server's answer.";
        Changed();
        Feedback answer;
        try
        {
            answer = await send(command, label);
        }
        catch (Exception e)
        {
            // Whatever went wrong (a cancelled or failed send), the command may or may not have reached the server: report
            // it as unknown and never leave the battlefield stuck waiting.
            answer = new Feedback(FeedbackKind.Unknown, $"Sending failed ({e.GetType().Name}); the server reports what happened after reconnecting.");
        }
        Pending = null;
        Answer = answer;
        switch (answer.Kind)
        {
            case FeedbackKind.Accepted when keepChoice:
                // The activation is on the server now: the unit is no longer only chosen, and its action follows.
                Chosen = null;
                Notice = $"DONE: {label}.";
                break;
            case FeedbackKind.Accepted:
                Clear();
                Answer = answer;
                Notice = $"DONE: {label}. The server accepted it; the battlefield shows its result.";
                // Stage K4: when the server's events already placed it, the next placement starts now (else with them).
                if (command is PlaceModel placed && _state.FindModel(placed.Model) is { Deployed: true })
                {
                    AutoPlace();
                }
                // Stage K7: after an accepted charge, Combat opens on the charged enemy when the rules let it Fight.
                if (command is ChargeModel charged)
                {
                    _afterCharge = (charged.Model, charged.Target);
                    FightAfterCharge();
                }
                break;
            case FeedbackKind.Unknown:
                // The answer was lost: drop the choice so a second key press cannot send it twice.
                Clear();
                Answer = answer;
                Notice = $"UNKNOWN: {answer.Text} The choice was cleared so it is not sent twice.";
                break;
            default:
                var word = answer.Kind switch
                {
                    FeedbackKind.RulesRefused => "REFUSED BY THE RULES",
                    FeedbackKind.Stale => "OUT OF DATE",
                    _ => "NOT TAKEN",
                };
                if (Mode != InteractionMode.None && !StillPossible())
                {
                    Clear();
                    Answer = answer;
                }
                Notice = $"{word}: {answer.Text}{(answer.RuleRef is { } rule ? $" ({rule})" : "")}";
                if (answer.Kind == FeedbackKind.RulesRefused && ActorOf(command) is { } refusedFor)
                {
                    // Proposal G: a short word over the battlefield; the reason and the page are in the panel (Notice).
                    ServerNote = new UnitNote(refusedFor, "REFUSED", NoteTone.Failure);
                    ServerNotes++;
                }
                break;
        }
        Changed();
        return answer;
    }

    // The note to show above the model when the server refused its command (the full reason is in Notice), and how many
    // such notes there have been, so the battlefield shows each once.
    public UnitNote? ServerNote { get; private set; }

    public int ServerNotes { get; private set; }

    private static ModelId? ActorOf(Command command) => command switch
    {
        PlaceModel p => p.Model,
        MoveModel m => m.Model,
        DashModel d => d.Model,
        RetreatModel r => r.Model,
        Shoot s => s.Attacker,
        ShootPoint s => s.Attacker,
        ChargeModel c => c.Model,
        FightModel f => f.Model,
        ActivateModel a => a.Model,
        _ => null,
    };

    // The command in words, for the player and for the screen's "last command".
    public static string Describe(Preview preview) => preview.Command switch
    {
        PlaceModel p => $"Place {p.Model.Value} at {TablePoint.Of(p.At)}",
        MoveModel m => $"Move {m.Model.Value} to {TablePoint.Of(m.Path[^1])}",
        DashModel d => $"Dash {d.Model.Value} to {TablePoint.Of(d.Path[^1])}",
        RetreatModel r => $"Retreat {r.Model.Value} to {TablePoint.Of(r.Path[^1])}",
        Shoot s => $"Shoot {s.Target.Value} with {s.Attacker.Value}",
        ShootPoint s => $"Blast {TablePoint.Of(s.At)} with {s.Attacker.Value}",
        ChargeModel c => $"Charge {c.Target.Value} with {c.Model.Value}",
        FightModel { Weapon: ModelProfile.GrindWeapon } g => $"Grind {g.Target.Value} to dust with {g.Model.Value}",
        FightModel { Weapon: ModelProfile.TrampleWeapon } t => $"Trample {t.Target.Value} with {t.Model.Value}",
        FightModel f => $"Fight {f.Target.Value} with {f.Model.Value}",
        TriggerMartyrdom d => $"Detonate {d.Model.Value} (Martyrdom Device or Bursting Gut)",
        TakeSelfAction a => a.Target is { } on ? $"{Client.Core.Words.SelfAction(a.Action)} on {on.Value} with {a.Model.Value}" : $"{Client.Core.Words.SelfAction(a.Action)} with {a.Model.Value}",
        TreatModel t => $"Treat {t.Target.Value} with {t.Model.Value} ({(t.Choice == TreatChoice.StandUp ? "stand up" : "remove 1 Blood Marker")})",
        _ => preview.Verb,
    };

    // What the player needs to read: the action, the keys, and the preview's lines.
    public IReadOnlyList<string> Lines()
    {
        var lines = new List<string>();
        if (Chosen is { } chosen)
        {
            lines.Add($"{NameOf(chosen)} is chosen but not activated yet: nothing has been sent. Click another of your units to switch; its first action activates it.");
        }
        if (Mode == InteractionMode.None)
        {
            var available = Available;
            var offered = Offered;
            lines.Add(available.Count == 0
                ? "No action to preview right now."
                : offered.Count == 0
                    ? "No action is open to this model now; end its activation."
                    : $"Choose an action on the battlefield's bar: {string.Join(", ", offered.Select(Words))} (keys {string.Join(", ", offered.Select(Key))} also work).");
        }
        else
        {
            lines.Add($"{Words(Mode)} with {Actor?.Value}. {Help()}");
            if (UsesCursor)
            {
                lines.Add($"Cursor at {Cursor}.{(IsPath ? $" Waypoints fixed: {_waypoints.Count}." : "")}");
            }
            if (Preview is { } preview)
            {
                lines.AddRange(preview.Lines());
            }
            else
            {
                lines.Add(IsPath ? "Move the cursor to where the model should go." : "No target to preview.");
            }
        }
        if (Notice is { } notice)
        {
            lines.Add(notice);
        }
        return lines;
    }

    public static string Words(InteractionMode mode) => mode switch
    {
        InteractionMode.Place => "Place a model",
        InteractionMode.Move => "Move",
        InteractionMode.Dash => "Dash",
        InteractionMode.Retreat => "Retreat",
        InteractionMode.Shoot => "Shoot",
        InteractionMode.Charge => "Charge",
        InteractionMode.Fight => "Fight",
        InteractionMode.Combat => "Combat",
        InteractionMode.Blast => "Blast a point",
        InteractionMode.Treat => "Treat",
        InteractionMode.Detonate => "Detonate",
        InteractionMode.Aim => "Aim",
        InteractionMode.Fortify => "Fortify",
        InteractionMode.Orthodoxy => "Enforce Orthodoxy",
        InteractionMode.LayHands => "Lay on Hands",
        InteractionMode.Mend => "Mend",
        InteractionMode.Hide => "Hide",
        InteractionMode.Ram => "Battering Ram",
        InteractionMode.SetMine => "Set Mine",
        InteractionMode.Defuse => "Defuse Mine",
        InteractionMode.Element => "Elemental Change",
        InteractionMode.PuppetMaster => "Puppet Master",
        InteractionMode.Loudspeakers => "Loudspeakers",
        InteractionMode.RainingBlood => "Raining Blood",
        _ => "Nothing",
    };

    // The key that starts each action on the battlefield (F is Fit and P is Previous, so Fight is X and Place is L).
    public static string Key(InteractionMode mode) => mode switch
    {
        InteractionMode.Place => "L",
        InteractionMode.Move => "M",
        InteractionMode.Dash => "D",
        InteractionMode.Retreat => "R",
        InteractionMode.Shoot => "S",
        // Stage K6: C opens Combat; in Combat, 2 is Charge.
        InteractionMode.Charge => "2",
        InteractionMode.Fight => "X",
        InteractionMode.Combat => "C",
        InteractionMode.Blast => "7",
        InteractionMode.Treat => "H",
        InteractionMode.Detonate => "B",
        InteractionMode.Aim => "I",
        InteractionMode.Fortify => "V",
        InteractionMode.Orthodoxy => "Y",
        InteractionMode.LayHands => "Z",
        InteractionMode.Hide => "W",
        _ => "",
    };

    private string Help() => Mode switch
    {
        InteractionMode.Place => "Click a spot in your zone to place the model. Right-click or Esc cancels. Keys: arrows move the cursor (2\" with Shift), N and P choose the model, Space sends.",
        _ when IsPath => "Click a spot in the shaded area to go there (Split move, or Shift+click, fixes a leg of a path around something). Right-click or Esc cancels. Keys: arrows move the cursor (2\" with Shift), Enter fixes a point, Backspace removes one, Space sends."
            + (CanClimbSides ? (ClimbSides ? " K: back to ladders (now climbing a tower's side, a Risky roll)." : " K: climb a tower's side instead of a ladder (a Risky roll).") : ""),
        InteractionMode.Combat => "Choose Shoot, Charge or Fight; then click an enemy the rules accept (ringed) and Confirm beside it (or Space). An attack the rules refuse is greyed out with the reason. Right-click or Esc cancels. Keys: 1 Shoot, 2 Charge, 3 Fight; 7, 8 and 9 aim a BLAST weapon at a point.",
        InteractionMode.Blast => "Click the point to aim at (the ring is the blast); a click the preview accepts sends it. Right-click or Esc goes back to the Combat menu. Keys: arrows move the point (2\" with Shift), Space sends.",
        InteractionMode.Charge => "Click Confirm charge beside the target. Right-click or Esc cancels. Keys: N and P choose, Enter or Space sends.",
        _ => "Click a target (valid ones are marked), then Confirm beside it. Right-click or Esc cancels. Keys: N and P choose, Enter or Space sends.",
    };

    private Preview? Compute()
    {
        if (_seat is not { } seat || Actor is not { } actor)
        {
            return null;
        }
        switch (Mode)
        {
            case InteractionMode.Place:
                return Previews.Place(_state, seat, actor, Previews.PointAt(Cursor.X, Cursor.Y));
            case InteractionMode.Move or InteractionMode.Dash or InteractionMode.Retreat:
                var points = PathPoints();
                // Towers proposal, stage T4: a point on another level is reached by a ladder (Previews.Route).
                return points.Count == 0 ? null : Previews.Path(_state, seat, Kind(Mode), actor, Previews.Route(_state, actor, [.. points.Select(p => Previews.PointAt(p.X, p.Y))], Sides));
            case InteractionMode.Shoot or InteractionMode.Charge or InteractionMode.Fight or InteractionMode.Treat or InteractionMode.Detonate or InteractionMode.Aim or InteractionMode.Fortify or InteractionMode.Orthodoxy or InteractionMode.LayHands or InteractionMode.Mend or InteractionMode.Hide or InteractionMode.Ram or InteractionMode.SetMine or InteractionMode.Defuse or InteractionMode.Element or InteractionMode.PuppetMaster or InteractionMode.Loudspeakers or InteractionMode.RainingBlood:
                return Target is { } target ? TargetPreview(seat, Kind(Mode), actor, target, Weapon) : null;
            case InteractionMode.Blast:
                return Previews.Point(_state, seat, actor, Previews.PointAt(Cursor.X, Cursor.Y), Weapon);
            default:
                return null;
        }
    }

    private static PreviewKind Kind(InteractionMode mode) => mode switch
    {
        InteractionMode.Place => PreviewKind.Place,
        InteractionMode.Move => PreviewKind.Move,
        InteractionMode.Dash => PreviewKind.Dash,
        InteractionMode.Retreat => PreviewKind.Retreat,
        InteractionMode.Shoot => PreviewKind.Shoot,
        InteractionMode.Charge => PreviewKind.Charge,
        InteractionMode.Blast => PreviewKind.Point,
        InteractionMode.Treat => PreviewKind.Treat,
        InteractionMode.Detonate => PreviewKind.Detonate,
        InteractionMode.Aim => PreviewKind.Aim,
        InteractionMode.Fortify => PreviewKind.Fortify,
        InteractionMode.Orthodoxy => PreviewKind.Orthodoxy,
        InteractionMode.LayHands => PreviewKind.LayHands,
        InteractionMode.Mend => PreviewKind.Mend,
        InteractionMode.Hide => PreviewKind.Hide,
        InteractionMode.Ram => PreviewKind.Ram,
        InteractionMode.SetMine => PreviewKind.SetMine,
        InteractionMode.Defuse => PreviewKind.Defuse,
        InteractionMode.Element => PreviewKind.Element,
        InteractionMode.PuppetMaster => PreviewKind.PuppetMaster,
        InteractionMode.Loudspeakers => PreviewKind.Loudspeakers,
        InteractionMode.RainingBlood => PreviewKind.RainingBlood,
        _ => PreviewKind.Fight,
    };

    private bool StillPossible()
    {
        if (!IsAvailable(Mode))
        {
            return false;
        }
        if (Mode == InteractionMode.Place)
        {
            return Actor is { } a && Undeployed().Any(m => m.Id == a);
        }
        return Actor == _state.ActiveModel;
    }

    private List<ModelState> Undeployed() =>
        _seat is { } seat ? _state.Models.Where(m => m.Seat == seat && !m.Deployed
            && (_state.Phase != Phase.Deployment || Rules.Core.Scenarios.Reinforcements.MayDeploy(_state, m))).OrderBy(m => m.Id.Value, StringComparer.Ordinal).ToList() : [];

    private TablePoint ZoneCentre()
    {
        var field = _state.Setup!.Scenario!.Battlefield;
        if (_seat is { } seat && _state.SeatFor(seat).ZoneId is { } id && field.Zone(id) is { } zone)
        {
            var area = TableRect.Of(zone.Area.Bounds);
            return new TablePoint(Math.Round(area.CentreX * 2) / 2, Math.Round(area.CentreY * 2) / 2);
        }
        return new TablePoint(TableRect.Inches(field.Width) / 2, TableRect.Inches(field.Height) / 2);
    }

    private static double Distance(Point2 a, Point2 b)
    {
        var dx = TableRect.Inches(a.X) - TableRect.Inches(b.X);
        var dy = TableRect.Inches(a.Y) - TableRect.Inches(b.Y);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private void Clear()
    {
        Mode = InteractionMode.None;
        FromCombat = false;
        Actor = null;
        Target = null;
        _armed = false;
        Notice = null;
        Answer = null;
        ClimbSides = false;
        InLegs = false;
        _waypoints.Clear();
    }

    private void Changed()
    {
        _stale = true;
        Version++;
    }
}

// Mouse hover asks for a preview at most once per interval: the newest point waits until the interval has passed, so a
// fast-moving mouse never queues up stale work. Time is passed in (seconds), so this is tested without a clock.
public sealed class HoverThrottle(double intervalSeconds)
{
    private TablePoint? _pending;
    private double _last = double.NegativeInfinity;

    public void Offer(TablePoint point) => _pending = point;

    public TablePoint? Take(double nowSeconds)
    {
        if (_pending is not { } point || nowSeconds - _last < intervalSeconds)
        {
            return null;
        }
        _pending = null;
        _last = nowSeconds;
        return point;
    }
}
