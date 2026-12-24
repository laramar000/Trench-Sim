using Rules.Core.Dice;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Events;

// Rules 1.1 (U208 on): the Success Roll a piece of battlekit made Model take.
public sealed record GearTested(ModelId Model, Gear What, SuccessRollResult Check) : GameEvent;

// Rules 1.1 (U209 on): Model's player answered what battlekit or an ability asked: used (on Target, at At, on the terrain
// Terrain) or not. Moved: the model that ends at At, from From.
public sealed record GearUsed(ModelId Model, Gear What, bool Use) : GameEvent
{
    public ModelId? Target { get; init; }
    public Point2? At { get; init; }
    public string? Terrain { get; init; }
    public ModelId? Moved { get; init; }
    public Point2? From { get; init; }

    // Only that seat is told the Terrain (Explosive Charges, U218): the other's copy has none.
    public Seat? Only { get; init; }
}
