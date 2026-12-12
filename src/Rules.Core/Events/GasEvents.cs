using System.Collections.Immutable;
using Rules.Core.Dice;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Events;

// Don't Breathe (U179). A live Gas Mine Marker has gone off: a Gas Cloud Marker takes its place and each model within 6"
// of its centre (Breathers, in id order) takes 1 BLOOD MARKER.
public sealed record GasCloudRose(string Cloud, string Mine, Point2 At, ImmutableArray<ModelId> Breathers) : GameEvent;

// A model Activated within 6" of a Gas Cloud Marker's centre takes 1 BLOOD MARKER.
public sealed record GasBreathed(ModelId Model) : GameEvent;

// At the end of the game each player scores 4 VP per Bunker it controls.
public sealed record BunkersScored(int One, int Two) : GameEvent;

// Stage B. A Gas Cloud Marker caught in a BLAST attack's radius explodes: it is removed, and each model within 3" of its
// centre (Hit, in id order) is owed an ExplosionInjury. Causer: the attacker.
public sealed record GasExploded(string Cloud, Point2 At, ModelId? Causer, ImmutableArray<ModelId> Hit) : GameEvent;

// An Injury Roll from an explosion (Source: the Gas Cloud or the Bunker). A Gas Cloud's has +2 INJURY DICE and FIRE (one
// more BLOOD MARKER unless NEGATE FIRE: Negated); a Demo Charge's has IGNORE ARMOUR. A model a Gas Cloud does not take
// Out of Action is blown Blown inches (a D3) straight away from the centre, to BlownTo (null: it did not move).
public sealed record ExplosionInjury : GameEvent
{
    public const int FireMarkers = 1;

    public ExplosionInjury(ModelId model, string source, InjuryRollResult injury)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(injury);
        Model = model;
        Source = source;
        Injury = injury;
    }

    public ModelId Model { get; }
    public string Source { get; }
    public InjuryRollResult Injury { get; }

    // The explosion is a Gas Cloud's (FIRE, blown away); false for a Demo Charge.
    public bool Gas { get; init; }

    public bool Negated { get; init; }

    public int ExtraMarkers() => Gas && !Negated ? FireMarkers : 0;

    public bool Tough { get => _tough; init => _tough = value && Injury.Outcome != InjuryOutcome.OutOfAction ? throw new ArgumentException("TOUGH turns only an Out of Action result into Down.", nameof(Tough)) : value; }

    private readonly bool _tough;

    public bool Spared { get => _spared; init => _spared = value && Injury.Outcome != InjuryOutcome.OutOfAction ? throw new ArgumentException("Memento Mori turns only an Out of Action result into No Effect.", nameof(Spared)) : value; }

    private readonly bool _spared;

    public InjuryOutcome Result => Spared ? InjuryOutcome.NoEffect : Tough ? InjuryOutcome.Down : Injury.Outcome;

    public int ResultMarkers => InjuryRoll.BloodMarkersFor(Result, Injury.TargetAlreadyDown);

    public bool Warded { get; init; }

    public int PlacedMarkers => ResultMarkers + ExtraMarkers() - (Warded ? 1 : 0);

    // The D3 a Gas Cloud blows a surviving model (0 otherwise), and where it ends.
    public int Blown { get => _blown; init => _blown = value is >= 0 and <= 3 ? value : throw new ArgumentOutOfRangeException(nameof(Blown), "A D3, or 0."); }

    private readonly int _blown;

    public Point2? BlownTo { get; init; }
}

// An attacking ELITE model in contact with a Bunker places its Demo Charge on it (an ACTION, no roll).
public sealed record DemoPlaced(ModelId Model, string Bunker) : GameEvent;

// The model detonates the Demo Charge it placed (an ACTION, no roll): the Bunker is destroyed and every model within 3"
// of it (Hit, in id order) is owed an ExplosionInjury with IGNORE ARMOUR.
public sealed record DemoDetonated(ModelId Model, string Bunker, ImmutableArray<ModelId> Hit) : GameEvent;

// Don't Breathe (U179): the active model shot at a Gas Cloud with a FIRE weapon; a Success or Critical Success sets it off
// (its explosion follows, GasExploded).
public sealed record CloudShot(ModelId Model, string Cloud, int Weapon, SuccessRollResult Check) : GameEvent
{
    public bool Ignited => Check.Outcome != SuccessOutcome.Failure;
}

// At the end of a Turn the attacker scores 2 VP per Bunker a Demo Charge destroyed in it.
public sealed record DemolitionsScored(int Turn, Seat Seat, int Points) : GameEvent;
