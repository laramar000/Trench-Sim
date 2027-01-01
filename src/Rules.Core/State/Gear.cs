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

    // An Ammunition Sacrament's gift (ModelState.GearOn), until the model's next activation ends: +1 DICE to its Ranged Attacks, or BLAST
    // 2" and SHRAPNEL, or +1 INJURY DICE.
    SacramentHit = 1L << 15,
    SacramentBurst = 1L << 16,
    SacramentWound = 1L << 17,

    // A Goetic Portal's questions: where the model reappears, then where an enemy it takes with it does.
    Portal = 1L << 18,
    PortalPull = 1L << 19,

    // Eye of God: a failed Success Roll may be made again; a 1 on any die then fails and takes it Down.
    EyeOfGod = 1L << 20,

    // Secret Paths: not deployed; from Turn 2 it enters at a battlefield edge. Flanking: it may be deployed at one.
    SecretPaths = 1L << 21,
    Flanks = 1L << 22,

    // Cartography & Geometry: before deployment up to two models gain INFILTRATOR.
    Maps = 1L << 23,

    // Broken on the Wheel: before deployment a Breakable model may be removed; the walker is then changed until it first goes Out of Action.
    Wheel = 1L << 24,
    Breakable = 1L << 25,

    // Secrets of the Homunculus: a Homunculus within 1" may take its hits.
    Homunculist = 1L << 26,
    Homunculus = 1L << 27,

    // Whip of God: it may Fight a friend within 1"; one it takes Out of Action gives +1 DICE to the next Morale Check.
    Whip = 1L << 28,

    // Where a Down friend it drags is left (Rites.Drag).
    Drags = 1L << 29,

    // Hallucinogen Disguise (U244): an INFILTRATOR set up anywhere at least 8" from every enemy model.
    Disguised = 1L << 30,

    // Abyssal Claws after a free strike too (U246); a setup made before that rule was played has no such flag.
    ClawsStrike = 1L << 31,
}

// A Success Roll a piece of battlekit makes Model take: By, the model with the piece.
public sealed record GearCheck(ModelId Model, Gear What, ModelId By);

// A question battlekit or an ability asks Model's player: whether it is used, and where or on whom. Subject: the other model it
// is about; Reach: how far, in inches.
public sealed record GearChoice(ModelId Model, Gear What, ModelId? Subject = null, int Reach = 0);

// Rules 1.1 (U228): a failed Success Roll of a model with Eye of God, before it counts.
public sealed record EyeRoll(ModelId Model, Dice.SuccessRollResult Check, bool Again = false);

// One answer that uses it.
public readonly record struct GearAnswer(Point2? At = null, ModelId? Target = null, string? Terrain = null);
