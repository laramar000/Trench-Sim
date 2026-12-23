using System.Collections.Immutable;
using Rules.Core.Dice;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Events;

// Trench Warfare's Mine Markers (p. 162; U93).

// The defender set up the Mine Markers. Duds names the 6 duds (Mines.Duds); it is empty in a copy of the event sent to a seat that may
// not know them (the attacker's), and the state then keeps the duds unknown.
public sealed record MinesLaid : GameEvent
{
    public MinesLaid(Seat seat, ImmutableArray<MineMarker> markers, ImmutableArray<string> duds)
    {
        if (!Enum.IsDefined(seat))
        {
            throw new ArgumentException("Unknown seat.", nameof(seat));
        }
        if (markers.IsDefault || markers.Length != Mines.Count)
        {
            throw new ArgumentException($"The defender sets up {Mines.Count} Mine Markers.", nameof(markers));
        }
        for (var i = 0; i < markers.Length; i++)
        {
            if (markers[i] is null || markers[i].Id != Mines.IdOf(i))
            {
                throw new ArgumentException($"The markers are {Mines.IdOf(0)} to {Mines.IdOf(Mines.Count - 1)}, in order.", nameof(markers));
            }
        }
        duds = duds.IsDefault ? [] : duds;
        // 6 duds in Trench Warfare, 4 in Don't Breathe (U179); the reducer checks the scenario's number.
        if (!duds.IsEmpty && ((duds.Length != Mines.Duds && duds.Length != Scenarios.DontBreathe.Duds) || duds.Distinct(StringComparer.Ordinal).Count() != duds.Length
            || duds.Any(d => !markers.Any(m => m.Id == d))))
        {
            throw new ArgumentException($"The duds are {Mines.Duds} (Don't Breathe: {Scenarios.DontBreathe.Duds}) different markers, or none in a copy that keeps them secret.", nameof(duds));
        }
        Seat = seat;
        Markers = markers;
        Duds = duds;
    }

    public Seat Seat { get; }
    public ImmutableArray<MineMarker> Markers { get; }
    public ImmutableArray<string> Duds { get; }

    // The copy for a seat that may not know the duds.
    public MinesLaid Secret() => new(Seat, Markers, []);
}

// A model's move halted at a Mine Marker; the defender reveals it: a dud does nothing, a live mine detonates. Either
// way the marker is removed.
public sealed record MineRevealed : GameEvent
{
    public MineRevealed(string marker, ModelId model, bool live)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(marker);
        Marker = marker;
        Model = model;
        Live = live;
    }

    public string Marker { get; }
    public ModelId Model { get; }
    public bool Live { get; }
}

// A live mine detonated: an Injury Roll with SHRAPNEL for the model (MINED, p. 56; SHRAPNEL, p. 57): no weapon
// modifier, its armour as usual, no Blood Markers spent (there is no attacker), and 1 extra Blood Marker afterwards
// whatever the result. Roster stage R4a (U101): a model with NEGATE SHRAPNEL gets no extra Blood Marker (Negated).
public sealed record MineExploded : GameEvent
{
    public const int ShrapnelMarkers = 1;

