using Rules.Core.Geometry;

namespace Rules.Core.State;

// Rules 1.1 (U208 on): what more of a model's battlekit and abilities do, one flag each, from the roster (MatchReadiness, in
// the same list of names as Perks). Left off the wire and out of the state hash when None. GearRules plays them; a flag also
// names the roll it asks for (GearTested) or the question (GearUsed).
[Flags]
public enum Gear : long
{
    None = 0,

    // Homunculus Bird: an enemy within 1" must pass a Risky roll to Retreat.
    BirdHeld = 1L << 0,

    // Standard of Greed: an enemy that ends a charge within 1" is taken Down unless it passes a Success Roll.
    GreedFells = 1L << 1,

    // Iron Maiden Flail: a model with Fodder may be removed from the warband before deployment; the flail then has IGNORE ARMOUR
    // and places 1 SIN MARKER by its bearer for each Success (ModelState.GearOn).
    IronMaiden = 1L << 2,

    // Its player may crush it inside an Iron Maiden Flail.
    Fodder = 1L << 3,

    // Sarcophagus Mine: detonated by its ACTION or when an enemy ends a move within 3"; the bearer goes Out of Action.
    Sarcophagus = 1L << 4,

    // Weapons (WeaponKeywords.Geared). Parasite Grenades: a model hit may then be moved 3" in a straight line. Bow of the
    // Mountain: an archer whose hit places a BLOOD MARKER may be redeployed within 1" of the target. Gas Censer: its
    // Cloud of Gas hits every other model within its Range with no Success Roll.
    Parasites = 1L << 5,
    MountainBow = 1L << 6,
    GasCloud = 1L << 7,

    // Vivisector: a Critical Success needs 1 less per BLOOD MARKER on the target, and drives a target it leaves in play D3" back.
    Vivisects = 1L << 8,

    // Plague Shield: a Success Roll when shot at: -2 DICE on the shot, a Critical Success stops it.
    PlagueShield = 1L << 9,

    // Tarnished Armour: an enemy that can reach it with its Movement alone must charge it, not another.
    Tarnished = 1L << 10,

    // Pieces that stand on their own once set up (SetPiece): a Winged Barricade, a Golden Calf Altar.
    Barricade = 1L << 11,
    Altar = 1L << 12,

    // Explosive Charges: planted in a terrain piece after deployment. Wall-Shard Kalkan: pushes an enemy its bearer Moves into.
    Charges = 1L << 13,
    Kalkan = 1L << 14,
}

// A Success Roll a piece of battlekit makes Model take: By, the model with the piece.
public sealed record GearCheck(ModelId Model, Gear What, ModelId By);

// A question battlekit or an ability asks Model's player: whether it is used, and where or on whom. Subject: the other model it
// is about; Reach: how far, in inches.
public sealed record GearChoice(ModelId Model, Gear What, ModelId? Subject = null, int Reach = 0);

// One answer that uses it.
public readonly record struct GearAnswer(Point2? At = null, ModelId? Target = null, string? Terrain = null);
