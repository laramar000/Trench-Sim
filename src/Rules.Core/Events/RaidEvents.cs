using Rules.Core.Dice;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Events;

// Supply Raid (U176). The roles: the warband with more models attacks, or the roles roll-off winner chose.
public sealed record RaidRolesSet(Seat Attacker) : GameEvent;

// The next Supply Cache Marker, set up by that seat (its id is cache-N in the order they are set up).
public sealed record CachePlaced(Seat Seat, Point2 At) : GameEvent;

// The attacker's D3: it sets up at most 6 + Extra models at deployment.
public sealed record RaidCapRolled(int Extra) : GameEvent;

// The start of a Turn: each player may set up Limit reinforcements (the winner's D3), First first. Limit 0 when nobody
// has reinforcements left to set up.
public sealed record ReinforcementsRolled(int Turn, Seat First, int Limit) : GameEvent;

public sealed record ReinforcementPlaced(Seat Seat, ModelId Model, Point2 At) : GameEvent;

// This Turn's reinforcements are over.
public sealed record ReinforcementsDone(int Turn) : GameEvent;

// The active model attacked a Supply Cache; a Success or Critical Success destroys it.
public sealed record CacheAttacked(ModelId Model, string Cache, AttackKind Kind, int Weapon, SuccessRollResult Check) : GameEvent
{
    public bool Destroyed => Check.Outcome != SuccessOutcome.Failure;
}

// The end of the game: the attacker's points for destroyed caches, the defender's for intact ones.
public sealed record CachesScored(int AttackerPoints, int DefenderPoints) : GameEvent;
