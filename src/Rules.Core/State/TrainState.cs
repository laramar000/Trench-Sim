using System.Collections.Immutable;
using Rules.Core.Geometry;

namespace Rules.Core.State;

// Armoured Train (U193): the wagons' doors and the Supply Crates.
public sealed record TrainState
{
    public static readonly TrainState Empty = new();

    public ImmutableArray<string> Unlocked { get; init; } = [];
    public ImmutableArray<CrateAt> Loose { get; init; } = [];
    public ImmutableArray<CrateHeld> Carried { get; init; } = [];
    public int Crates { get; init; } // how many have appeared, to name the next
    public CrateDoor? Revealing { get; init; } // a wagon just unlocked: its D3 is owed
    public ImmutableArray<ModelId> Escaped { get; init; } = [];
    public ImmutableArray<WagonUnlock> Unlocks { get; init; } = []; // No Stone Left Unturned
    public ImmutableArray<HoldCount> Holds { get; init; } = []; // King of the Hill
}

public readonly record struct CrateAt(string Id, Point2 At);

public readonly record struct CrateHeld(string Id, ModelId Model);

public readonly record struct CrateDoor(string Wagon, Point2 At);

public readonly record struct WagonUnlock(ModelId Model, string Wagon);

public readonly record struct HoldCount(ModelId Model, int Count);

public enum CrateKind
{
    Carry = 1,
    Drop = 2,
    Escape = 3,
}
