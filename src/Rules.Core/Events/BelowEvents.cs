using Rules.Core.Dice;
using Rules.Core.State;

namespace Rules.Core.Events;

// From Below (U192). A sample ACTION: Count markers moved (from Pit, when taken from one).
public sealed record SamplesHandled(ModelId Model, SampleKind Kind, ModelId? Target, int Count, string? Pit) : GameEvent;

// Volatile Reaction: 1 BLOOD MARKER once the ACTION of a model in contact with a pit has resolved.
public sealed record PitReacted(ModelId Model) : GameEvent;

// The Injury Roll of a model that ended its activation in a pit, or was forced into one.
public sealed record PitInjured(ModelId Model, InjuryRollResult Injury) : GameEvent
{
    public bool Tough { get; init; }

    public bool Spared { get; init; }

    public bool Warded { get; init; }

    public InjuryOutcome Result => Spared ? InjuryOutcome.NoEffect : Tough ? InjuryOutcome.Down : Injury.Outcome;

    public int ResultMarkers => InjuryRoll.BloodMarkersFor(Result, Injury.TargetAlreadyDown);

    public int PlacedMarkers => ResultMarkers - (Warded ? 1 : 0);
}
