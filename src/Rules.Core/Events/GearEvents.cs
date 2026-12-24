using Rules.Core.Dice;
using Rules.Core.State;

namespace Rules.Core.Events;

// Rules 1.1 (U208 on): the Success Roll a piece of battlekit made Model take.
public sealed record GearTested(ModelId Model, Gear What, SuccessRollResult Check) : GameEvent;