    public MineExploded(ModelId model, string marker, InjuryRollResult injury)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(marker);
        ArgumentNullException.ThrowIfNull(injury);
        Model = model;
        Marker = marker;
        Injury = injury;
    }

    public ModelId Model { get; }
    public string Marker { get; }
    public InjuryRollResult Injury { get; }

    // Roster stage R4a: the model has NEGATE SHRAPNEL, so SHRAPNEL adds no Blood Marker. Omitted on the wire when false.
    public bool Negated { get; init; }

    // Rules 1.1 (U146): Marker is a MINED terrain piece's id, not a Mine Marker. Omitted on the wire when false.
    public bool Terrain { get; init; }

    public int ExtraMarkers() => Negated ? 0 : ShrapnelMarkers;

    // Roster stage R5b (U106): TOUGH turned this Out of Action result into a Down result (p. 57); left out when false.
    public bool Tough { get => _tough; init => _tough = value && Injury.Outcome != InjuryOutcome.OutOfAction ? throw new ArgumentException("TOUGH turns only an Out of Action result into Down.", nameof(Tough)) : value; }

    private readonly bool _tough;

    // Roster stage R6c (U119): Memento Mori turned this first Out of Action result into No Effect; left out when false.
    public bool Spared { get => _spared; init => _spared = value && Injury.Outcome != InjuryOutcome.OutOfAction ? throw new ArgumentException("Memento Mori turns only an Out of Action result into No Effect.", nameof(Spared)) : value; }

    private readonly bool _spared;

    // The result the model takes, and the BLOOD MARKERS it gives (TOUGH's Down or Memento Mori's No Effect instead of
    // Out of Action).
    public InjuryOutcome Result => Spared ? InjuryOutcome.NoEffect : Steadied ? InjuryOutcome.MinorHit : Tough ? InjuryOutcome.Down : Injury.Outcome;

    // Rules 1.1 (U200): the Down result counts as a Minor Hit; left out when false.
    public bool Steadied { get => _steadied; init => _steadied = value && Injury.Outcome != InjuryOutcome.Down ? throw new ArgumentException("Only a Down result counts as a Minor Hit instead.", nameof(Steadied)) : value; }

    private readonly bool _steadied;

    public int ResultMarkers => InjuryRoll.BloodMarkersFor(Result, Injury.TargetAlreadyDown);

    // Roster stage R5e (U109): the Sacrificial Lamb's blood kept off the first BLOOD MARKER placed on the model; left out
    // when false.
    public bool Warded { get; init; }

    // The BLOOD MARKERS placed on the model: the result's and SHRAPNEL's, less the one the Lamb's blood kept off.
    public int PlacedMarkers => ResultMarkers + ExtraMarkers() - (Warded ? 1 : 0);
}

// U172 (core rules p. 41): Model jumped down Drop (3" or more) from Tower and Falls: an Injury Roll with +1 INJURY DICE
// for every full 3", its armour as usual, no Blood Markers spent (there is no attacker). If it stays standing it carries
// on with its move (MoveResumed).
public sealed record ModelFell : GameEvent
{
    public ModelFell(ModelId model, string tower, Length drop, InjuryRollResult injury)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tower);
        ArgumentNullException.ThrowIfNull(injury);
        Model = model;
        Tower = tower;
        Drop = drop;
        Injury = injury;
    }

    public ModelId Model { get; }
    public string Tower { get; }
    public Length Drop { get; }
    public InjuryRollResult Injury { get; }

    // TOUGH turned this Out of Action result into Down; left out when false.
    public bool Tough { get => _tough; init => _tough = value && Injury.Outcome != InjuryOutcome.OutOfAction ? throw new ArgumentException("TOUGH turns only an Out of Action result into Down.", nameof(Tough)) : value; }

    private readonly bool _tough;

    // Memento Mori turned this first Out of Action result into No Effect; left out when false.
    public bool Spared { get => _spared; init => _spared = value && Injury.Outcome != InjuryOutcome.OutOfAction ? throw new ArgumentException("Memento Mori turns only an Out of Action result into No Effect.", nameof(Spared)) : value; }

    private readonly bool _spared;

    public InjuryOutcome Result => Spared ? InjuryOutcome.NoEffect : Tough ? InjuryOutcome.Down : Injury.Outcome;

    public int ResultMarkers => InjuryRoll.BloodMarkersFor(Result, Injury.TargetAlreadyDown);

    // The Sacrificial Lamb's blood kept off the first BLOOD MARKER; left out when false.
    public bool Warded { get; init; }

    public int PlacedMarkers => ResultMarkers - (Warded ? 1 : 0);
}

// The model carries on along its move after a halt, to the next halt or the end: Path is what it walks (may be empty).
public sealed record MoveResumed : GameEvent
{
    public MoveResumed(ModelId model, ImmutableArray<Point2> path)
    {
        Model = model;
        Path = path.IsDefault ? [] : path;
    }

    public ModelId Model { get; }
    public ImmutableArray<Point2> Path { get; }
}

// U175 (core rules p. 42): the Success Roll for a model taken Down within 1" of a ledge. On a Failure it Falls from the
// nearest ledge to Landing (the ground beside it; null when every side is blocked and it stays), and a drop of 3" or more
// is followed by a ModelFell; it is Down either way.
public sealed record LedgeRolled(ModelId Model, SuccessRollResult Check) : GameEvent
{
    public Point2? Landing { get; init; }
}
