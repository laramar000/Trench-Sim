using System.Collections.Immutable;
using Rules.Core.Geometry;

namespace Rules.Core.State;

// Dragon Hunt (U194): the neutral Dragon. Null on MatchState until it arrives.
public sealed record DragonState
{
    public Point2 At { get; init; }
    public bool Slain { get; init; }
    public bool Down { get; init; }
    public int Markers { get; init; }
    public int Undying { get; init; } // Undying Markers (the third brings Defiant)
    public bool Defiant { get; init; }
    public int ActedTurn { get; init; }
    public bool RouseOwed { get; init; } // an activation just ended: its D6 is owed
    public bool ActOwed { get; init; }   // that D6 was a 6
    public bool Acting { get; init; }
    public bool MoveFirst { get; init; }
    public bool Moved { get; init; }
    public bool Struck { get; init; }    // its attack has been aimed
    public ModelId? Prey { get; init; }
    public ImmutableArray<DragonBlow> Blows { get; init; } = [];
    public ImmutableArray<DragonAttacker> Attackers { get; init; } = [];
    public int KillTurn { get; init; }
    public int KillsOne { get; init; }   // enemy models that scored a VP this Turn (at most 4)
    public int KillsTwo { get; init; }
}

public readonly record struct DragonBlow(ModelId Target, DragonHit Hit);

public readonly record struct DragonAttacker(ModelId Model, int Turn);

public enum DragonHit
{
    Teeth = 1,
    Tail = 2,
    Breath = 3,
    Crushed = 4,
}
