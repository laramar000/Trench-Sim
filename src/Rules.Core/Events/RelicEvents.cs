namespace Rules.Core.Events;

// Relic Hunt (U177): the end of a Turn's Reliquary claims: each seat's Victory Points for them (Turns 1-3: 1 a claim,
// at most 4; Turn 4: 2 a claim).
public sealed record RelicsScored(int Turn, int One, int Two) : GameEvent;
