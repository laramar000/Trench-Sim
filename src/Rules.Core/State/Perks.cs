namespace Rules.Core.State;

// Rules 1.1 (U200): what a model's abilities, upgrades and battlekit do in a match beyond the numbers of its profile, one
// flag each, from the roster (MatchReadiness). Left off the wire and out of the state hash when None, so every setup
// without them is written exactly as before. PerkRules has the dice they add; the rest is where each rule is played.
[Flags]
public enum Perks : long
{
    None = 0,

    // Wailing Wire: +1 INJURY DICE to Injury Rolls for enemies within 8".
    WailingWire = 1L << 0,

    // Unholy Hymns: -1 DICE to Success Rolls for enemies within 8".
    UnholyHymns = 1L << 1,

    // Blasphemous Staff: +1 DICE to its Success Rolls except attacks and Dashes.
    StaffOfRites = 1L << 2,

    // Maddening Buzzing: Success Rolls of enemies within 8" are Risky.
    Buzzing = 1L << 3,

    // Whirling Dervish: -1 DICE to Ranged Attacks at it.
    Whirling = 1L << 4,

    // Temporal Fugue, Mirage of Time: -1 DICE to Ranged and Melee Attacks at it.
    Blurred = 1L << 5,

    // Hypnotic Eyes: -1 DICE to Melee Attacks at it, except by a CULT or a Sightless model.
    Hypnotic = 1L << 6,
    Sightless = 1L << 7,

    // Tapeworm Throng: -1 DICE to Ranged Attacks at it at Short Range, unless the shooter has NEGATE FEAR.
    Throng = 1L << 8,

    // Chewa: +1 DICE to its Melee Attacks for each other friend within 1" of the target, at most +2.
    Chewa = 1L << 9,

    // A Down result is a Minor Hit instead (Machine Armour, Tank Palanquin, Winged Plate).
    Steadfast = 1L << 10,

    // Its Charge Bonus is D3" (Machine Armour, Tank Palanquin).
    HeavyTread = 1L << 11,

    // Unstoppable: enemies on 32 mm or smaller bases do not hold it; Procession (Grand Reliquary): no enemy does. A model
    // that is not held may Move or Charge while within 1" of them, and they make no free attack as it Retreats.
    Unstoppable = 1L << 12,
    Procession = 1L << 13,

    // Pin: Down enemies on 40 mm or smaller bases within 1" cannot stand up; Standard of Greed: no Down enemy can.
    Pins = 1L << 14,
    HoldsDown = 1L << 15,

    // Barbed Embrace: enemies within 1" cannot Retreat.
    Embrace = 1L << 16,

    // Dignified Conduct, Book of Battle Prayers: no Dash. Slow, Slow and Creeping: it Dashes with a Movement of 3".
    NoDash = 1L << 17,
    SlowDash = 1L << 18,

    // Binoculars, Guard Dog: enemies set up outside their zone by their own rule stay 16" or 12" away.
    Watchful = 1L << 19,
    Watchdog = 1L << 20,

    // Berserker, Wrath of God: never has BLOOD MARKERS.
    NeverBleeds = 1L << 21,

    // -1 INJURY DICE to attacks with FIRE, GAS or SHRAPNEL that hit it.
    FireProofed = 1L << 22,
    GasProofed = 1L << 23,
    ShrapnelProofed = 1L << 24,

    // REGENERATE (1): 1 BLOOD MARKER off as it activates; Blessed Stigmata: 1 BLESSING MARKER for it.
    Regenerates = 1L << 25,
    Stigmata = 1L << 26,

    // Disease Carrier: 1 INFECTION MARKER on an enemy that activates within 1"; Broken Crown: on each enemy within 1" as its
    // bearer activates.
    DiseaseCarrier = 1L << 27,
    BrokenCrown = 1L << 28,

    // Dark Blessing, Prize Specimens, Iron Penitent Plate, Tabot: when they gain a BLESSING MARKER (Reducer.Aftermath).
    DarkBlessing = 1L << 29,
    PrizeSpecimens = 1L << 30,
    Penitent = 1L << 31,
    Tabot = 1L << 32,

    // The Mark of Cain: BLOOD MARKERS an enemy's ACTION places on it are placed on that enemy too.
    Retribution = 1L << 33,

    // +1 DICE to its Dash roll: always (Thunderbolt, Startling Speed), or with a friendly Chain Fiend in sight within 8"
    // (Goaded Forth). Weighed (Iron Penitent Plate): -1 DICE.
    Quickened = 1L << 34,
    GoadedForth = 1L << 35,
    Weighed = 1L << 36,

    // Philosophy, Poetry & Theology; Brave: +1 DICE to the warband's Morale Checks while it stands.
    Steadies = 1L << 37,

    // Plague Almoner: its Bloodbath Rolls cost 1 marker less.
    Almoner = 1L << 38,

    // Leech Grip: an enemy within 1" that Retreats gets 1 BLOOD MARKER first.
    LeechGrip = 1L << 39,

    // IGNORE OFF-HAND: no -1 DICE for its Off-Hand weapon.
    BothHands = 1L << 40,

    // Law of Hell: once it takes an enemy ELITE model Out of Action it leaves the battlefield.
    LawOfHell = 1L << 41,

    // Homunculus Bird: Melee Attacks at it are Risky.
    BirdWarded = 1L << 42,

    // NEGATE DIFFICULT TERRAIN: Difficult ground does not slow it.
    SureFooted = 1L << 43,

    // Its Shield, for the Shotel, which ignores it.
    Shielded = 1L << 44,

    // Awaited: not counted for Morale Checks once its own Martyrdom Device took it Out of Action.
    Awaited = 1L << 45,

    // FLYING (U202): it moves, Dashes, charges and Retreats through the air.
    Flying = 1L << 46,

    // Semi-corporeal: -1 INJURY DICE to Ranged Attacks that hit it.
    SemiCorporeal = 1L << 47,

    // Battlekit (U204). Golden Calf Altar: ground within 3" is Difficult for enemies.
    AltarBearer = 1L << 48,

    // Cruel Helmet: it is set up Down.
    StartsDown = 1L << 49,

    // Great Banner: its warband's Morale Checks are Successes while it is on the battlefield.
    GreatBanner = 1L << 50,

    // Bestial Skin Cloak: +1 DICE on its first Melee Attack or Dash of each Turn.
    BeastCloak = 1L << 51,

    // Banner of Desert Wind: enemies that activate within 24" have -1" Movement, unless it is Down.
    DesertWind = 1L << 52,

    // Smokescreen: -1 DICE to Ranged Attacks across the quarter of the battlefield it was set up in.
    Smokescreen = 1L << 53,

    // Piece of Silver: the first die of its side's first three attack rolls is a 6 while it is in play.
    LuckySilver = 1L << 54,

    // Wrathful Cherub Face: an enemy without FEAR within 1" as it activates may only Retreat; within 1" it takes no Risky ACTION.
    CherubFace = 1L << 55,

    // A Trench Companion: not counted for Morale Checks.
    Companion = 1L << 56,

    // Levitate: it climbs and jumps without a roll.
    Levitates = 1L << 57,

    // Uncaring Gluttony (U220): a Cast Spell ACTION, 2 SIN MARKERS: one piece of Equipment of an enemy that has not activated is no more use.
    Gluttonous = 1L << 58,

    // Annihilator (U222): one Fight ACTION with each Melee Weapon in an activation.
    Annihilates = 1L << 59,

    // Aura of Sin: enemies within 6" are not friends to their side's abilities.
    SinAura = 1L << 60,
}
