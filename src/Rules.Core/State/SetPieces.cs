using System.Collections.Immutable;
using Rules.Core.Geometry;

namespace Rules.Core.State;

// Rules 1.1 (U216): a piece of battlekit standing on the table: What, a Winged Barricade or a Golden Calf Altar, set up by
// Owner. It is Impassable terrain 1/2" high on its round base (Board.ScenarioOf).
public sealed record SetPiece(string Id, Gear What, ModelId Owner, Seat Seat, Point2 At)
{
    public Length Radius => RadiusOf(What);

    public static Length RadiusOf(Gear what) => Length.FromMillimetres(what == Gear.Barricade ? 40 : 25) is var across ? Length.FromThousandths(across.Thousandths / 2) : Length.Zero;
}

// Rules 1.1 (U218): Owner's Explosive Charges are in that terrain piece; null to the other player until they go off.
public sealed record PlantedCharge(ModelId Owner, string? Terrain);

public sealed partial record MatchState
{
    public ImmutableArray<SetPiece> SetPieces { get; init; } = [];

    public ImmutableArray<PlantedCharge> Planted { get; init; } = [];

    // The terrain pieces Explosive Charges have brought down.
    public ImmutableArray<string> Razed { get; init; } = [];
}
