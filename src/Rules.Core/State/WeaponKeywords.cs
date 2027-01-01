namespace Rules.Core.State;

// Roster stage R2: the weapon keywords the rules engine plays (1.0.2 pp. 52-57, Keywords). Each changes one roll or
// one limit of an attack made with the weapon that has it (interpretation U98). Other keywords are not played yet.
[Flags]
public enum WeaponKeywords : long
{
    None = 0,

    // CRITICAL: +2 INJURY DICE instead of +1 for a Critical Success.
    Critical = 1,

    // IGNORE ARMOUR: the target's Armour (its characteristic, armour and shields) does not modify the Injury Roll.
    IgnoreArmour = 2,

    // ARMOUR PIERCING: the target's total Armour modifier is lowered by 1, to at most 0.
    ArmourPiercing = 4,

    // SHOTGUN: at Long Range, -1 INJURY DICE instead of -1 DICE on the Success Roll.
    Shotgun = 8,

    // RISKY: the attack's Success Roll is a Risky Success Roll.
    Risky = 16,

    // PISTOL: in a Fight or a free strike the weapon makes a single Ranged Attack at a target within 1", with the Ranged
    // Characteristic (rules 1.1, U131; before, the better of Ranged and Melee).
    Pistol = 32,

    // IGNORE COVER, IGNORE LONG RANGE, IGNORE ELEVATED POSITION: that Success Roll modifier does not apply.
    IgnoreCover = 64,
    IgnoreLongRange = 128,
    IgnoreElevatedPosition = 256,

    // Roster stage R2b, keywords that change what else the model may do (ActionLimits):
    // ASSAULT: a Ranged Attack with it does not prevent a Charge or Fight ACTION in the same activation (pp. 34, 52).
    Assault = 512,

    // HEAVY: no Charge Bonus; a HEAVY ranged weapon cannot shoot in an activation with a Move, Charge, Retreat or Dash
    // ACTION (p. 55).
    Heavy = 1024,

    // RELOAD: after an attack with it, the model's activation ends once that ACTION is done (p. 56).
    Reload = 2048,

    // Roster stage R3 (U100): BLOCK: -1 DICE to a Melee Attack against the model that has this weapon, when the
    // attacker made a Charge ACTION before the attack this turn (p. 53).
    Block = 4096,

    // Roster stage R4a (U101): SHRAPNEL, GAS and FIRE each put 1 extra BLOOD MARKER on the target after the Injury
    // Roll, even on No Effect (pp. 54, 55, 57), unless the target has NEGATE for that keyword (p. 56).
    Shrapnel = 8192,
    Gas = 16384,
    Fire = 32768,

    // Roster stage R4c: SCATTER: a BLAST attack whose Success Roll fails scatters 7 minus the roll instead of missing
    // (p. 57).
    Scatter = 65536,

    // DEADLY: its Injury Rolls are 3D6, all three added, keeping the 3 highest or lowest with INJURY DICE (p. 54, U104).
    Deadly = 131072,

    // Rules 1.1 (U132): FUMBLE: a Success Roll of exactly 2 hits the model using the weapon instead of its target.
    Fumble = 262144,

    // Rules 1.1 (U144): INFECTION MARKERS: the attack places INFECTION MARKERS instead of BLOOD MARKERS.
    Infection = 524288,

    // Rules 1.1 (U200): what a weapon's own rule in its entry does, one flag each (MatchReadiness gives them, PerkRules and
    // the attack's steps play them). A melee attack on a Down model ignores Armour (Misericordia).
    PiercesDown = 1L << 20,

    // A Critical Success gives the Injury Roll IGNORE ARMOUR (Sniper Rifle, Incendiary Grenades, Molotov Cocktail) or
    // INFECTION MARKERS (Infested Rifle).
    CriticalPierces = 1L << 21,
    CriticalInfects = 1L << 22,

    // The model a blast hits itself takes a DEADLY Injury Roll (Thunder Bombard, Infernal Bomb); the others are taken Down
    // whatever their roll (Thunder Bombard).
    DirectHit = 1L << 23,
    Flattens = 1L << 24,

    // +1 DICE shooting past a terrain piece the shooter touches (Silenced Pistol); +1 INJURY DICE at Short Range (Heavy
    // Shotgun); +2 INJURY MODIFIER on a target that has not activated this Turn (Headtaker); no Shield (Shotel).
    Quiet = 1L << 25,
    ShortRange = 1L << 26,
    Ambush = 1L << 27,
    RoundShield = 1L << 28,

