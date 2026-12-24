namespace Rules.Core.State;

// Rules 1.1 (U208 on): what more of a model's battlekit and abilities do, one flag each, from the roster (MatchReadiness, in
// the same list of names as Perks). Left off the wire and out of the state hash when None. GearRules plays them; a flag also
// names the roll it asks for (GearTested).
[Flags]
public enum Gear : long
{
    None = 0,

    // Homunculus Bird: an enemy within 1" must pass a Risky roll to Retreat.
    BirdHeld = 1L << 0,

    // Standard of Greed: an enemy that ends a charge within 1" is taken Down unless it passes a Success Roll.
    GreedFells = 1L << 1,
}

// A Success Roll a piece of battlekit makes Model take: By, the model with the piece.
public sealed record GearCheck(ModelId Model, Gear What, ModelId By);
