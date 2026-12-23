using System.Collections.Immutable;
using Rules.Core.Geometry;

namespace Rules.Core.State;

// From Below (U192): the Ichor Sample Markers. Taken: one pit id per sample that has left a pit.
public sealed record BelowState
{
    public static readonly BelowState Empty = new();

    public ImmutableArray<string> Taken { get; init; } = [];
    public ImmutableArray<LooseSamples> Loose { get; init; } = [];
    public ImmutableArray<CarriedSamples> Carried { get; init; } = [];
    public ImmutableArray<ModelId> Extractors { get; init; } = []; // For Science: one entry per sample taken
    public ModelId? Reacting { get; init; } // a Volatile Reaction owed once its ACTION has resolved
    public ImmutableArray<PitOwed> Injuries { get; init; } = [];
    public ModelId? StartedInPit { get; init; } // the active model, if it began its activation in a pit (Splash Back)
}

public readonly record struct LooseSamples(Point2 At, int Count);

// Stolen: how many of the Count came from an enemy (Vial Thief).
public readonly record struct CarriedSamples(ModelId Model, int Count, int Stolen);

// An Injury Roll a pit owes. Causer: whoever forced the model in, if anyone.
public readonly record struct PitOwed(ModelId Model, ModelId? Causer);

public enum SampleKind
{
    Take = 1,
    Give = 2,
    Collect = 3,
    Steal = 4,
    Secure = 5,
}
