using Rules.Core.State;

namespace Rules.Core.Events;

// Armoured Train (U193). A wagon's first unlock: D3 Supply Crates stand at its door.
public sealed record CratesFound(string Wagon, int Die) : GameEvent;

// A crate is picked up, set down, or carried off the table.
public sealed record CrateHandled(ModelId Model, CrateKind Kind, string Crate) : GameEvent;
