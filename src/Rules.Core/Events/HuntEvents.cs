using System.Collections.Immutable;
using Rules.Core.Scenarios;
using Rules.Core.State;

namespace Rules.Core.Events;

// Hunt for Heroes (U178): the seat named an enemy ELITE model as one of its Marks. Model is null in the copy sent to the
// other seat, which may not know it until the end of the game.
public sealed record MarkChosen(Seat Seat, ModelId? Model) : GameEvent
{
    public MarkChosen Secret() => this with { Model = null };
}

// Hunt for Heroes (U178): the seat named its Asset (null: it has no ELITE model), which ends its picks. Model is null in
// the copy sent to the other seat.
public sealed record AssetChosen(Seat Seat, ModelId? Model) : GameEvent
{
    public AssetChosen Secret() => this with { Model = null };
}

// Hunt for Heroes (U178): the D6 at the start of a Turn after the first, and on a 5 or 6 the D3 (Table) that picks the
// Unforeseen Event.
public sealed record UnforeseenRolled(int Turn, int Roll, int? Table) : GameEvent
{
    public UnforeseenEvent? Event => HuntForHeroes.EventOf(Roll, Table);
}

// Hunt for Heroes (U178): the end of a Turn's Objective points for each seat (1 for each Objective with one of its models
// within 1", 1 for each it controls).
public sealed record HeroesScored(int Turn, int One, int Two) : GameEvent;

// Hunt for Heroes (U178): at the end of the game both seats' Marks and Assets are revealed and scored (2 for each Mark
// taken Out of Action, 3 if the Asset was not).
public sealed record MarksScored(ImmutableArray<ModelId> OneMarks, ModelId? OneAsset, ImmutableArray<ModelId> TwoMarks, ModelId? TwoAsset, int OnePoints, int TwoPoints) : GameEvent;
