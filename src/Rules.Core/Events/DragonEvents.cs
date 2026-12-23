using System.Collections.Immutable;
using Rules.Core.Dice;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Events;

// Dragon Hunt (U194). The Dragon comes onto the table at the north (D6 1-3) or south edge.
public sealed record DragonArrived(Point2 At, int Die) : GameEvent;

// The D6 after a model's activation: on a 6 the Dragon activates.
public sealed record DragonRouseRolled(int Die) : GameEvent;

// The Dragon starts an activation: it stands up, regenerates and picks its prey.
public sealed record DragonStirred(ModelId? Prey, bool StoodUp, bool Regenerated) : GameEvent;

// The Dragon moves, crushing the models it passes over.
public sealed record DragonMoved(Point2 To, ImmutableArray<ModelId> Crushed) : GameEvent;

// The Dragon chooses what its attack hits.
public sealed record DragonAimed(ImmutableArray<DragonBlow> Blows) : GameEvent;

// One blow: the Teeth roll to hit (Check), then an Injury Roll (null when they miss).
public sealed record DragonStruck(ModelId Model, DragonHit Hit, SuccessRollResult? Check, InjuryRollResult? Injury) : GameEvent
{
    public int ExtraMarkers { get; init; }
    public bool Tough { get; init; }
    public bool Spared { get; init; }
    public bool Warded { get; init; }

    public InjuryOutcome? Result => Injury is null ? null : Spared ? InjuryOutcome.NoEffect : Tough ? InjuryOutcome.Down : Injury.Outcome;

    public int PlacedMarkers => Injury is null ? 0 : InjuryRoll.BloodMarkersFor(Result!.Value, Injury.TargetAlreadyDown) + ExtraMarkers - (Warded ? 1 : 0);
}

// The Dragon's activation is over.
public sealed record DragonRested : GameEvent;

// A model's attack on the Dragon (its Shoot or Fight ACTION).
public sealed record DragonAttacked(ModelId Model, AttackKind Kind, int Weapon, SuccessRollResult Check, InjuryRollResult? Injury) : GameEvent
{
    public int ExtraMarkers { get; init; }
}

// The D6 at the end of Turn 4: on a 1 or 2 the game ends.
public sealed record HuntLengthRolled(int Die, int LastTurn) : GameEvent;