    // FLAMETHROWER: the attack is a Success with no roll, never a Critical one.
    Flamethrower = 1L << 29,

    // A model it does not take Out of Action is pushed D6" (Grand Cannons) or D3" (Infernal Bomb, Gas Bombs) away.
    PushesFar = 1L << 30,
    Pushes = 1L << 31,

    // Its hit gives the attacker 1 BLOOD MARKER (Anti-Tank Hammer); its BLOOD MARKERS give it 1 BLESSING MARKER (Coin Hammer).
    Recoils = 1L << 32,
    Pays = 1L << 33,

    // Cover and Long Range give +1 DICE instead of -1 (Ophidian Rifle).
    Inverts = 1L << 34,

    // 1 more BLOOD MARKER after its Injury Roll, 2 on a CULT, DEMONIC or HERETIC model (Gavel of Justice).
    Condemns = 1L << 35,

    // One die of its Injury Roll counts as a 6 against Armour of -1 or better (Tank-Splitter Sword).
    Splits = 1L << 36,

    // Its Injury Roll has IGNORE ARMOUR, or +2 INJURY DICE, whichever is better against the target (Bow of Lethe).
    FellArrows = 1L << 37,

    // The target must be more than 6" away (Trench Mortar).
    Minimum = 1L << 38,

    // Its +1 DICE is only for the main hand (Flail/Scourge); it is used once per game (Satchel Charge, rocket).
    MainHand = 1L << 39,
    Once = 1L << 40,

    // AUTOMATIC (2) and (3) (U203): one Shoot ACTION makes up to that many Ranged Attacks, one after another, at targets within
    // 6" of each other. SameTarget (Automatic Rifle): at one model only. Twice (Submachine Gun): the second is a Shoot ACTION of
    // its own, so other ACTIONS may come between them and it needs no nearby target.
    Automatic2 = 1L << 41,
    Automatic3 = 1L << 42,
    SameTarget = 1L << 43,
    Twice = 1L << 44,

    // The attacks that are ACTIONs of their own (U205, RiteRules). Spoken: a plain Success Roll, not a Ranged Attack: none of
    // the shooter's own dice, and it may be made while engaged. Unseen: no Line of Sight needed. Merciful: Out of Action is
    // Down instead. Weighs: +1 INJURY DICE for each -1 of the target's Armour. Nears: +1 DICE within half its range. Accuses:
    // +1 INJURY MODIFIER for each BLOOD MARKER on the target, and as many INJURY DICE on a Critical.
    Spoken = 1L << 45,
    Unseen = 1L << 46,
    Merciful = 1L << 47,
    Weighs = 1L << 48,
    Nears = 1L << 49,
    Accuses = 1L << 50,

    // Weapons fired harder when the shooter's player says so (U207, Rites.Overdrive; RiteRules.Drive). FullAuto (Autocannon):
    // 5 attacks, RELOAD, RISKY, +1 INJURY DICE. Excruciates (Bound Gatling Gun): 2 attacks, RELOAD. Overcharges (Punt Gun):
    // BLAST 3", RELOAD, 1 BLOOD MARKER on the shooter. Driven is never on a profile: Drive adds it to the attack.
    FullAuto = 1L << 51,
    Excruciates = 1L << 52,
    Overcharges = 1L << 53,
    Driven = 1L << 54,

    // What a hit leaves behind for the activation (U207, MatchState.Struck). Snaps (Jaws of Iron): +1 DICE to Melee Attacks at
    // it. Feeds (Viscera Cannon): up to 3 BLOOD MARKERS on the shooter for as many INFECTION MARKERS on it. Covers (Assassin's
    // Dagger, once it has placed a BLOOD MARKER): no free attacks when the attacker Retreats.
    Snaps = 1L << 55,
    Feeds = 1L << 56,
    Covers = 1L << 57,

    // Its Injury Roll places twice the BLOOD MARKERS, and its BLAST needs no Line of Sight (Demonic Aura Grenade).
    Doubles = 1L << 58,

    // Tenderiser Maul: one attack at each enemy within 1".
    Sweeps = 1L << 59,

    // The weapon that the model's Gear is about (GearRules.WeaponOf: one for each kind of attack).
    Geared = 1L << 60,

    // Torture Instrument: its Injury Rolls keep one die (two in a Bloodbath Roll).
    Tortures = 1L << 61,

    // Fired harder (U245), with no help needed. Bombards (Bombardment Horde): BLAST 3" and SCATTER instead of AUTOMATIC (3).
    Bombards = 1L << 62,
}
